using System;
using UnityEngine;
using Verse;

namespace MoonLightQoL
{
    public enum UiVisualStyle
    {
        MaterialDesign3 = 0,
        Windows10Dark = 1
    }

    public class MoonLightQoLSettings : ModSettings
    {
        public bool enableStorageResetGizmo = true;
        public bool disableDevPseudoTranslation = false;
        public bool skipUploadWait = false;
        public bool forceWorkshopUpload = false;
        public bool spaceOnlyPauses = false;
        public bool enableUiAnimations = true;
        public string uiAnimationSpeedPreset = UiAnimationSpeedSlow;
        public bool confirmAltF4Quit = true;

        // ── Mod 更新日志 ──
        public bool enableWorkshopUpdateLog = false;
        public string workshopUpdateLogDraft = string.Empty;
        public bool workshopUpdateLogSyncDescription = false;
        public System.Collections.Generic.Dictionary<string, string> workshopUpdateLogDraftsById = new System.Collections.Generic.Dictionary<string, string>();
        public System.Collections.Generic.Dictionary<string, bool> workshopUpdateLogSyncById = new System.Collections.Generic.Dictionary<string, bool>();

        public string GetWorkshopDraftFor(string key)
        {
            if (!string.IsNullOrEmpty(key) && workshopUpdateLogDraftsById != null && workshopUpdateLogDraftsById.TryGetValue(key, out string draft))
            {
                return draft ?? string.Empty;
            }
            return workshopUpdateLogDraft ?? string.Empty;
        }

        public bool GetWorkshopSyncFor(string key)
        {
            if (!string.IsNullOrEmpty(key) && workshopUpdateLogSyncById != null && workshopUpdateLogSyncById.TryGetValue(key, out bool sync))
            {
                return sync;
            }
            return workshopUpdateLogSyncDescription;
        }

        public void SetWorkshopDraftAndSyncFor(string key, string draft, bool sync)
        {
            if (workshopUpdateLogDraftsById == null)
            {
                workshopUpdateLogDraftsById = new System.Collections.Generic.Dictionary<string, string>();
            }
            if (workshopUpdateLogSyncById == null)
            {
                workshopUpdateLogSyncById = new System.Collections.Generic.Dictionary<string, bool>();
            }
            if (!string.IsNullOrEmpty(key))
            {
                workshopUpdateLogDraftsById[key] = draft ?? string.Empty;
                workshopUpdateLogSyncById[key] = sync;
            }
            workshopUpdateLogDraft = draft ?? string.Empty;
            workshopUpdateLogSyncDescription = sync;
        }

        // ── YAOPT 兼容小补丁 ──
        public bool yaoptCompatProjectEConstructionGuard = true;
        public bool yaoptCompatReplaceStuffFrameCacheGuard = true;

        // ── Need Bar Overflow 页 QoL 睡眠辅助 ──
        public bool sleepQolSmartSchedule = true;
        public float sleepQolDefaultSleepTarget = 1f;
        public float sleepQolHysteresis = 0.15f;
        public bool sleepQolShowCompactGizmo = true;
        public bool sleepQolAntiProcrastination = false;
        public float sleepQolMaxOvertimeHours = 0f;

        // ── 系统通知（进程内原生 WinRT Toast）──
        public bool enableWindowsNotifications = false;
        public bool notifyOnlyWhenUnfocused = true;
        public bool enableLetterPush = true;
        public bool enableMessagePush = true;
        public bool letterPushThreat = true;
        public bool letterPushQuest = true;
        public bool letterPushGrowth = true;
        public bool letterPushOther = true;
        public bool messagePushThreat = true;
        public bool messagePushNegative = true;
        public bool messagePushPositive = true;
        public bool messagePushNeutral = true;
        /// <summary>通知合并窗口（秒）：0 / 1 / 2 / 5。</summary>
        public int notificationMergeWindowOption = 2;
        public bool notificationShortTimeDedup = false;
        public bool notificationMuteNonThreat = false;

        public string uiStyle = "MD3";

        public const string UiAnimationSpeedSlow = "Slow";
        public const string UiAnimationSpeedStandard = "Standard";
        public const string UiAnimationSpeedFast = "Fast";
        public const float UiAnimationScaleSlow = 0.65f;
        public const float UiAnimationScaleStandard = 0.85f;
        public const float UiAnimationScaleFast = 1.0f;
        public const int WorkshopDescriptionSoftLimit = 7600;
        public const int WorkshopDescriptionHardLimit = 8000;

