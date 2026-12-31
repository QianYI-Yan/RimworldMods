using System;
using System.Collections.Generic;
using System.Text;
using MoonLightQoL.UiKit.Core;
using MoonLightQoL.YaOpt;
using UnityEngine;
using Verse;

namespace MoonLightQoL.UI
{
    public partial class MoonLightQoLPanel
    {
        private const float YaOptCardPadding = 16f;
        private const float YaOptCardGap = 12f;
        private const float YaOptGuardGap = 8f;

        private static readonly string[] YaOptTimeWatchOptions = { "OptFastThingPhase", "OptFastTickInterval" };
        private static readonly string[] YaOptAccelOptions = { "OptFastThingPhase", "OptMinifiedTickRate" };
        private static readonly string[] YaOptNboOptions = { "OptFoodNeedLocalHoist" };

        private Vector2 yaOptScrollPosition;
        private string yaOptStatusMessage = string.Empty;
        private float yaOptStatusMessageUntil;
        private readonly UiFlowLayout yaOptGuardFlow = new UiFlowLayout(78380, 15f);
        private readonly List<UiFlowItem> yaOptGuardFlowItems = new List<UiFlowItem>(2);
        private readonly float[] yaOptGuardSlotWidths = new float[2];
        private readonly UiFlowLayout yaOptDiagFlow = new UiFlowLayout(78385, 15f);
        private readonly List<UiFlowItem> yaOptDiagFlowItems = new List<UiFlowItem>(3);
        private readonly float[] yaOptDiagSlotWidths = new float[3];
        private float yaOptGuardCardHeight;
        private int yaOptPresenceCacheFrame = -1;
        private float yaOptDiagCacheUntilUnscaledTime;
        private readonly Dictionary<string, (string Text, bool AnyEnabled, Color Color)> yaOptDiagCache =
            new Dictionary<string, (string, bool, Color)>(StringComparer.Ordinal);
        private bool yaOptProjectEPresent;
        private bool yaOptReplaceStuffPresent;
        private bool yaOptAccelerationTorchPresent;
        private bool yaOptNeedBarOverflowPresent;

        private void RefreshYaOptPresenceCache()
        {
            int frame = Time.frameCount;
            if (yaOptPresenceCacheFrame == frame)
            {
                return;
            }
            yaOptPresenceCacheFrame = frame;
            yaOptProjectEPresent = YaOptBridge.IsProjectEPresent;
            yaOptReplaceStuffPresent = YaOptBridge.IsReplaceStuffPresent;
            yaOptAccelerationTorchPresent = YaOptBridge.IsAccelerationTorchPresent;
            yaOptNeedBarOverflowPresent = YaOptBridge.IsNeedBarOverflowPresent;
        }

        private void DrawYaOptPage(Rect rect)
        {
            if (!YaOptBridge.IsAvailable)
            {
                return;
            }
            RefreshYaOptPresenceCache();

            float y = rect.y;
            DrawPageTitleWithInfo(new Rect(rect.x, y, rect.width, PageTitleHeight), "MLQ.YaOptTitle", "MLQ.YaOptDetailTip");
            y += PageTitleHeight + 4f;
            y += UiText.DrawWrappedCaption(rect.x, y, rect.width, "MLQ.YaOptDesc".Translate()) + 8f;

            Rect scrollRect = new Rect(rect.x, y, rect.width, Mathf.Max(0f, rect.yMax - y));
            if (scrollRect.height <= 12f)
            {
                return;
            }
            float contentWidth = Mathf.Max(160f, scrollRect.width - ScrollbarReserve);
            UpdateYaOptLayout(contentWidth);
            float totalHeight = MeasureYaOptContent(contentWidth);
            float maxScroll = Mathf.Max(0f, totalHeight - scrollRect.height);
            yaOptScrollPosition.x = 0f;
            yaOptScrollPosition.y = Mathf.Clamp(yaOptScrollPosition.y, 0f, maxScroll);
            UiWidgets.BeginScrollView(scrollRect, ref yaOptScrollPosition, new Rect(0f, 0f, contentWidth, totalHeight), 78300);
            try
            {
                DrawYaOptContent(new Rect(0f, 0f, contentWidth, totalHeight));
            }
            finally
            {
                UiWidgets.EndScrollView(scrollRect, ref yaOptScrollPosition, totalHeight, 78300, 8f);
            }
        }

