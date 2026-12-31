using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Threading;
using HarmonyLib;
using RimWorld;
using Verse;

namespace MoonLightQoL.Notifications
{
    public enum NotificationTestState
    {
        Idle,
        Sending,
        Success,
        Failed,
        Unsupported
    }

    public static class NotificationCenter
    {
        private const int MaxMergedEntries = 8;
        private const int MaxDedupEntries = 512;
        private const int OrphanWaitMilliseconds = 500;
        private const int OrphanMaxWaitMilliseconds = 2000;
        private const int MinAnchorMaxWaitMilliseconds = 3000;
        private const int MaxAnchorMaxWaitMilliseconds = 15000;
        private const int DedupWindowMilliseconds = 200;

        private enum LetterCategory
        {
            Threat,
            Quest,
            Growth,
            Other
        }

        private enum MessageCategory
        {
            ThreatBig,
            ThreatSmall,
            Negative,
            TaskCompletion,
            SituationResolved,
            Positive,
            Neutral
        }

        private sealed class ToastItem
        {
            public string Title;
            public string Body;
            public bool HasExplicitBody;
            public string Summary;
            public string Attribution;
            public bool IsMajorThreat;
            public bool MuteNonThreat;
            public string EmptyBodyText;
            public string MoreItemsFormat;
        }

        private sealed class PendingGroup
        {
            public string Title;
            public string Attribution;
            public bool IsMajorThreat;
            public bool MuteNonThreat;
            public string EmptyBodyText;
            public string MoreItemsFormat;
            public long FirstArrivalTimeMs;
            public int OverflowCount;
            public readonly List<string> Entries = new List<string>();
        }

        private static readonly object SyncRoot = new object();
        private static readonly object TestStatusLock = new object();
        private static readonly Dictionary<string, long> RecentDedup = new Dictionary<string, long>(StringComparer.Ordinal);

        private static Timer mergeTimer;
        private static Timer orphanTimer;
        private static long mergeGeneration;
        private static long orphanGeneration;
        private static PendingGroup pendingAnchor;
        private static ToastItem orphanFirst;
        private static readonly List<string> orphanExtras = new List<string>();
        private static long orphanFirstTimeMs;
        private static int orphanOverflowCount;
        private static bool orphanIsMajorThreat;
        private static bool orphanMuteNonThreat;
        private static NotificationTestState testState = NotificationTestState.Idle;
        private static string testStatusText = string.Empty;
        private static long testGeneration;

        public static void GetTestStatus(out NotificationTestState state, out string statusText)
        {
            lock (TestStatusLock)
            {
                state = testState;
                statusText = testStatusText;
            }
        }

        public static void ResetTestStatus()
        {
            lock (TestStatusLock)
            {
                testGeneration++;
                testState = NotificationTestState.Idle;
                testStatusText = string.Empty;
            }
        }

        public static void BeginTestNotification()
        {
            string title = "MLQ.Notifications.TestToastTitle".Translate();
            string body = "MLQ.Notifications.TestToastBody".Translate();
            string attribution = "MLQ.Notifications.TestToastAttribution".Translate();
            string sendingText = "MLQ.Notifications.TestSending".Translate();
            string successText = "MLQ.Notifications.TestSuccess".Translate();
            string failedFormat = "MLQ.Notifications.TestFailed".Translate();
            string unsupportedText = "MLQ.Notifications.TestUnsupported".Translate();
            long generation;
            lock (TestStatusLock)
            {
                generation = ++testGeneration;
                testState = NotificationTestState.Sending;
                testStatusText = sendingText;
            }

            string xml = ToastXmlBuilder.BuildToastXml(title, body, attribution, silent: false);
            try
            {
                WinRtToastNative.EnqueueToast(xml, result =>
                {
                    lock (TestStatusLock)
                    {
                        if (generation != testGeneration)
                        {
                            return;
                        }
                        if (result.IsSuccess)
                        {
                            testState = NotificationTestState.Success;
                            testStatusText = successText;
                        }
                        else if (result.IsUnsupported)
                        {
                            testState = NotificationTestState.Unsupported;
                            testStatusText = unsupportedText;
                        }
                        else
                        {
                            testState = NotificationTestState.Failed;
                            testStatusText = failedFormat.Replace("{0}", result.Error ?? string.Empty);
                        }
                    }
                }, true);
            }
            catch (Exception exception)
            {
                SetTestStatusIfCurrent(
                    generation,
                    NotificationTestState.Failed,
                    failedFormat.Replace("{0}", exception.Message ?? string.Empty));
            }
        }

