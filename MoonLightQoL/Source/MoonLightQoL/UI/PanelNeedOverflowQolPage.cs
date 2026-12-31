using System;
using System.Collections.Generic;
using System.Globalization;
using MoonLightQoL.UiKit.Core;
using UnityEngine;
using Verse;

namespace MoonLightQoL.UI
{
    public partial class MoonLightQoLPanel
    {
        private const float QolRowPadX = 12f;
        private const float QolRowPadY = 11f;
        private const float QolRowGap = 8f;
        private const float QolSectionGap = 12f;

        private const int QolRowHeader = 0;
        private const int QolRowSmart = 1;
        private const int QolRowDefaultTarget = 2;
        private const int QolRowHysteresis = 3;
        private const int QolRowShowGizmo = 4;
        private const int QolRowAntiProcrastination = 5;
        private const int QolRowMaxOvertime = 6;
        private const int QolRowNote = 7;

        private Vector2 nboQolScrollPosition;
        private bool nboQolSettingsDirty;
        private float nboQolQuietUntilUnscaledTime;
        private readonly UiFlowLayout nboQolFlow = new UiFlowLayout(78470, 15f);
        private readonly List<UiFlowItem> nboQolFlowItems = new List<UiFlowItem>();
        private readonly List<int> nboQolRowIds = new List<int>();
        private readonly float[] nboQolSlotWidths = new float[2];