        private void UpdateYaOptLayout(float contentWidth)
        {
            float innerWidth = Mathf.Max(120f, contentWidth - YaOptCardPadding * 2f);
            int columns = innerWidth >= 760f ? 2 : 1;
            UiFlowLayout.ComputeColumns(innerWidth, columns, YaOptGuardGap, null, null, yaOptGuardSlotWidths);
            float rowWidth = yaOptGuardSlotWidths[0];

            MoonLightQoLSettings settings = MoonLightQoLMod.Settings;
            bool projSetting = settings == null || settings.yaoptCompatProjectEConstructionGuard;
            bool replaceSetting = settings == null || settings.yaoptCompatReplaceStuffFrameCacheGuard;
            string projStatus = BuildYaOptGuardStatusText(
                ProjectEConstructionGuard.ModDetected,
                ProjectEConstructionGuard.State,
                projSetting,
                ProjectEConstructionGuard.StatusDetail,
                out _);
            string replaceStatus = BuildYaOptGuardStatusText(
                ReplaceStuffFrameCacheGuard.ModDetected,
                ReplaceStuffFrameCacheGuard.State,
                replaceSetting,
                ReplaceStuffFrameCacheGuard.StatusDetail,
                out _);

            yaOptGuardFlowItems.Clear();
            yaOptGuardFlowItems.Add(new UiFlowItem(MeasureYaOptGuardRowHeight(rowWidth, "MLQ.YaOptGuardProjectE", projStatus)));
            yaOptGuardFlowItems.Add(new UiFlowItem(MeasureYaOptGuardRowHeight(rowWidth, "MLQ.YaOptGuardReplaceStuff", replaceStatus)));
            yaOptGuardFlow.Update(innerWidth, columns, yaOptGuardFlowItems, YaOptGuardGap);

            float descHeight = UiText.CalcCaptionHeight("MLQ.YaOptGuardsDesc".Translate(), innerWidth);
            yaOptGuardCardHeight = YaOptCardPadding * 2f + 28f + descHeight + 10f + Mathf.Max(1f, yaOptGuardFlow.EffectiveHeight) + 4f;
        }

        private float MeasureYaOptGuardRowHeight(float width, string labelKey, string statusText)
        {
            float innerWidth = Mathf.Max(40f, width - 24f);
            float toggleWidth = Mathf.Min(UiTheme.ToggleReserveWidth, Mathf.Max(52f, innerWidth * 0.22f));
            float labelWidth = Mathf.Max(40f, innerWidth - toggleWidth - 12f);
            float labelHeight = CalcWrappedHeight(labelKey.Translate(), labelWidth);
            float topHeight = Mathf.Max(30f, labelHeight);
            float statusHeight = Mathf.Max(18f, UiText.CalcCaptionHeight(statusText, innerWidth));
            return 9f + topHeight + 4f + statusHeight + 8f;
        }

        private static string BuildYaOptGuardStatusText(
            bool modDetected,
            CompatGuardState state,
            bool settingEnabled,
            string detail,
            out Color statusColor)
        {
            statusColor = UiTheme.OnSurfaceVariant;
            if (!modDetected)
            {
                return "MLQ.YaOptGuardNotDetected".Translate();
            }
            if (!YaOptBridge.IsAvailable)
            {
                return "MLQ.YaOptGuardYaOptInactive".Translate();
            }
            switch (state)
            {
                case CompatGuardState.Active:
                    statusColor = settingEnabled ? UiTheme.Primary : UiTheme.OnSurfaceVariant;
                    return settingEnabled ? "MLQ.YaOptGuardActive".Translate() : "MLQ.YaOptGuardSwitchedOff".Translate();
                case CompatGuardState.Degraded:
                    statusColor = UiTheme.Error;
                    return "MLQ.YaOptGuardDegraded".Translate(detail ?? string.Empty);
                default:
                    return "MLQ.YaOptGuardInactive".Translate();
            }
        }