        public static string NormalizeUiAnimationSpeedPreset(string value)
        {
            if (string.Equals(value, UiAnimationSpeedStandard, StringComparison.OrdinalIgnoreCase))
            {
                return UiAnimationSpeedStandard;
            }
            if (string.Equals(value, UiAnimationSpeedFast, StringComparison.OrdinalIgnoreCase))
            {
                return UiAnimationSpeedFast;
            }
            return UiAnimationSpeedSlow;
        }

        public static float UiAnimationScaleForPreset(string value)
        {
            switch (NormalizeUiAnimationSpeedPreset(value))
            {
                case UiAnimationSpeedStandard:
                    return UiAnimationScaleStandard;
                case UiAnimationSpeedFast:
                    return UiAnimationScaleFast;
                default:
                    return UiAnimationScaleSlow;
            }
        }

        public float UiAnimationSpeedScale => UiAnimationScaleForPreset(uiAnimationSpeedPreset);

        public int UiAnimationSpeedIndex
        {
            get
            {
                switch (NormalizeUiAnimationSpeedPreset(uiAnimationSpeedPreset))
                {
                    case UiAnimationSpeedStandard:
                        return 1;
                    case UiAnimationSpeedFast:
                        return 2;
                    default:
                        return 0;
                }
            }
            set
            {
                switch (value)
                {
                    case 1:
                        uiAnimationSpeedPreset = UiAnimationSpeedStandard;
                        break;
                    case 2:
                        uiAnimationSpeedPreset = UiAnimationSpeedFast;
                        break;
                    default:
                        uiAnimationSpeedPreset = UiAnimationSpeedSlow;
                        break;
                }
            }
        }

        public static int NormalizeNotificationMergeWindowOption(int seconds)
        {
            switch (seconds)
            {
                case 0:
                case 1:
                case 2:
                case 5:
                    return seconds;
                default:
                    return 2;
            }
        }

        public int NotificationMergeWindowSeconds => NormalizeNotificationMergeWindowOption(notificationMergeWindowOption);

        public int NotificationMergeWindowMilliseconds => NotificationMergeWindowSeconds * 1000;

        public void ResetNotificationDefaults()
        {
            enableWindowsNotifications = false;
            notifyOnlyWhenUnfocused = true;
            enableLetterPush = true;
            enableMessagePush = true;
            letterPushThreat = true;
            letterPushQuest = true;
            letterPushGrowth = true;
            letterPushOther = true;
            messagePushThreat = true;
            messagePushNegative = true;
            messagePushPositive = true;
            messagePushNeutral = true;
            notificationMergeWindowOption = 2;
            notificationShortTimeDedup = false;
            notificationMuteNonThreat = false;
        }

