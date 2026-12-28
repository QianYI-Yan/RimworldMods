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
        private const float YaOptGuardRowHeight = 76f;

        private static readonly string[] YaOptTimeWatchOptions = { "OptFastThingPhase", "OptFastTickInterval" };
        private static readonly string[] YaOptAccelOptions = { "OptFastThingPhase", "OptMinifiedTickRate" };
        private static readonly string[] YaOptNboOptions = { "OptFoodNeedLocalHoist" };

        private Vector2 yaOptScrollPosition;
        private string yaOptStatusMessage = string.Empty;
        private float yaOptStatusMessageUntil;

        private void DrawYaOptPage(Rect rect)
        {
            if (!YaOptBridge.IsAvailable)
            {
                return;
            }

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

        private float MeasureYaOptContent(float width)
        {
            float guardCardHeight = YaOptCardPadding * 2f + 28f + UiText.CalcCaptionHeight("MLQ.YaOptGuardsDesc".Translate(), width - YaOptCardPadding * 2f) + 10f
                + YaOptGuardRowHeight * 2f + 8f;
            return guardCardHeight + YaOptCardGap + MeasureYaOptDiagnosticsCardHeight(width);
        }

        private float MeasureYaOptDiagnosticsCardHeight(float width)
        {
            float innerWidth = Mathf.Max(60f, width - YaOptCardPadding * 2f);
            float descHeight = UiText.CalcCaptionHeight("MLQ.YaOptDiagDesc".Translate(), innerWidth);
            float rowsHeight = 0f;
            rowsHeight += MeasureYaOptDiagRowHeight(innerWidth, "MLQ.YaOptDiagTimeWatchTitle", "MLQ.YaOptDiagTimeWatchDesc", "MLQ.YaOptDiagTimeWatchHint", YaOptTimeWatchOptions, YaOptBridge.IsProjectEPresent) + 8f;
            rowsHeight += MeasureYaOptDiagRowHeight(innerWidth, "MLQ.YaOptDiagAccelTitle", "MLQ.YaOptDiagAccelDesc", "MLQ.YaOptDiagAccelHint", YaOptAccelOptions, YaOptBridge.IsAccelerationTorchPresent) + 8f;
            rowsHeight += MeasureYaOptDiagRowHeight(innerWidth, "MLQ.YaOptDiagNboTitle", "MLQ.YaOptDiagNboDesc", "MLQ.YaOptDiagNboHint", YaOptNboOptions, YaOptBridge.IsNeedBarOverflowPresent) + 8f;
            return YaOptCardPadding * 2f + 28f + descHeight + 10f + rowsHeight + 32f;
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

        private static string BuildYaOptDiagStateText(string[] optionIds, bool modDetected, out bool anyEnabled, out Color stateColor)
        {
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
            return stateText;
        }

        private void DrawYaOptContent(Rect content)
        {
            float width = content.width;
            float y = content.y;

            float guardDescHeight = UiText.CalcCaptionHeight("MLQ.YaOptGuardsDesc".Translate(), width - YaOptCardPadding * 2f);
            float guardCardHeight = YaOptCardPadding * 2f + 28f + guardDescHeight + 10f + YaOptGuardRowHeight * 2f + 8f;
            Rect guardCard = new Rect(content.x, y, width, guardCardHeight);
            UiWidgets.DrawCard(guardCard, UiTheme.SurfaceContainer, 12f);
            DrawYaOptGuardsCard(guardCard);
            y += guardCardHeight + YaOptCardGap;

            float diagCardHeight = MeasureYaOptDiagnosticsCardHeight(width);
            Rect diagCard = new Rect(content.x, y, width, diagCardHeight);
            UiWidgets.DrawCard(diagCard, UiTheme.SurfaceContainer, 12f);
            DrawYaOptDiagnosticsCard(diagCard);
        }

        private void DrawYaOptGuardsCard(Rect card)
        {
            float innerX = card.x + YaOptCardPadding;
            float innerWidth = Mathf.Max(60f, card.width - YaOptCardPadding * 2f);
            float y = card.y + YaOptCardPadding;
            UiText.DrawSectionTitle(new Rect(innerX, y, innerWidth, 26f), "MLQ.YaOptGuardsTitle".Translate());
            y += 28f;
            float descHeight = UiText.CalcCaptionHeight("MLQ.YaOptGuardsDesc".Translate(), innerWidth);
            UiText.DrawWrappedCaption(new Rect(innerX, y, innerWidth, descHeight), "MLQ.YaOptGuardsDesc".Translate());
            y += descHeight + 10f;

            MoonLightQoLSettings settings = MoonLightQoLMod.Settings;
            bool projSetting = settings == null || settings.yaoptCompatProjectEConstructionGuard;
            DrawYaOptGuardRow(
                new Rect(innerX, y, innerWidth, YaOptGuardRowHeight),
                "MLQ.YaOptGuardProjectE",
                "MLQ.YaOptGuardProjectEDesc",
                projSetting,
                ProjectEConstructionGuard.ModDetected,
                ProjectEConstructionGuard.State,
                ProjectEConstructionGuard.StatusDetail,
                78310,
                "MLQ.YaOptGuardProjectEManualDisable");
            y += YaOptGuardRowHeight + 8f;

            bool replaceSetting = settings == null || settings.yaoptCompatReplaceStuffFrameCacheGuard;
            DrawYaOptGuardRow(
                new Rect(innerX, y, innerWidth, YaOptGuardRowHeight),
                "MLQ.YaOptGuardReplaceStuff",
                "MLQ.YaOptGuardReplaceStuffDesc",
                replaceSetting,
                ReplaceStuffFrameCacheGuard.ModDetected,
                ReplaceStuffFrameCacheGuard.State,
                ReplaceStuffFrameCacheGuard.StatusDetail,
                78320,
                "MLQ.YaOptGuardReplaceStuffManualDisable");
        }

        private void DrawYaOptGuardRow(
            Rect row,
            string labelKey,
            string descKey,
            bool settingEnabled,
            bool modDetected,
            CompatGuardState state,
            string detail,
            int animId,
            string manualDisableKey)
        {
            UiWidgets.DrawSurfaceTile(row, UiTheme.SurfaceContainerHigh, 10f);
            float innerX = row.x + 12f;
            float innerWidth = Mathf.Max(40f, row.width - 24f);
            float toggleWidth = Mathf.Min(UiTheme.ToggleReserveWidth, Mathf.Max(52f, innerWidth * 0.22f));
            float labelWidth = Mathf.Max(40f, innerWidth - toggleWidth - 12f);
            string label = labelKey.Translate();
            float labelHeight = CalcWrappedHeight(label, labelWidth);
            DrawWrappedText(new Rect(innerX, row.y + 9f, labelWidth, labelHeight), label, UiTheme.OnSurface, GameFont.Small);

            bool newValue = UiWidgets.ToggleSwitch(
                new Rect(row.xMax - 12f - toggleWidth, row.y + 9f, toggleWidth, 30f),
                settingEnabled,
                animId,
                UiTheme.SurfaceContainerHigh,
                "MLQ.ToggleOn".Translate(),
                "MLQ.ToggleOff".Translate());
            if (newValue != settingEnabled)
            {
                MoonLightQoLSettings settings = MoonLightQoLMod.Settings;
                if (settings != null)
                {
                    if (labelKey == "MLQ.YaOptGuardProjectE")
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
                }
            }

            string statusText;
            Color statusColor = UiTheme.OnSurfaceVariant;
            if (!modDetected)
            {
                statusText = "MLQ.YaOptGuardNotDetected".Translate();
            }
            else if (!YaOptBridge.IsAvailable)
            {
                statusText = "MLQ.YaOptGuardYaOptInactive".Translate();
            }
            else
            {
                switch (state)
                {
                    case CompatGuardState.Active:
                        statusText = settingEnabled
                            ? "MLQ.YaOptGuardActive".Translate()
                            : "MLQ.YaOptGuardSwitchedOff".Translate();
                        statusColor = settingEnabled ? UiTheme.Primary : UiTheme.OnSurfaceVariant;
                        break;
                    case CompatGuardState.Degraded:
                        statusText = "MLQ.YaOptGuardDegraded".Translate(detail ?? string.Empty);
                        statusColor = UiTheme.Error;
                        break;
                    default:
                        statusText = "MLQ.YaOptGuardInactive".Translate();
                        break;
                }
            }
            float descY = row.y + 42f;
            float captionWidth = row.width - 24f;
            UiText.DrawLabel(
                new Rect(innerX, descY, captionWidth, Mathf.Max(1f, row.yMax - descY - 6f)),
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
            float descHeight = UiText.CalcCaptionHeight("MLQ.YaOptDiagDesc".Translate(), innerWidth);
            UiText.DrawWrappedCaption(new Rect(innerX, y, innerWidth, descHeight), "MLQ.YaOptDiagDesc".Translate());
            y += descHeight + 10f;

            string[] timeWatchOptions = YaOptTimeWatchOptions;
            string[] accelOptions = YaOptAccelOptions;
            string[] nboOptions = YaOptNboOptions;

            float timeWatchHeight = MeasureYaOptDiagRowHeight(innerWidth, "MLQ.YaOptDiagTimeWatchTitle", "MLQ.YaOptDiagTimeWatchDesc", "MLQ.YaOptDiagTimeWatchHint", timeWatchOptions, YaOptBridge.IsProjectEPresent);
            DrawYaOptDiagRow(
                new Rect(innerX, y, innerWidth, timeWatchHeight),
                "MLQ.YaOptDiagTimeWatchTitle",
                "MLQ.YaOptDiagTimeWatchDesc",
                YaOptBridge.IsProjectEPresent,
                timeWatchOptions,
                "MLQ.YaOptDiagTimeWatchHint",
                78340,
                "MLQ.YaOptDiagDisableButton",
                "MLQ.YaOptDiagTimeWatchConfirmTitle",
                "MLQ.YaOptDiagTimeWatchConfirmText");
            y += timeWatchHeight + 8f;

            float accelHeight = MeasureYaOptDiagRowHeight(innerWidth, "MLQ.YaOptDiagAccelTitle", "MLQ.YaOptDiagAccelDesc", "MLQ.YaOptDiagAccelHint", accelOptions, YaOptBridge.IsAccelerationTorchPresent);
            DrawYaOptDiagRow(
                new Rect(innerX, y, innerWidth, accelHeight),
                "MLQ.YaOptDiagAccelTitle",
                "MLQ.YaOptDiagAccelDesc",
                YaOptBridge.IsAccelerationTorchPresent,
                accelOptions,
                "MLQ.YaOptDiagAccelHint",
                78350,
                "MLQ.YaOptDiagDisableButton",
                "MLQ.YaOptDiagAccelConfirmTitle",
                "MLQ.YaOptDiagAccelConfirmText");
            y += accelHeight + 8f;

            float nboHeight = MeasureYaOptDiagRowHeight(innerWidth, "MLQ.YaOptDiagNboTitle", "MLQ.YaOptDiagNboDesc", "MLQ.YaOptDiagNboHint", nboOptions, YaOptBridge.IsNeedBarOverflowPresent);
            DrawYaOptDiagRow(
                new Rect(innerX, y, innerWidth, nboHeight),
                "MLQ.YaOptDiagNboTitle",
                "MLQ.YaOptDiagNboDesc",
                YaOptBridge.IsNeedBarOverflowPresent,
                nboOptions,
                "MLQ.YaOptDiagNboHint",
                78360,
                "MLQ.YaOptDiagDisableButton",
                "MLQ.YaOptDiagNboConfirmTitle",
                "MLQ.YaOptDiagNboConfirmText");
            y += nboHeight + 8f;

            Rect copyRect = new Rect(innerX, y, Mathf.Min(240f, innerWidth), 32f);
            if (UiWidgets.Button(copyRect, "MLQ.YaOptDiagCopyButton".Translate(), false, 78370))
            {
                CopyYaOptDiagnostics();
            }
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
            UiWidgets.DrawSurfaceTile(row, UiTheme.SurfaceContainerHigh, 10f);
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
            }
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
                sb.AppendLine("ProjectE=" + YaOptBridge.IsProjectEPresent
                    + " ReplaceStuff=" + YaOptBridge.IsReplaceStuffPresent
                    + " AccelerationTorch=" + YaOptBridge.IsAccelerationTorchPresent
                    + " NeedBarOverflow=" + YaOptBridge.IsNeedBarOverflowPresent);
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