        private static void SetTestStatusIfCurrent(long generation, NotificationTestState state, string statusText)
        {
            lock (TestStatusLock)
            {
                if (generation != testGeneration)
                {
                    return;
                }
                testState = state;
                testStatusText = statusText ?? string.Empty;
            }
        }

        public static void CancelPending()
        {
            lock (SyncRoot)
            {
                CancelMergeTimerLocked();
                CancelOrphanTimerLocked();
                pendingAnchor = null;
                orphanFirst = null;
                orphanExtras.Clear();
                orphanFirstTimeMs = 0;
                orphanOverflowCount = 0;
                orphanIsMajorThreat = false;
                orphanMuteNonThreat = false;
                RecentDedup.Clear();
            }
        }

        private static volatile bool lastKnownGameFocused = true;

        public static void UpdateFocusSnapshot()
        {
            if (WinRtToastNative.IsSupportedPlatform)
            {
                lastKnownGameFocused = WindowFocusHelper.IsGameWindowFocused();
            }
        }

        public static void CaptureLetter(Letter letter)
        {
            try
            {
                if (!WinRtToastNative.IsSupportedPlatform || letter == null)
                {
                    return;
                }
                UpdateFocusSnapshot();
                MoonLightQoLSettings settings = MoonLightQoLMod.Settings;
                if (settings == null || !settings.enableWindowsNotifications || !settings.enableLetterPush)
                {
                    return;
                }

                LetterCategory category = ClassifyLetter(letter.def);
                if (!IsLetterCategoryEnabled(settings, category))
                {
                    return;
                }
                bool isMajorThreat = IsDefNamed(letter.def, "ThreatBig") || IsDefNamed(letter.def, "Bossgroup");
                if (settings.notifyOnlyWhenUnfocused && WindowFocusHelper.IsGameWindowFocused())
                {
                    return;
                }

                string typeLabel = "MLQ.Notifications.TypeLetter".Translate();
                string categoryLabel = GetLetterCategoryLabel(category, isMajorThreat);
                string attribution = BuildAttribution(typeLabel, categoryLabel);

                string rawTitle = string.Empty;
                try
                {
                    rawTitle = letter.Label.Resolve().StripTags();
                }
                catch
                {
                    rawTitle = string.Empty;
                }
                string title = ToastXmlBuilder.NormalizeSingleLine(rawTitle);
                if (string.IsNullOrEmpty(title))
                {
                    title = categoryLabel;
                }

                string rawBody = string.Empty;
                try
                {
                    rawBody = ((IArchivable)letter).ArchivedTooltip ?? string.Empty;
                }
                catch
                {
                    try
                    {
                        rawBody = Traverse.Create(letter).Method("GetMouseoverText").GetValue<string>() ?? string.Empty;
                    }
                    catch
                    {
                        rawBody = string.Empty;
                    }
                }
                string body = CleanLetterBody(rawBody, title);

                string emptyBody = "MLQ.Notifications.EmptyBody".Translate();
                string moreItems = "MLQ.Notifications.MoreItems".Translate();
                string fingerprint = "L\u0001" + title + "\u0001" + body;
                if (settings.notificationShortTimeDedup && IsDuplicateWithinWindow(fingerprint))
                {
                    return;
                }

                ToastItem item = new ToastItem
                {
                    Title = title,
                    Body = body,
                    Summary = body,
                    Attribution = attribution,
                    IsMajorThreat = isMajorThreat,
                    MuteNonThreat = settings.notificationMuteNonThreat,
                    EmptyBodyText = emptyBody,
                    MoreItemsFormat = moreItems
                };
                SubmitLetter(item, settings.NotificationMergeWindowMilliseconds);
            }
            catch (Exception exception)
            {
                Log.Warning("[MoonLightQoL] 捕获信件通知失败: " + exception.Message);
            }
        }