        private void DrawNboQolPage(Rect body)
        {
            UiWidgets.DrawCard(body, UiTheme.SurfaceContainer);
            Rect viewRect = body.ContractedBy(14f);
            if (viewRect.width <= 40f || viewRect.height <= 20f)
            {
                return;
            }
            MoonLightQoLSettings settings = MoonLightQoLMod.Settings;
            bool antiProcrastination = settings != null && settings.sleepQolAntiProcrastination;
            float overtimeReveal = UiAnim.Reveal(78465, antiProcrastination, 18f, 22f);
            float overtimeEased = UiAnim.EaseOutCubic(overtimeReveal);

            float contentWidth = Mathf.Max(100f, viewRect.width - ScrollbarReserve);
            int columns = contentWidth >= 860f ? 2 : 1;
            UiFlowLayout.ComputeColumns(contentWidth, columns, QolRowGap, null, null, nboQolSlotWidths);
            float cardWidth = nboQolSlotWidths[0];

            string headerDesc = "MLQ.NboQolDesc".Translate();
            float headerHeight = 28f + UiText.CalcCaptionHeight(headerDesc, contentWidth) + QolSectionGap;
            float overtimeFullHeight = MeasureQolSliderRow("MLQ.NboQolMaxOvertime", "MLQ.NboQolMaxOvertimeDesc", cardWidth);
            float noteHeight = MeasureQolNoteRow("MLQ.NboQolGizmoNote", contentWidth);

            nboQolFlowItems.Clear();
            nboQolRowIds.Clear();
            AddQolFlowItem(QolRowHeader, headerHeight, fullWidth: true);
            AddQolFlowItem(QolRowSmart, MeasureQolToggleRow("MLQ.NboQolSmartSchedule", "MLQ.NboQolSmartScheduleDesc", cardWidth));
            AddQolFlowItem(QolRowDefaultTarget, MeasureQolSliderRow("MLQ.NboQolDefaultSleepTarget", "MLQ.NboQolDefaultSleepTargetDesc", cardWidth));
            AddQolFlowItem(QolRowHysteresis, MeasureQolSliderRow("MLQ.NboQolHysteresis", "MLQ.NboQolHysteresisDesc", cardWidth));
            AddQolFlowItem(QolRowShowGizmo, MeasureQolToggleRow("MLQ.NboQolShowGizmo", "MLQ.NboQolShowGizmoDesc", cardWidth));
            AddQolFlowItem(QolRowAntiProcrastination, MeasureQolToggleRow("MLQ.NboQolAntiProcrastination", "MLQ.NboQolAntiProcrastinationDesc", cardWidth));
            if (overtimeReveal > 0.002f)
            {
                AddQolFlowItem(QolRowMaxOvertime, Mathf.Max(0f, overtimeFullHeight * overtimeEased));
            }
            AddQolFlowItem(QolRowNote, noteHeight, fullWidth: true);

            nboQolFlow.Update(contentWidth, columns, nboQolFlowItems, QolRowGap);
            float contentHeight = Mathf.Max(1f, nboQolFlow.EffectiveHeight) + 4f;
            float maxScroll = Mathf.Max(0f, contentHeight - viewRect.height);
            nboQolScrollPosition.x = 0f;
            nboQolScrollPosition.y = Mathf.Clamp(nboQolScrollPosition.y, 0f, maxScroll);

            Rect contentRect = new Rect(0f, 0f, contentWidth, contentHeight);
            UiWidgets.BeginScrollView(viewRect, ref nboQolScrollPosition, contentRect, 78400);
            try
            {
                for (int i = 0; i < nboQolRowIds.Count; i++)
                {
                    int rowId = nboQolRowIds[i];
                    Rect drawRect = nboQolFlow.DrawRect(i);
                    Rect targetRect = nboQolFlow.TargetRect(i);
                    Rect local = UiFlowLayout.LocalContentRect(targetRect);
                    bool newToggle = false;
                    float newSlider = 0f;
                    bool changedToggle = false;
                    bool changedSlider = false;
                    GUI.BeginGroup(drawRect);
                    try
                    {
                        switch (rowId)
                        {
                            case QolRowHeader:
                                DrawQolHeaderContent(local, headerDesc);
                                break;
                            case QolRowSmart:
                                changedToggle = true;
                                DrawQolToggleRowContent(
                                    local,
                                    "MLQ.NboQolSmartSchedule",
                                    "MLQ.NboQolSmartScheduleDesc",
                                    settings == null || settings.sleepQolSmartSchedule,
                                    78410,
                                    out newToggle);
                                break;
                            case QolRowDefaultTarget:
                                {
                                    changedSlider = true;
                                    float nboRestRaw = NeedOverflow.NeedOverflowBridge.GetOverflowRaw(typeof(RimWorld.Need_Rest));
                                    float defaultTargetMax = 2f;
                                    if (nboRestRaw > 0f)
                                    {
                                        defaultTargetMax = float.IsPositiveInfinity(nboRestRaw) ? 10f : Mathf.Clamp(nboRestRaw, 2f, 10f);
                                    }
                                    DrawQolSliderRowContent(
                                        local,
                                        "MLQ.NboQolDefaultSleepTarget",
                                        "MLQ.NboQolDefaultSleepTargetDesc",
                                        Mathf.Clamp(settings != null ? settings.sleepQolDefaultSleepTarget : 1f, 0f, defaultTargetMax),
                                        0f,
                                        defaultTargetMax,
                                        0.05f,
                                        true,
                                        78420,
                                        out newSlider,
                                        1f);
                                    break;
                                }
                            case QolRowHysteresis:
                                changedSlider = true;
                                DrawQolSliderRowContent(
                                    local,
                                    "MLQ.NboQolHysteresis",
                                    "MLQ.NboQolHysteresisDesc",
                                    Mathf.Clamp(settings != null ? settings.sleepQolHysteresis : 0.15f, 0.05f, 0.35f),
                                    0.05f,
                                    0.35f,
                                    0.01f,
                                    true,
                                    78430,
                                    out newSlider,
                                    0.15f);
                                break;
                            case QolRowShowGizmo:
                                changedToggle = true;
                                DrawQolToggleRowContent(
                                    local,
                                    "MLQ.NboQolShowGizmo",
                                    "MLQ.NboQolShowGizmoDesc",
                                    settings == null || settings.sleepQolShowCompactGizmo,
                                    78440,
                                    out newToggle);
                                break;
                            case QolRowAntiProcrastination:
                                changedToggle = true;
                                DrawQolToggleRowContent(
                                    local,
                                    "MLQ.NboQolAntiProcrastination",
                                    "MLQ.NboQolAntiProcrastinationDesc",
                                    settings != null && settings.sleepQolAntiProcrastination,
                                    78450,
                                    out newToggle);
                                break;
                            case QolRowMaxOvertime:
                                changedSlider = true;
                                DrawQolSliderRowContent(
                                    new Rect(0f, 0f, targetRect.width, overtimeFullHeight),
                                    "MLQ.NboQolMaxOvertime",
                                    "MLQ.NboQolMaxOvertimeDesc",
                                    Mathf.Clamp(settings != null ? settings.sleepQolMaxOvertimeHours : 0f, 0f, 8f),
                                    0f,
                                    8f,
                                    0.5f,
                                    false,
                                    78460,
                                    out newSlider,
                                    0f);
                                break;
                            case QolRowNote:
                                DrawQolNoteContent(local, "MLQ.NboQolGizmoNote");
                                break;
                        }
                    }
                    finally
                    {
                        GUI.EndGroup();
                    }

                    if (rowId == QolRowHeader)
                    {
                        UiTooltip.Register(drawRect, headerDesc);
                    }
                    else if (rowId == QolRowNote)
                    {
                        UiTooltip.Register(drawRect, "MLQ.NboQolGizmoNote".Translate());
                    }
                    else
                    {
                        string tip = rowId == QolRowMaxOvertime
                            ? "MLQ.NboQolMaxOvertimeDesc".Translate()
                            : rowId == QolRowAntiProcrastination
                                ? "MLQ.NboQolAntiProcrastinationDesc".Translate()
                                : rowId == QolRowShowGizmo
                                    ? "MLQ.NboQolShowGizmoDesc".Translate()
                                    : rowId == QolRowHysteresis
                                        ? "MLQ.NboQolHysteresisDesc".Translate()
                                        : rowId == QolRowDefaultTarget
                                            ? "MLQ.NboQolDefaultSleepTargetDesc".Translate()
                                            : "MLQ.NboQolSmartScheduleDesc".Translate();
                        UiTooltip.Register(drawRect, tip);
                    }

                    if (settings == null)
                    {
                        continue;
                    }
                    if (changedToggle)
                    {
                        if (rowId == QolRowSmart && newToggle != settings.sleepQolSmartSchedule)
                        {
                            settings.sleepQolSmartSchedule = newToggle;
                            SaveQolSettings();
                        }
                        else if (rowId == QolRowShowGizmo && newToggle != settings.sleepQolShowCompactGizmo)
                        {
                            settings.sleepQolShowCompactGizmo = newToggle;
                            SaveQolSettings();
                        }
                        else if (rowId == QolRowAntiProcrastination && newToggle != settings.sleepQolAntiProcrastination)
                        {
                            settings.sleepQolAntiProcrastination = newToggle;
                            SaveQolSettings();
                        }
                    }
                    else if (changedSlider)
                    {
                        if (rowId == QolRowDefaultTarget && Mathf.Abs(newSlider - settings.sleepQolDefaultSleepTarget) > 0.0001f)
                        {
                            settings.sleepQolDefaultSleepTarget = Mathf.Round(newSlider * 20f) / 20f;
                            MarkNboQolSettingsDirty();
                        }
                        else if (rowId == QolRowHysteresis && Mathf.Abs(newSlider - settings.sleepQolHysteresis) > 0.0001f)
                        {
                            settings.sleepQolHysteresis = Mathf.Round(newSlider * 100f) / 100f;
                            MarkNboQolSettingsDirty();
                        }
                        else if (rowId == QolRowMaxOvertime && Mathf.Abs(newSlider - settings.sleepQolMaxOvertimeHours) > 0.0001f)
                        {
                            settings.sleepQolMaxOvertimeHours = Mathf.Round(newSlider * 2f) / 2f;
                            MarkNboQolSettingsDirty();
                        }
                    }
                }
            }
            finally
            {
                UiWidgets.EndScrollView(viewRect, ref nboQolScrollPosition, contentHeight, 78400, 8f);
            }
            if (nboQolSettingsDirty
                && Event.current != null
                && Event.current.type == EventType.Repaint
                && !Input.GetMouseButton(0)
                && Time.unscaledTime >= nboQolQuietUntilUnscaledTime)
            {
                FlushNboQolSettings();
            }
        }