        private float MeasureYaOptContent(float width)
        {
            return yaOptGuardCardHeight + YaOptCardGap + MeasureYaOptDiagnosticsCardHeight(width);
        }

        private float MeasureYaOptDiagnosticsCardHeight(float width)
        {
            float innerWidth = Mathf.Max(60f, width - YaOptCardPadding * 2f);
            float descHeight = UiText.CalcCaptionHeight("MLQ.YaOptDiagDesc".Translate(), innerWidth);
            int cols = UiFlowLayout.ComputeResponsiveColumns(innerWidth, 380f, YaOptGuardGap, 1, 3);
            UiFlowLayout.ComputeColumns(innerWidth, cols, YaOptGuardGap, null, null, yaOptDiagSlotWidths);
            float rowW = yaOptDiagSlotWidths[0];
            yaOptDiagFlowItems.Clear();
            yaOptDiagFlowItems.Add(new UiFlowItem(MeasureYaOptDiagRowHeight(rowW, "MLQ.YaOptDiagTimeWatchTitle", "MLQ.YaOptDiagTimeWatchDesc", "MLQ.YaOptDiagTimeWatchHint", YaOptTimeWatchOptions, yaOptProjectEPresent)));
            yaOptDiagFlowItems.Add(new UiFlowItem(MeasureYaOptDiagRowHeight(rowW, "MLQ.YaOptDiagAccelTitle", "MLQ.YaOptDiagAccelDesc", "MLQ.YaOptDiagAccelHint", YaOptAccelOptions, yaOptAccelerationTorchPresent)));
            yaOptDiagFlowItems.Add(new UiFlowItem(MeasureYaOptDiagRowHeight(rowW, "MLQ.YaOptDiagNboTitle", "MLQ.YaOptDiagNboDesc", "MLQ.YaOptDiagNboHint", YaOptNboOptions, yaOptNeedBarOverflowPresent)));
            yaOptDiagFlow.Update(innerWidth, cols, yaOptDiagFlowItems, YaOptGuardGap);
            return YaOptCardPadding * 2f + 28f + descHeight + 10f + yaOptDiagFlow.EffectiveHeight + 8f + 32f;
        }

        private float MeasureYaOptDiagRowHeight(float innerWidth, string titleKey, string descKey, string hintKey, string[] optionIds, bool modDetected)
        {
            float rowInnerWidth = Mathf.Max(40f, innerWidth - 24f);
            bool wide = rowInnerWidth >= 680f;
            float buttonWidth = wide ? Mathf.Min(160f, rowInnerWidth * 0.25f) : Mathf.Min(200f, rowInnerWidth);
            float contentWidth = wide ? Mathf.Max(80f, rowInnerWidth - buttonWidth - 12f) : rowInnerWidth;
            string stateText = BuildYaOptDiagStateText(optionIds, modDetected, out bool anyEnabled, out _);
            float titleHeight = Mathf.Max(22f, UiText.CalcWrappedHeight(titleKey.Translate(), contentWidth));
            float descHeight = UiText.CalcCaptionHeight(descKey.Translate(), contentWidth);
            float hintHeight = UiText.CalcCaptionHeight(hintKey.Translate(), contentWidth);
            float statusWidth = wide ? contentWidth : rowInnerWidth;
            float statusHeight = Mathf.Max(18f, UiText.CalcCaptionHeight(stateText, statusWidth));
            float height = 8f + titleHeight + 2f + descHeight + 3f + hintHeight + 4f + statusHeight + 8f;
            if (!wide && modDetected && anyEnabled)
            {
                height += 4f + 30f + 6f;
            }
            return height;
        }