        public static void CaptureMessage(Message message)
        {
            try
            {
                if (!WinRtToastNative.IsSupportedPlatform || message == null || string.IsNullOrEmpty(message.text))
                {
                    return;
                }
                MoonLightQoLSettings settings = MoonLightQoLMod.Settings;
                if (settings == null || !settings.enableWindowsNotifications || !settings.enableMessagePush)
                {
                    return;
                }

                if (IsDefNamed(message.def, "RejectInput")
                    || IsDefNamed(message.def, "CautionInput")
                    || IsDefNamed(message.def, "SilentInput"))
                {
                    return;
                }
                MessageCategory category = ClassifyMessage(message.def);
                if (!IsMessageCategoryEnabled(settings, category))
                {
                    return;
                }
                bool isMajorThreat = category == MessageCategory.ThreatBig;
                if (settings.notifyOnlyWhenUnfocused && WindowFocusHelper.IsGameWindowFocused())
                {
                    return;
                }

                string typeLabel = "MLQ.Notifications.TypeMessage".Translate();
                string categoryLabel = GetMessageCategoryLabel(category);
                string attribution = BuildAttribution(typeLabel, categoryLabel);

                string rawText = string.Empty;
                try
                {
                    rawText = message.text.StripTags();
                }
                catch
                {
                    rawText = message.text;
                }
                string cleaned = ToastXmlBuilder.NormalizeMultiline(rawText);
                string title;
                string extraBody;
                SplitFirstLine(cleaned, out title, out extraBody);
                if (string.IsNullOrEmpty(title))
                {
                    title = categoryLabel;
                }

                string defLabel = string.Empty;
                try
                {
                    if (message.def != null)
                    {
                        defLabel = ToastXmlBuilder.NormalizeSingleLine(message.def.label.StripTags());
                    }
                }
                catch
                {
                    defLabel = string.Empty;
                }

                string body;
                bool hasExplicitBody;
                if (!string.IsNullOrEmpty(extraBody))
                {
                    body = extraBody;
                    hasExplicitBody = true;
                }
                else if (!string.IsNullOrEmpty(defLabel) && !string.Equals(defLabel, title, StringComparison.OrdinalIgnoreCase))
                {
                    body = defLabel;
                    hasExplicitBody = false;
                }
                else
                {
                    body = categoryLabel;
                    hasExplicitBody = false;
                }

                string summary = ToastXmlBuilder.TruncateSingleLine(cleaned, 240);
                if (string.IsNullOrEmpty(summary))
                {
                    summary = title;
                }

                string emptyBody = "MLQ.Notifications.EmptyBody".Translate();
                string moreItems = "MLQ.Notifications.MoreItems".Translate();
                string fingerprint = "M\u0001" + title + "\u0001" + body;
                if (settings.notificationShortTimeDedup && IsDuplicateWithinWindow(fingerprint))
                {
                    return;
                }

                ToastItem item = new ToastItem
                {
                    Title = title,
                    Body = body,
                    HasExplicitBody = hasExplicitBody,
                    Summary = summary,
                    Attribution = attribution,
                    IsMajorThreat = isMajorThreat,
                    MuteNonThreat = settings.notificationMuteNonThreat,
                    EmptyBodyText = emptyBody,
                    MoreItemsFormat = moreItems
                };
                SubmitMessage(item, settings.NotificationMergeWindowMilliseconds);
            }
            catch (Exception exception)
            {
                Log.Warning("[MoonLightQoL] 捕获消息通知失败: " + exception.Message);
            }
        }

        private static string CleanLetterBody(string rawBody, string title)
        {
            string cleaned = ToastXmlBuilder.NormalizeMultiline((rawBody ?? string.Empty).StripTags());
            if (string.IsNullOrEmpty(cleaned))
            {
                return string.Empty;
            }

            string[] lines = cleaned.Split('\n');
            List<string> kept = new List<string>(lines.Length);
            bool removedDuplicateHeading = false;
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i];
                if (!removedDuplicateHeading && !string.IsNullOrWhiteSpace(line))
                {
                    removedDuplicateHeading = true;
                    if (string.Equals(line.Trim(), title.Trim(), StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }
                }
                kept.Add(line);
            }
            return ToastXmlBuilder.NormalizeMultiline(string.Join("\n", kept));
        }