        private void MarkNboQolSettingsDirty()
        {
            nboQolSettingsDirty = true;
            nboQolQuietUntilUnscaledTime = Time.unscaledTime + 0.4f;
            MoonLightQoLMod.Instance?.MarkSettingsDirtyDelayed(0.4f);
        }

        private void FlushNboQolSettings()
        {
            if (!nboQolSettingsDirty)
            {
                return;
            }
            nboQolSettingsDirty = false;
            nboQolQuietUntilUnscaledTime = 0f;
            MoonLightQoLMod.Instance?.SaveSettingsIfDirty();
        }

        private void AddQolFlowItem(int rowId, float height, bool fullWidth = false)
        {
            nboQolRowIds.Add(rowId);
            nboQolFlowItems.Add(new UiFlowItem(Mathf.Max(0f, height), fullWidth));
        }

        private void DrawQolHeaderContent(Rect local, string desc)
        {
            UiText.DrawSectionTitle(new Rect(local.x, local.y, local.width, 26f), "MLQ.NboQolTitle".Translate());
            float descHeight = UiText.CalcCaptionHeight(desc, local.width);
            UiText.DrawWrappedCaption(new Rect(local.x, local.y + 28f, local.width, descHeight), desc);
        }

        private void DrawQolNoteContent(Rect row, string key)
        {
            UiWidgets.DrawSurfaceTile(row, UiTheme.SurfaceContainerHigh);
            string noteText = key.Translate();
            UiText.DrawWrappedCaption(
                new Rect(
                    row.x + QolRowPadX,
                    row.y + QolRowPadY,
                    Mathf.Max(20f, row.width - QolRowPadX * 2f),
                    Mathf.Max(1f, row.height - QolRowPadY * 2f)),
                noteText);
        }