        private string BuildYaOptDiagStateText(string[] optionIds, bool modDetected, out bool anyEnabled, out Color stateColor)
        {
            string cacheKey = (modDetected ? "1:" : "0:") + string.Join("|", optionIds);
            float now = Time.unscaledTime;
            if (now <= yaOptDiagCacheUntilUnscaledTime && yaOptDiagCache.TryGetValue(cacheKey, out var cached))
            {
                anyEnabled = cached.AnyEnabled;
                stateColor = cached.Color;
                return cached.Text;
            }
            string stateText;
            stateColor = UiTheme.OnSurfaceVariant;
            anyEnabled = false;
            bool anyFound = false;
            StringBuilder list = new StringBuilder();
            if (!modDetected)
            {
                stateText = "MLQ.YaOptGuardNotDetected".Translate();
            }
            else
            {
                for (int i = 0; i < optionIds.Length; i++)
                {
                    YaOptBridge.OptionState state = YaOptBridge.GetOptionState(optionIds[i]);
                    if (!state.Found)
                    {
                        continue;
                    }
                    anyFound = true;
                    if (state.Enabled)
                    {
                        anyEnabled = true;
                        if (list.Length > 0)
                        {
                            list.Append(" / ");
                        }
                        list.Append(optionIds[i]);
                    }
                }
                if (!anyFound)
                {
                    stateText = "MLQ.YaOptOptionMissing".Translate();
                }
                else if (anyEnabled)
                {
                    stateText = "MLQ.YaOptDiagEnabled".Translate(list.ToString());
                    stateColor = UiTheme.Error;
                }
                else
                {
                    stateText = "MLQ.YaOptDiagAllOff".Translate();
                    stateColor = UiTheme.Primary;
                }
            }
            yaOptDiagCacheUntilUnscaledTime = now + 0.5f;
            yaOptDiagCache[cacheKey] = (stateText, anyEnabled, stateColor);
            return stateText;
        }

        private void DrawYaOptContent(Rect content)
        {
            float width = content.width;
            float y = content.y;

            Rect guardCard = new Rect(content.x, y, width, yaOptGuardCardHeight);
            UiWidgets.DrawCard(guardCard, UiTheme.SurfaceContainer);
            DrawYaOptGuardsCard(guardCard);
            y += yaOptGuardCardHeight + YaOptCardGap;

            float diagCardHeight = MeasureYaOptDiagnosticsCardHeight(width);
            Rect diagCard = new Rect(content.x, y, width, diagCardHeight);
            UiWidgets.DrawCard(diagCard, UiTheme.SurfaceContainer);
            DrawYaOptDiagnosticsCard(diagCard);
        }

        private void DrawYaOptGuardsCard(Rect card)
        {
            float innerX = card.x + YaOptCardPadding;
            float innerWidth = Mathf.Max(60f, card.width - YaOptCardPadding * 2f);
            float y = card.y + YaOptCardPadding;
            UiText.DrawSectionTitle(new Rect(innerX, y, innerWidth, 26f), "MLQ.YaOptGuardsTitle".Translate());
            y += 28f;
            string desc = "MLQ.YaOptGuardsDesc".Translate();
            float descHeight = UiText.CalcCaptionHeight(desc, innerWidth);
            UiText.DrawWrappedCaption(new Rect(innerX, y, innerWidth, descHeight), desc);
            UiTooltip.Register(new Rect(innerX, card.y + YaOptCardPadding, innerWidth, 28f + descHeight), desc);
            y += descHeight + 10f;

            Rect flowOrigin = new Rect(innerX, y, innerWidth, Mathf.Max(1f, yaOptGuardFlow.EffectiveHeight));
            for (int i = 0; i < 2; i++)
            {
                Rect localDraw = yaOptGuardFlow.DrawRect(i);
                Rect targetRect = yaOptGuardFlow.TargetRect(i);
                Rect drawRect = new Rect(flowOrigin.x + localDraw.x, flowOrigin.y + localDraw.y, localDraw.width, localDraw.height);
                UiWidgets.DrawSurfaceTile(drawRect, UiTheme.SurfaceContainerHigh);
                GUI.BeginGroup(drawRect);
                try
                {
                    DrawYaOptGuardRowContent(UiFlowLayout.LocalContentRect(targetRect), i);
                }
                finally
                {
                    GUI.EndGroup();
                }
                string descKey = i == 0 ? "MLQ.YaOptGuardProjectEDesc" : "MLQ.YaOptGuardReplaceStuffDesc";
                UiTooltip.Register(drawRect, descKey.Translate());
            }
        }