        private static void SplitFirstLine(string text, out string firstLine, out string rest)
        {
            if (string.IsNullOrEmpty(text))
            {
                firstLine = string.Empty;
                rest = string.Empty;
                return;
            }
            int lineBreak = text.IndexOf('\n');
            if (lineBreak < 0)
            {
                firstLine = ToastXmlBuilder.NormalizeSingleLine(text);
                rest = string.Empty;
                return;
            }
            firstLine = ToastXmlBuilder.NormalizeSingleLine(text.Substring(0, lineBreak));
            rest = ToastXmlBuilder.NormalizeMultiline(text.Substring(lineBreak + 1));
        }

        private static void SubmitLetter(ToastItem item, int mergeWindowMilliseconds)
        {
            if (mergeWindowMilliseconds <= 0)
            {
                ToastPayload previousPayload = null;
                ToastPayload orphanPayload = null;
                lock (SyncRoot)
                {
                    if (pendingAnchor != null)
                    {
                        PendingGroup previous = pendingAnchor;
                        pendingAnchor = null;
                        CancelMergeTimerLocked();
                        previousPayload = CreateGroupPayload(previous);
                    }
                    if (orphanFirst != null)
                    {
                        orphanPayload = FlushOrphanLocked();
                    }
                }
                EmitPayload(previousPayload);
                EmitPayload(orphanPayload);
                EmitSingle(item);
                return;
            }

            ToastPayload previousAnchorPayload = null;
            ToastPayload duePayload = null;
            lock (SyncRoot)
            {
                if (pendingAnchor != null)
                {
                    PendingGroup previous = pendingAnchor;
                    pendingAnchor = null;
                    CancelMergeTimerLocked();
                    previousAnchorPayload = CreateGroupPayload(previous);
                }

                long now = Environment.TickCount64;
                long batchFirstArrival = now;
                PendingGroup group = new PendingGroup
                {
                    Title = item.Title,
                    Attribution = item.Attribution,
                    IsMajorThreat = item.IsMajorThreat,
                    MuteNonThreat = item.MuteNonThreat,
                    EmptyBodyText = item.EmptyBodyText,
                    MoreItemsFormat = item.MoreItemsFormat,
                    FirstArrivalTimeMs = now
                };

                if (!string.IsNullOrEmpty(item.Body))
                {
                    AddGroupEntry(group, item.Body);
                }
                if (orphanFirst != null || orphanExtras.Count > 0)
                {
                    if (orphanFirst != null)
                    {
                        batchFirstArrival = Math.Min(now, orphanFirstTimeMs);
                        if (!string.IsNullOrEmpty(orphanFirst.Summary))
                        {
                            AddGroupEntry(group, orphanFirst.Summary);
                        }
                    }
                    for (int i = 0; i < orphanExtras.Count; i++)
                    {
                        AddGroupEntry(group, orphanExtras[i]);
                    }
                    group.OverflowCount += orphanOverflowCount;
                    group.IsMajorThreat |= orphanIsMajorThreat;
                    orphanFirst = null;
                    orphanExtras.Clear();
                    orphanFirstTimeMs = 0;
                    orphanOverflowCount = 0;
                    orphanIsMajorThreat = false;
                    orphanMuteNonThreat = false;
                    CancelOrphanTimerLocked();
                }

                group.FirstArrivalTimeMs = batchFirstArrival;
                pendingAnchor = group;
                duePayload = ArmMergeTimerLocked(group, mergeWindowMilliseconds);
            }
            EmitPayload(previousAnchorPayload);
            EmitPayload(duePayload);
        }