        private static void SaveQolSettings()
        {
            MoonLightQoLMod.Instance?.MarkSettingsDirty();
            MoonLightQoLMod.Instance?.SaveSettings();
        }

        private float MeasureQolToggleRow(string labelKey, string descKey, float width)
        {
            float innerWidth = Mathf.Max(60f, width - QolRowPadX * 2f);
            float toggleWidth = UiWidgets.ToggleWidth(innerWidth);
            float labelWidth = Mathf.Max(40f, innerWidth - toggleWidth - 12f);
            float labelHeight = CalcWrappedHeight(labelKey.Translate(), labelWidth);
            float descHeight = UiText.CalcCaptionHeight(descKey.Translate(), innerWidth);
            return QolRowPadY * 2f + Mathf.Max(30f, labelHeight) + 4f + descHeight;
        }

        private void DrawQolToggleRowContent(Rect row, string labelKey, string descKey, bool value, int controlId, out bool newValueOut)
        {
            UiWidgets.DrawSurfaceTile(row, UiTheme.SurfaceContainerHigh);
            float innerX = row.x + QolRowPadX;
            float innerWidth = Mathf.Max(60f, row.width - QolRowPadX * 2f);
            float toggleWidth = UiWidgets.ToggleWidth(innerWidth);
            float labelWidth = Mathf.Max(40f, innerWidth - toggleWidth - 12f);
            string label = labelKey.Translate();
            float labelHeight = CalcWrappedHeight(label, labelWidth);
            DrawWrappedText(new Rect(innerX, row.y + QolRowPadY, labelWidth, labelHeight), label, UiTheme.OnSurface, GameFont.Small);
            bool newValue = UiWidgets.ToggleSwitch(
                new Rect(row.xMax - QolRowPadX - toggleWidth, row.y + QolRowPadY, toggleWidth, 30f),
                value,
                controlId,
                UiTheme.SurfaceContainerHigh,
                "MLQ.ToggleOn".Translate(),
                "MLQ.ToggleOff".Translate());
            string desc = descKey.Translate();
            float descHeight = UiText.CalcCaptionHeight(desc, innerWidth);
            UiText.DrawWrappedCaption(
                new Rect(innerX, row.y + QolRowPadY + Mathf.Max(30f, labelHeight) + 4f, innerWidth, descHeight),
                desc);
            newValueOut = newValue;
        }