        private void DrawYaOptGuardRowContent(Rect row, int index)
        {
            bool isProjectE = index == 0;
            string labelKey = isProjectE ? "MLQ.YaOptGuardProjectE" : "MLQ.YaOptGuardReplaceStuff";
            float innerX = row.x + 12f;
            float innerWidth = Mathf.Max(40f, row.width - 24f);
            float toggleWidth = Mathf.Min(UiTheme.ToggleReserveWidth, Mathf.Max(52f, innerWidth * 0.22f));
            float labelWidth = Mathf.Max(40f, innerWidth - toggleWidth - 12f);
            string label = labelKey.Translate();
            float labelHeight = CalcWrappedHeight(label, labelWidth);
            float topHeight = Mathf.Max(30f, labelHeight);
            DrawWrappedText(new Rect(innerX, row.y + 9f, labelWidth, labelHeight), label, UiTheme.OnSurface, GameFont.Small);

            MoonLightQoLSettings settings = MoonLightQoLMod.Settings;
            bool settingEnabled = isProjectE
                ? (settings == null || settings.yaoptCompatProjectEConstructionGuard)
                : (settings == null || settings.yaoptCompatReplaceStuffFrameCacheGuard);
            bool modDetected = isProjectE ? ProjectEConstructionGuard.ModDetected : ReplaceStuffFrameCacheGuard.ModDetected;
            CompatGuardState state = isProjectE ? ProjectEConstructionGuard.State : ReplaceStuffFrameCacheGuard.State;
            string detail = isProjectE ? ProjectEConstructionGuard.StatusDetail : ReplaceStuffFrameCacheGuard.StatusDetail;

            bool newValue = UiWidgets.ToggleSwitch(
                new Rect(row.xMax - 12f - toggleWidth, row.y + 9f, toggleWidth, 30f),
                settingEnabled,
                isProjectE ? 78390 : 78391,
                UiTheme.SurfaceContainerHigh,
                "MLQ.ToggleOn".Translate(),
                "MLQ.ToggleOff".Translate());
            if (newValue != settingEnabled && settings != null)
            {
                if (isProjectE)
                {
                    settings.yaoptCompatProjectEConstructionGuard = newValue;
                }
                else
                {
                    settings.yaoptCompatReplaceStuffFrameCacheGuard = newValue;
                    ReplaceStuffFrameCacheGuard.OnSettingChanged();
                }
                MoonLightQoLMod.Instance?.MarkSettingsDirty();
                MoonLightQoLMod.Instance?.SaveSettings();
                settingEnabled = newValue;
                yaOptDiagCache.Clear();
                yaOptDiagCacheUntilUnscaledTime = 0f;
            }

            string statusText = BuildYaOptGuardStatusText(modDetected, state, settingEnabled, detail, out Color statusColor);
            float statusY = row.y + 9f + topHeight + 4f;
            float statusHeight = Mathf.Max(18f, UiText.CalcCaptionHeight(statusText, innerWidth));
            UiText.DrawLabel(
                new Rect(innerX, statusY, innerWidth, Mathf.Max(1f, row.yMax - statusY - 8f)),
                statusText,
                statusColor,
                TextAnchor.UpperLeft,
                GameFont.Tiny,
                wrap: true);
        }