        private static void SubmitMessage(ToastItem item, int mergeWindowMilliseconds)
        {
            if (mergeWindowMilliseconds <= 0)
            {
                ToastPayload previousPayload = null;
                ToastPayload orphanPayload = null;
                lock (SyncRoot)
                {
                    if (pendingAnchor != null)
                    {
                        PendingGroup previous = pendingAnchor;
                        pendingAnchor = null;
                        CancelMergeTimerLocked();
                        previousPayload = CreateGroupPayload(previous);
                    }
                    if (orphanFirst != null)
                    {
                        orphanPayload = FlushOrphanLocked();
                    }
                }
                EmitPayload(previousPayload);
                EmitPayload(orphanPayload);
                EmitSingle(item);
                return;
            }

            ToastPayload duePayload = null;
            lock (SyncRoot)
            {
                if (pendingAnchor != null)
                {
                    if (!string.IsNullOrEmpty(item.Summary))
                    {
                        AddGroupEntry(pendingAnchor, item.Summary);
                    }
                    pendingAnchor.IsMajorThreat |= item.IsMajorThreat;
                    duePayload = ArmMergeTimerLocked(pendingAnchor, mergeWindowMilliseconds);
                }
                else
                {
                    long now = Environment.TickCount64;
                    if (orphanFirst == null)
                    {
                        orphanFirst = item;
                        orphanFirstTimeMs = now;
                        orphanOverflowCount = 0;
                        orphanIsMajorThreat = item.IsMajorThreat;
                        orphanMuteNonThreat = item.MuteNonThreat;
                    }
                    else
                    {
                        if (!string.IsNullOrEmpty(item.Summary))
                        {
                            if (orphanExtras.Count < MaxMergedEntries)
                            {
                                orphanExtras.Add(item.Summary);
                            }
                            else
                            {
                                orphanOverflowCount++;
                            }
                        }
                        orphanIsMajorThreat |= item.IsMajorThreat;
                    }
                    duePayload = ArmOrphanTimerLocked();
                }
            }
            EmitPayload(duePayload);
        }

        private static void AddGroupEntry(PendingGroup group, string entry)
        {
            if (group == null || string.IsNullOrEmpty(entry))
            {
                return;
            }
            if (group.Entries.Count < MaxMergedEntries)
            {
                group.Entries.Add(entry);
            }
            else
            {
                group.OverflowCount++;
            }
        }

        private static void OnMergeTimer(object state)
        {
            long token = state is long value ? value : 0L;
            ToastPayload payload = null;
            lock (SyncRoot)
            {
                if (token != mergeGeneration || pendingAnchor == null)
                {
                    return;
                }
                PendingGroup group = pendingAnchor;
                pendingAnchor = null;
                CancelMergeTimerLocked();
                payload = CreateGroupPayload(group);
            }
            EmitPayload(payload);
        }

        private static void OnOrphanTimer(object state)
        {
            long token = state is long value ? value : 0L;
            ToastPayload payload = null;
            lock (SyncRoot)
            {
                if (token != orphanGeneration || orphanFirst == null)
                {
                    return;
                }
                payload = FlushOrphanLocked();
            }
            EmitPayload(payload);
        }

        private static ToastPayload FlushOrphanLocked()
        {
            ToastItem first = orphanFirst;
            if (first == null)
            {
                return null;
            }

            List<string> extras = new List<string>(orphanExtras);
            int overflow = orphanOverflowCount;
            bool isMajorThreat = orphanIsMajorThreat;
            bool muteNonThreat = orphanMuteNonThreat;
            orphanFirst = null;
            orphanExtras.Clear();
            orphanFirstTimeMs = 0;
            orphanOverflowCount = 0;
            orphanIsMajorThreat = false;
            orphanMuteNonThreat = false;
            CancelOrphanTimerLocked();

            if (extras.Count == 0 && overflow == 0)
            {
                return CreateSinglePayload(first);
            }

            PendingGroup group = new PendingGroup
            {
                Title = first.Title,
                Attribution = first.Attribution,
                IsMajorThreat = isMajorThreat,
                MuteNonThreat = muteNonThreat,
                EmptyBodyText = first.EmptyBodyText,
                MoreItemsFormat = first.MoreItemsFormat,
                OverflowCount = overflow
            };
            if (first.HasExplicitBody && !string.IsNullOrEmpty(first.Body) && !string.Equals(first.Body, first.Title, StringComparison.OrdinalIgnoreCase))
            {
                AddGroupEntry(group, first.Body);
            }
            for (int i = 0; i < extras.Count; i++)
            {
                AddGroupEntry(group, extras[i]);
            }
            return CreateGroupPayload(group);
        }