        public UiVisualStyle UiStyle
        {
            get
            {
                if (string.Equals(uiStyle, "Win10", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(uiStyle, "Windows10", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(uiStyle, "Windows10Dark", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(uiStyle, "Fluent", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(uiStyle, "FluentDesign", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(uiStyle, "Fluent2", StringComparison.OrdinalIgnoreCase))
                {
                    return UiVisualStyle.Windows10Dark;
                }
                return UiVisualStyle.MaterialDesign3;
            }
            set
            {
                uiStyle = value == UiVisualStyle.Windows10Dark ? "Win10" : "MD3";
            }
        }

        private static float SafeClampSetting(float value, float min, float max, float fallback)
        {
            if (float.IsNaN(value) || float.IsInfinity(value))
            {
                return fallback;
            }
            return Mathf.Clamp(value, min, max);
        }

        public override void ExposeData()
        {
            Scribe_Values.Look(ref enableStorageResetGizmo, "enableStorageResetGizmo", true);
            Scribe_Values.Look(ref disableDevPseudoTranslation, "disableDevPseudoTranslation", false);
            Scribe_Values.Look(ref skipUploadWait, "skipUploadWait", false);
            Scribe_Values.Look(ref forceWorkshopUpload, "forceWorkshopUpload", false);
            Scribe_Values.Look(ref spaceOnlyPauses, "spaceOnlyPauses", false);
            Scribe_Values.Look(ref enableUiAnimations, "enableUiAnimations", true);
            Scribe_Values.Look(ref uiAnimationSpeedPreset, "uiAnimationSpeedPreset", UiAnimationSpeedSlow);
            uiAnimationSpeedPreset = NormalizeUiAnimationSpeedPreset(uiAnimationSpeedPreset);
            Scribe_Values.Look(ref confirmAltF4Quit, "confirmAltF4Quit", true);
            Scribe_Values.Look(ref enableWorkshopUpdateLog, "enableWorkshopUpdateLog", false);
            Scribe_Values.Look(ref workshopUpdateLogDraft, "workshopUpdateLogDraft", string.Empty);
            Scribe_Values.Look(ref workshopUpdateLogSyncDescription, "workshopUpdateLogSyncDescription", false);
            Scribe_Collections.Look(ref workshopUpdateLogDraftsById, "workshopUpdateLogDraftsById", LookMode.Value, LookMode.Value);
            Scribe_Collections.Look(ref workshopUpdateLogSyncById, "workshopUpdateLogSyncById", LookMode.Value, LookMode.Value);
            if (workshopUpdateLogDraftsById == null)
            {
                workshopUpdateLogDraftsById = new System.Collections.Generic.Dictionary<string, string>();
            }
            if (workshopUpdateLogSyncById == null)
            {
                workshopUpdateLogSyncById = new System.Collections.Generic.Dictionary<string, bool>();
            }
            Scribe_Values.Look(ref yaoptCompatProjectEConstructionGuard, "yaoptCompatProjectEConstructionGuard", true);
            Scribe_Values.Look(ref yaoptCompatReplaceStuffFrameCacheGuard, "yaoptCompatReplaceStuffFrameCacheGuard", true);
            Scribe_Values.Look(ref sleepQolSmartSchedule, "sleepQolSmartSchedule", true);
            Scribe_Values.Look(ref sleepQolDefaultSleepTarget, "sleepQolDefaultSleepTarget", 1f);
            Scribe_Values.Look(ref sleepQolHysteresis, "sleepQolHysteresis", 0.15f);
            Scribe_Values.Look(ref sleepQolShowCompactGizmo, "sleepQolShowCompactGizmo", true);
            Scribe_Values.Look(ref sleepQolAntiProcrastination, "sleepQolAntiProcrastination", false);
            Scribe_Values.Look(ref sleepQolMaxOvertimeHours, "sleepQolMaxOvertimeHours", 0f);
            sleepQolDefaultSleepTarget = SafeClampSetting(sleepQolDefaultSleepTarget, 0f, 10f, 1f);
            sleepQolHysteresis = SafeClampSetting(sleepQolHysteresis, 0.05f, 0.35f, 0.15f);
            sleepQolMaxOvertimeHours = SafeClampSetting(sleepQolMaxOvertimeHours, 0f, 8f, 0f);
            Scribe_Values.Look(ref enableWindowsNotifications, "enableWindowsNotifications", false);
            Scribe_Values.Look(ref notifyOnlyWhenUnfocused, "notifyOnlyWhenUnfocused", true);
            Scribe_Values.Look(ref enableLetterPush, "enableLetterPush", true);
            Scribe_Values.Look(ref enableMessagePush, "enableMessagePush", true);
            Scribe_Values.Look(ref letterPushThreat, "letterPushThreat", true);
            Scribe_Values.Look(ref letterPushQuest, "letterPushQuest", true);
            Scribe_Values.Look(ref letterPushGrowth, "letterPushGrowth", true);
            Scribe_Values.Look(ref letterPushOther, "letterPushOther", true);
            Scribe_Values.Look(ref messagePushThreat, "messagePushThreat", true);
            Scribe_Values.Look(ref messagePushNegative, "messagePushNegative", true);
            Scribe_Values.Look(ref messagePushPositive, "messagePushPositive", true);
            Scribe_Values.Look(ref messagePushNeutral, "messagePushNeutral", true);
            Scribe_Values.Look(ref notificationMergeWindowOption, "notificationMergeWindowOption", 2);
            Scribe_Values.Look(ref notificationShortTimeDedup, "notificationShortTimeDedup", false);
            Scribe_Values.Look(ref notificationMuteNonThreat, "notificationMuteNonThreat", false);
            notificationMergeWindowOption = NormalizeNotificationMergeWindowOption(notificationMergeWindowOption);
            Scribe_Values.Look(ref uiStyle, "uiStyle", "MD3");
            if (string.IsNullOrEmpty(uiStyle))
            {
                uiStyle = "MD3";
            }
        }
    }
}