        private void DrawYaOptDiagnosticsCard(Rect card)
        {
            float innerX = card.x + YaOptCardPadding;
            float innerWidth = Mathf.Max(60f, card.width - YaOptCardPadding * 2f);
            float y = card.y + YaOptCardPadding;
            UiText.DrawSectionTitle(new Rect(innerX, y, innerWidth, 26f), "MLQ.YaOptDiagTitle".Translate());
            y += 28f;
            string diagDesc = "MLQ.YaOptDiagDesc".Translate();
            float descHeight = UiText.CalcCaptionHeight(diagDesc, innerWidth);
            UiText.DrawWrappedCaption(new Rect(innerX, y, innerWidth, descHeight), diagDesc);
            UiTooltip.Register(new Rect(innerX, card.y + YaOptCardPadding, innerWidth, 28f + descHeight), diagDesc);
            y += descHeight + 10f;

            string[] timeWatchOptions = YaOptTimeWatchOptions;
            string[] accelOptions = YaOptAccelOptions;
            string[] nboOptions = YaOptNboOptions;

            int cols = UiFlowLayout.ComputeResponsiveColumns(innerWidth, 380f, YaOptGuardGap, 1, 3);
            UiFlowLayout.ComputeColumns(innerWidth, cols, YaOptGuardGap, null, null, yaOptDiagSlotWidths);
            float rowW = yaOptDiagSlotWidths[0];
            yaOptDiagFlowItems.Clear();
            yaOptDiagFlowItems.Add(new UiFlowItem(MeasureYaOptDiagRowHeight(rowW, "MLQ.YaOptDiagTimeWatchTitle", "MLQ.YaOptDiagTimeWatchDesc", "MLQ.YaOptDiagTimeWatchHint", timeWatchOptions, yaOptProjectEPresent)));
            yaOptDiagFlowItems.Add(new UiFlowItem(MeasureYaOptDiagRowHeight(rowW, "MLQ.YaOptDiagAccelTitle", "MLQ.YaOptDiagAccelDesc", "MLQ.YaOptDiagAccelHint", accelOptions, yaOptAccelerationTorchPresent)));
            yaOptDiagFlowItems.Add(new UiFlowItem(MeasureYaOptDiagRowHeight(rowW, "MLQ.YaOptDiagNboTitle", "MLQ.YaOptDiagNboDesc", "MLQ.YaOptDiagNboHint", nboOptions, yaOptNeedBarOverflowPresent)));
            yaOptDiagFlow.Update(innerWidth, cols, yaOptDiagFlowItems, YaOptGuardGap);

            for (int i = 0; i < 3; i++)
            {
                Rect drawRect = yaOptDiagFlow.DrawRect(i);
                Rect targetRect = yaOptDiagFlow.TargetRect(i);
                Rect hostRect = new Rect(innerX + drawRect.x, y + drawRect.y, drawRect.width, drawRect.height);
                Rect localRect = UiFlowLayout.LocalContentRect(targetRect);
                GUI.BeginGroup(hostRect);
                try
                {
                    if (i == 0)
                    {
                        DrawYaOptDiagRow(localRect, "MLQ.YaOptDiagTimeWatchTitle", "MLQ.YaOptDiagTimeWatchDesc", yaOptProjectEPresent, timeWatchOptions, "MLQ.YaOptDiagTimeWatchHint", 78340, "MLQ.YaOptDiagDisableButton", "MLQ.YaOptDiagTimeWatchConfirmTitle", "MLQ.YaOptDiagTimeWatchConfirmText");
                    }
                    else if (i == 1)
                    {
                        DrawYaOptDiagRow(localRect, "MLQ.YaOptDiagAccelTitle", "MLQ.YaOptDiagAccelDesc", yaOptAccelerationTorchPresent, accelOptions, "MLQ.YaOptDiagAccelHint", 78350, "MLQ.YaOptDiagDisableButton", "MLQ.YaOptDiagAccelConfirmTitle", "MLQ.YaOptDiagAccelConfirmText");
                    }
                    else
                    {
                        DrawYaOptDiagRow(localRect, "MLQ.YaOptDiagNboTitle", "MLQ.YaOptDiagNboDesc", yaOptNeedBarOverflowPresent, nboOptions, "MLQ.YaOptDiagNboHint", 78360, "MLQ.YaOptDiagDisableButton", "MLQ.YaOptDiagNboConfirmTitle", "MLQ.YaOptDiagNboConfirmText");
                    }
                }
                finally
                {
                    GUI.EndGroup();
                }
            }
            y += yaOptDiagFlow.EffectiveHeight + 8f;

            Rect copyRect = new Rect(innerX, y, Mathf.Min(240f, innerWidth), 32f);
            if (UiWidgets.Button(copyRect, "MLQ.YaOptDiagCopyButton".Translate(), false, 78370))
            {
                CopyYaOptDiagnostics();
            }
            UiTooltip.Register(copyRect, "MLQ.YaOptDiagCopyButton".Translate());
            if (!string.IsNullOrEmpty(yaOptStatusMessage) && Time.unscaledTime <= yaOptStatusMessageUntil)
            {
                float statusX = copyRect.xMax + 12f;
                UiText.DrawLabel(
                    new Rect(statusX, copyRect.y, Mathf.Max(20f, innerX + innerWidth - statusX), copyRect.height),
                    yaOptStatusMessage,
                    UiTheme.OnSurfaceVariant,
                    TextAnchor.MiddleLeft,
                    GameFont.Tiny);
            }
        }