        private static bool IsMasterSwitchEnabled()
        {
            MoonLightQoLSettings settings = MoonLightQoLMod.Settings;
            return settings != null && settings.enableWindowsNotifications;
        }

        private sealed class ToastPayload
        {
            public string Title;
            public string Body;
            public string Attribution;
            public bool Silent;
        }

        private static ToastPayload CreateSinglePayload(ToastItem item)
        {
            if (item == null || !IsMasterSwitchEnabled())
            {
                return null;
            }
            return new ToastPayload
            {
                Title = item.Title,
                Body = !string.IsNullOrEmpty(item.Body) ? item.Body : item.EmptyBodyText,
                Attribution = item.Attribution,
                Silent = item.MuteNonThreat && !item.IsMajorThreat
            };
        }

        private static ToastPayload CreateGroupPayload(PendingGroup group)
        {
            if (group == null || !IsMasterSwitchEnabled())
            {
                return null;
            }
            return new ToastPayload
            {
                Title = group.Title,
                Body = BuildGroupBody(group.Entries, group.OverflowCount, group.MoreItemsFormat, group.EmptyBodyText),
                Attribution = group.Attribution,
                Silent = group.MuteNonThreat && !group.IsMajorThreat
            };
        }

        private static void EmitPayload(ToastPayload payload)
        {
            if (payload == null || !IsMasterSwitchEnabled())
            {
                return;
            }
            MoonLightQoLSettings settings = MoonLightQoLMod.Settings;
            if (settings != null && settings.notifyOnlyWhenUnfocused && lastKnownGameFocused)
            {
                return;
            }
            string xml = ToastXmlBuilder.BuildToastXml(payload.Title, payload.Body, payload.Attribution, payload.Silent);
            EnqueueNormal(xml);
        }

        private static void EmitSingle(ToastItem item)
        {
            EmitPayload(CreateSinglePayload(item));
        }

        private static string BuildGroupBody(List<string> entries, int overflowCount, string moreItemsFormat, string fallbackBody)
        {
            int shown = entries == null ? 0 : Math.Min(entries.Count, MaxMergedEntries);
            if (shown == 0 && overflowCount <= 0)
            {
                return fallbackBody ?? string.Empty;
            }
            StringBuilder builder = new StringBuilder();
            for (int i = 0; i < shown; i++)
            {
                string entry = entries[i];
                if (string.IsNullOrEmpty(entry))
                {
                    continue;
                }
                if (builder.Length > 0)
                {
                    builder.Append('\n');
                }
                builder.Append(entry);
            }
            int hidden = overflowCount + Math.Max(0, (entries?.Count ?? 0) - shown);
            if (hidden > 0)
            {
                if (builder.Length > 0)
                {
                    builder.Append('\n');
                }
                string template = string.IsNullOrEmpty(moreItemsFormat) ? "…+{0}" : moreItemsFormat;
                builder.Append(template.Replace("{0}", hidden.ToString(CultureInfo.InvariantCulture)));
            }
            string result = builder.ToString();
            return string.IsNullOrEmpty(result) ? (fallbackBody ?? string.Empty) : result;
        }

        private static void EnqueueNormal(string xml)
        {
            try
            {
                WinRtToastNative.EnqueueToast(xml, null);
            }
            catch
            {
                // 后台发送失败不应影响游戏主线程。
            }
        }

        private static ToastPayload ArmMergeTimerLocked(PendingGroup group, int mergeWindowMilliseconds)
        {
            if (group == null)
            {
                return null;
            }
            long now = Environment.TickCount64;
            long maxWait = Math.Clamp((long)Math.Max(1, mergeWindowMilliseconds) * 2L, MinAnchorMaxWaitMilliseconds, MaxAnchorMaxWaitMilliseconds);
            long remaining = group.FirstArrivalTimeMs + maxWait - now;
            if (remaining <= 0)
            {
                PendingGroup due = pendingAnchor;
                pendingAnchor = null;
                CancelMergeTimerLocked();
                return CreateGroupPayload(due);
            }
            int delay = (int)Math.Max(1L, Math.Min((long)Math.Max(1, mergeWindowMilliseconds), remaining));
            CancelMergeTimerLocked();
            long token = mergeGeneration;
            mergeTimer = new Timer(OnMergeTimer, token, delay, Timeout.Infinite);
            return null;
        }