        private float MeasureQolSliderRow(string labelKey, string descKey, float width)
        {
            float innerWidth = Mathf.Max(60f, width - QolRowPadX * 2f);
            float descHeight = UiText.CalcCaptionHeight(descKey.Translate(), innerWidth);
            return QolRowPadY * 2f + 18f + 4f + 28f + 6f + descHeight;
        }

        private void DrawQolSliderRowContent(
            Rect row,
            string labelKey,
            string descKey,
            float value,
            float min,
            float max,
            float step,
            bool percentDisplay,
            int controlId,
            out float newValueOut,
            float? defaultValue = null)
        {
            UiWidgets.DrawSurfaceTile(row, UiTheme.SurfaceContainerHigh);
            float innerX = row.x + QolRowPadX;
            float innerWidth = Mathf.Max(60f, row.width - QolRowPadX * 2f);
            string label = labelKey.Translate();
            DrawLabelVerticallyCentered(
                new Rect(innerX, row.y + QolRowPadY, innerWidth, 18f),
                label,
                UiTheme.OnSurface,
                TextAnchor.MiddleLeft,
                GameFont.Small);
            float sliderY = row.y + QolRowPadY + 18f + 4f;
            float newValue = UiWidgets.SliderWithInput(
                new Rect(innerX, sliderY, innerWidth, 28f),
                Mathf.Clamp(value, min, max),
                min,
                max,
                controlId,
                785000 + controlId,
                percentDisplay ? FormatQolPercentInput : FormatQolHoursInput,
                percentDisplay ? ParseQolPercentInput : ParseQolHoursInput,
                step,
                defaultValue,
                "MLQ.SliderResetDefaultTip".Translate());
            string desc = descKey.Translate();
            float descHeight = UiText.CalcCaptionHeight(desc, innerWidth);
            UiText.DrawWrappedCaption(new Rect(innerX, sliderY + 28f + 6f, innerWidth, descHeight), desc);
            newValueOut = newValue;
        }

        private static string FormatQolPercentInput(float value)
        {
            if (value <= 0.004f)
            {
                return "0%";
            }
            return Mathf.RoundToInt(value * 100f) + "%";
        }

        private static float ParseQolPercentInput(string text, float fallback)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                return fallback;
            }
            string cleaned = text.Trim().TrimEnd('%', ' ');
            if (!float.TryParse(cleaned, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsed)
                && !float.TryParse(cleaned, NumberStyles.Float, CultureInfo.CurrentCulture, out parsed))
            {
                return fallback;
            }
            if (text.IndexOf('%') >= 0 || parsed > 10.002f)
            {
                parsed /= 100f;
            }
            return parsed;
        }

        private static string FormatQolHoursInput(float value)
        {
            if (value <= 0.004f)
            {
                return "0h";
            }
            return value.ToString("0.#", CultureInfo.InvariantCulture) + "h";
        }

        private static float ParseQolHoursInput(string text, float fallback)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                return fallback;
            }
            string cleaned = text.Trim().TrimEnd('h', 'H', ' ');
            if (float.TryParse(cleaned, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsed)
                || float.TryParse(cleaned, NumberStyles.Float, CultureInfo.CurrentCulture, out parsed))
            {
                return parsed;
            }
            return fallback;
        }

        private float MeasureQolNoteRow(string key, float width)
        {
            float innerWidth = Mathf.Max(40f, width - QolRowPadX * 2f);
            return UiText.CalcCaptionHeight(key.Translate(), innerWidth) + QolRowPadY * 2f;
        }
    }
}