        private void DrawYaOptDiagRow(
            Rect row,
            string titleKey,
            string descKey,
            bool modDetected,
            string[] optionIds,
            string hintKey,
            int animBase,
            string buttonKey,
            string confirmTitleKey,
            string confirmTextKey)
        {
            UiWidgets.DrawSurfaceTile(row, UiTheme.SurfaceContainerHigh);
            float innerX = row.x + 12f;
            float innerWidth = Mathf.Max(40f, row.width - 24f);
            bool wide = innerWidth >= 680f;
            float buttonWidth = wide ? Mathf.Min(160f, innerWidth * 0.25f) : Mathf.Min(200f, innerWidth);
            float contentWidth = wide ? Mathf.Max(80f, innerWidth - buttonWidth - 12f) : innerWidth;
            string title = titleKey.Translate();
            float y = row.y + 8f;
            float titleHeight = Mathf.Max(22f, UiText.CalcWrappedHeight(title, contentWidth));
            UiText.DrawSectionTitle(new Rect(innerX, y, contentWidth, titleHeight), title, UiTheme.OnSurface);
            y += titleHeight + 2f;
            float descHeight = UiText.CalcCaptionHeight(descKey.Translate(), contentWidth);
            UiText.DrawWrappedCaption(new Rect(innerX, y, contentWidth, descHeight), descKey.Translate());
            y += descHeight + 3f;
            float hintHeight = UiText.CalcCaptionHeight(hintKey.Translate(), contentWidth);
            UiText.DrawWrappedCaption(new Rect(innerX, y, contentWidth, hintHeight), hintKey.Translate());
            y += hintHeight + 4f;

            string stateText = BuildYaOptDiagStateText(optionIds, modDetected, out bool anyEnabled, out Color stateColor);
            float statusWidth = wide ? contentWidth : innerWidth;
            float statusHeight = Mathf.Max(18f, UiText.CalcCaptionHeight(stateText, statusWidth));
            UiText.DrawLabel(
                new Rect(innerX, y, statusWidth, statusHeight),
                stateText,
                stateColor,
                TextAnchor.UpperLeft,
                GameFont.Tiny,
                wrap: true);
            y += statusHeight + 8f;

            if (modDetected && anyEnabled)
            {
                Rect buttonRect = wide
                    ? new Rect(row.xMax - 12f - buttonWidth, row.y + (row.height - 32f) * 0.5f, buttonWidth, 32f)
                    : new Rect(row.xMax - 12f - buttonWidth, y + 4f, buttonWidth, 30f);
                if (UiWidgets.Button(buttonRect, buttonKey.Translate(), false, animBase))
                {
                    OpenYaOptDisableConfirm(confirmTitleKey, confirmTextKey, optionIds);
                }
                UiTooltip.Register(buttonRect, hintKey.Translate());
            }
            UiTooltip.Register(row, descKey.Translate());
        }