        private static void CancelMergeTimerLocked()
        {
            mergeGeneration++;
            if (mergeTimer != null)
            {
                mergeTimer.Dispose();
                mergeTimer = null;
            }
        }

        private static ToastPayload ArmOrphanTimerLocked()
        {
            if (orphanFirst == null)
            {
                return null;
            }
            long now = Environment.TickCount64;
            long remaining = orphanFirstTimeMs + OrphanMaxWaitMilliseconds - now;
            if (remaining <= 0)
            {
                return FlushOrphanLocked();
            }
            int delay = (int)Math.Max(1L, Math.Min(OrphanWaitMilliseconds, remaining));
            CancelOrphanTimerLocked();
            long token = orphanGeneration;
            orphanTimer = new Timer(OnOrphanTimer, token, delay, Timeout.Infinite);
            return null;
        }

        private static void CancelOrphanTimerLocked()
        {
            orphanGeneration++;
            if (orphanTimer != null)
            {
                orphanTimer.Dispose();
                orphanTimer = null;
            }
        }

        private static bool IsDuplicateWithinWindow(string fingerprint)
        {
            long now = Environment.TickCount64;
            lock (SyncRoot)
            {
                if (RecentDedup.Count > 0)
                {
                    List<string> expiredKeys = null;
                    foreach (KeyValuePair<string, long> pair in RecentDedup)
                    {
                        if (now - pair.Value >= DedupWindowMilliseconds)
                        {
                            if (expiredKeys == null)
                            {
                                expiredKeys = new List<string>();
                            }
                            expiredKeys.Add(pair.Key);
                        }
                    }
                    if (expiredKeys != null)
                    {
                        for (int i = 0; i < expiredKeys.Count; i++)
                        {
                            RecentDedup.Remove(expiredKeys[i]);
                        }
                    }
                }
                if (RecentDedup.TryGetValue(fingerprint, out long lastTime)
                    && now - lastTime < DedupWindowMilliseconds)
                {
                    return true;
                }
                if (RecentDedup.Count >= MaxDedupEntries)
                {
                    RecentDedup.Clear();
                }
                RecentDedup[fingerprint] = now;
                return false;
            }
        }

        private static string BuildAttribution(string typeLabel, string categoryLabel)
        {
            string attribution = string.IsNullOrEmpty(categoryLabel)
                ? typeLabel
                : typeLabel + " · " + categoryLabel;
            string colonyName = GetColonyName();
            if (!string.IsNullOrEmpty(colonyName))
            {
                attribution += " · " + colonyName;
            }
            return attribution;
        }

        private static string GetColonyName()
        {
            try
            {
                if (Current.Game == null)
                {
                    return string.Empty;
                }
                Map map = Find.AnyPlayerHomeMap ?? Find.CurrentMap;
                string label = map?.Parent?.Label;
                if (!string.IsNullOrWhiteSpace(label))
                {
                    return ToastXmlBuilder.NormalizeSingleLine(label.StripTags());
                }
                string worldName = Find.World?.info?.name;
                if (!string.IsNullOrWhiteSpace(worldName))
                {
                    return ToastXmlBuilder.NormalizeSingleLine(worldName.StripTags());
                }
            }
            catch
            {
                // 存档未就绪或地图已销毁时忽略殖民地名称。
            }
            return string.Empty;
        }

        private static bool IsLetterCategoryEnabled(MoonLightQoLSettings settings, LetterCategory category)
        {
            switch (category)
            {
                case LetterCategory.Threat:
                    return settings.letterPushThreat;
                case LetterCategory.Quest:
                    return settings.letterPushQuest;
                case LetterCategory.Growth:
                    return settings.letterPushGrowth;
                default:
                    return settings.letterPushOther;
            }
        }

        private static bool IsMessageCategoryEnabled(MoonLightQoLSettings settings, MessageCategory category)
        {
            switch (category)
            {
                case MessageCategory.ThreatBig:
                case MessageCategory.ThreatSmall:
                    return settings.messagePushThreat;
                case MessageCategory.Negative:
                    return settings.messagePushNegative;
                case MessageCategory.TaskCompletion:
                case MessageCategory.SituationResolved:
                case MessageCategory.Positive:
                    return settings.messagePushPositive;
                default:
                    return settings.messagePushNeutral;
            }
        }

        private static LetterCategory ClassifyLetter(LetterDef def)
        {
            if (IsDefNamed(def, "ThreatBig") || IsDefNamed(def, "ThreatSmall") || IsDefNamed(def, "Bossgroup"))
            {
                return LetterCategory.Threat;
            }
            if (IsDefNamed(def, "AcceptVisitors")
                || IsDefNamed(def, "AcceptJoiner")
                || IsDefNamed(def, "AcceptCreepJoiner")
                || IsDefNamed(def, "ChoosePawn")
                || IsDefNamed(def, "RelicHuntInstallationFound"))
            {
                return LetterCategory.Quest;
            }
            if (IsDefNamed(def, "BabyBirth")
                || IsDefNamed(def, "BabyToChild")
                || IsDefNamed(def, "ChildToAdult")
                || IsDefNamed(def, "ChildBirthday"))
            {
                return LetterCategory.Growth;
            }
            return LetterCategory.Other;
        }

        private static MessageCategory ClassifyMessage(MessageTypeDef def)
        {
            if (IsDefNamed(def, "ThreatBig"))
            {
                return MessageCategory.ThreatBig;
            }
            if (IsDefNamed(def, "ThreatSmall"))
            {
                return MessageCategory.ThreatSmall;
            }
            if (IsDefNamed(def, "NegativeEvent")
                || IsDefNamed(def, "NegativeHealthEvent")
                || IsDefNamed(def, "PawnDeath"))
            {
                return MessageCategory.Negative;
            }
            if (IsDefNamed(def, "TaskCompletion"))
            {
                return MessageCategory.TaskCompletion;
            }
            if (IsDefNamed(def, "SituationResolved"))
            {
                return MessageCategory.SituationResolved;
            }
            if (IsDefNamed(def, "PositiveEvent"))
            {
                return MessageCategory.Positive;
            }
            return MessageCategory.Neutral;
        }

        private static bool IsDefNamed<T>(T def, string defName) where T : Def
        {
            if (def == null || string.IsNullOrEmpty(defName))
            {
                return false;
            }
            if (string.Equals(def.defName, defName, StringComparison.Ordinal))
            {
                return true;
            }
            // DLC DefOf 字段在未安装对应 DLC 时可能为空；统一走 DefDatabase 安全查询兜底。
            try
            {
                T named = DefDatabase<T>.GetNamedSilentFail(defName);
                return named != null && ReferenceEquals(def, named);
            }
            catch
            {
                return false;
            }
        }

        private static string GetLetterCategoryLabel(LetterCategory category, bool isMajorThreat)
        {
            switch (category)
            {
                case LetterCategory.Threat:
                    return (isMajorThreat
                        ? "MLQ.Notifications.LetterCatThreatBig"
                        : "MLQ.Notifications.LetterCatThreatSmall").Translate();
                case LetterCategory.Quest:
                    return "MLQ.Notifications.LetterCatQuest".Translate();
                case LetterCategory.Growth:
                    return "MLQ.Notifications.LetterCatGrowth".Translate();
                default:
                    return "MLQ.Notifications.LetterCatOther".Translate();
            }
        }

        private static string GetMessageCategoryLabel(MessageCategory category)
        {
            switch (category)
            {
                case MessageCategory.ThreatBig:
                    return "MLQ.Notifications.MsgCatThreatBig".Translate();
                case MessageCategory.ThreatSmall:
                    return "MLQ.Notifications.MsgCatThreatSmall".Translate();
                case MessageCategory.Negative:
                    return "MLQ.Notifications.MsgCatNegative".Translate();
                case MessageCategory.TaskCompletion:
                    return "MLQ.Notifications.MsgCatTaskComplete".Translate();
                case MessageCategory.SituationResolved:
                    return "MLQ.Notifications.MsgCatResolved".Translate();
                case MessageCategory.Positive:
                    return "MLQ.Notifications.MsgCatPositive".Translate();
                default:
                    return "MLQ.Notifications.MsgCatNeutral".Translate();
            }
        }
    }
}