        private void OpenYaOptDisableConfirm(string titleKey, string textKey, string[] optionIds)
        {
            if (Find.WindowStack == null || optionIds == null || optionIds.Length == 0)
            {
                return;
            }
            List<string> enabledIds = new List<string>();
            bool restartHint = false;
            for (int i = 0; i < optionIds.Length; i++)
            {
                YaOptBridge.OptionState state = YaOptBridge.GetOptionState(optionIds[i]);
                if (!state.Found || !state.Enabled)
                {
                    continue;
                }
                enabledIds.Add(optionIds[i]);
                if (state.RequiresRestart || YaOptBridge.IsRestartRequiredOption(optionIds[i]))
                {
                    restartHint = true;
                }
            }
            if (enabledIds.Count == 0)
            {
                return;
            }
            string ids = string.Join(" / ", enabledIds);
            string text = textKey.Translate(ids);
            text += "\n\n" + (restartHint
                ? "MLQ.YaOptDisableConfirmRestartNotice".Translate()
                : "MLQ.YaOptDisableConfirmReloadNotice".Translate());
            Dialog_UiConfirm dialog = new Dialog_UiConfirm(
                titleKey.Translate(),
                text,
                "MLQ.DialogConfirm".Translate(),
                "MLQ.DialogCancel".Translate(),
                () =>
                {
                    bool anyRestart = false;
                    bool anyOk = false;
                    for (int i = 0; i < enabledIds.Count; i++)
                    {
                        if (YaOptBridge.TrySetOptionEnabled(enabledIds[i], false, out bool requiresRestart))
                        {
                            anyOk = true;
                            anyRestart |= requiresRestart;
                        }
                    }
                    if (anyOk)
                    {
                        yaOptDiagCache.Clear();
                        yaOptDiagCacheUntilUnscaledTime = 0f;
                        yaOptStatusMessage = (anyRestart
                            ? "MLQ.YaOptDisableDoneRestart".Translate()
                            : "MLQ.YaOptDisableDoneReload".Translate()).ToString();
                        yaOptStatusMessageUntil = Time.unscaledTime + 8f;
                    }
                    else
                    {
                        yaOptStatusMessage = "MLQ.YaOptDisableFailed".Translate();
                        yaOptStatusMessageUntil = Time.unscaledTime + 8f;
                    }
                });
            Find.WindowStack.Add(dialog);
        }

        private void CopyYaOptDiagnostics()
        {
            try
            {
                StringBuilder sb = new StringBuilder();
                sb.AppendLine("MoonLight QoL " + (typeof(MoonLightQoLMod).Assembly.GetName().Version?.ToString() ?? string.Empty));
                sb.AppendLine("YaOpt available=" + YaOptBridge.IsAvailable + " version=" + YaOptBridge.VersionString
                    + " options=" + YaOptBridge.TotalOptionCount + " enabled=" + YaOptBridge.EnabledOptionCount);
                AppendYaOptOptionLine(sb, "OptConstructDeliverResources");
                AppendYaOptOptionLine(sb, "OptFrameWorkToBuildCache");
                AppendYaOptOptionLine(sb, "OptFastThingPhase");
                AppendYaOptOptionLine(sb, "OptFastTickInterval");
                AppendYaOptOptionLine(sb, "OptLocalDateCache");
                AppendYaOptOptionLine(sb, "OptMinifiedTickRate");
                AppendYaOptOptionLine(sb, "OptFoodNeedLocalHoist");
                sb.AppendLine("ProjectE=" + yaOptProjectEPresent
                    + " ReplaceStuff=" + yaOptReplaceStuffPresent
                    + " AccelerationTorch=" + yaOptAccelerationTorchPresent
                    + " NeedBarOverflow=" + yaOptNeedBarOverflowPresent);
                sb.AppendLine("ProjectEConstructionGuard=" + ProjectEConstructionGuard.State + " (" + ProjectEConstructionGuard.StatusDetail + ")");
                sb.AppendLine("ReplaceStuffFrameCacheGuard=" + ReplaceStuffFrameCacheGuard.State + " (" + ReplaceStuffFrameCacheGuard.StatusDetail + ")");
                GUIUtility.systemCopyBuffer = sb.ToString();
                yaOptStatusMessage = "MLQ.YaOptDiagCopied".Translate();
                yaOptStatusMessageUntil = Time.unscaledTime + 6f;
            }
            catch (Exception)
            {
                yaOptStatusMessage = "MLQ.YaOptDiagCopyFailed".Translate();
                yaOptStatusMessageUntil = Time.unscaledTime + 6f;
            }
        }

        private static void AppendYaOptOptionLine(StringBuilder sb, string settingId)
        {
            YaOptBridge.OptionState state = YaOptBridge.GetOptionState(settingId);
            sb.Append(settingId).Append(": ");
            if (!state.Found)
            {
                sb.AppendLine("missing");
            }
            else
            {
                sb.Append("enabled=").Append(state.Enabled)
                    .Append(" lockedOff=").Append(state.LockedOff)
                    .Append(" requiresRestart=").Append(state.RequiresRestart)
                    .AppendLine();
            }
        }
    }
}
