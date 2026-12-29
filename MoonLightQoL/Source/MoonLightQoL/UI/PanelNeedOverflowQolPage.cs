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

        private Vector2 nboQolScrollPosition;

        private void DrawNboQolPage(Rect body)
        {
            UiWidgets.DrawCard(body, UiTheme.SurfaceContainer, 12f);
            Rect viewRect = body.ContractedBy(14f);
            if (viewRect.width <= 40f || viewRect.height <= 20f)
            {
                return;
            }
            float contentWidth = Mathf.Max(100f, viewRect.width - ScrollbarReserve);
            float contentHeight = MeasureNboQolContent(contentWidth);
            nboQolScrollPosition.x = 0f;
            nboQolScrollPosition.y = Mathf.Clamp(nboQolScrollPosition.y, 0f, Mathf.Max(0f, contentHeight - viewRect.height));
            Rect contentRect = new Rect(0f, 0f, contentWidth, Mathf.Max(contentHeight, viewRect.height));
            UiWidgets.BeginScrollView(viewRect, ref nboQolScrollPosition, contentRect, 78400);
            try
            {
                DrawNboQolContent(new Rect(0f, 0f, contentWidth, contentHeight));
            }
            finally
            {
                UiWidgets.EndScrollView(viewRect, ref nboQolScrollPosition, contentHeight, 78400, 8f);
            }
        }

        private float MeasureNboQolContent(float width)
        {
            float y = 0f;
            y += 28f + UiText.CalcCaptionHeight("MLQ.NboQolDesc".Translate(), width) + QolSectionGap;
            y += MeasureQolToggleRow("MLQ.NboQolSmartSchedule", "MLQ.NboQolSmartScheduleDesc", width) + QolRowGap;
            y += MeasureQolSliderRow("MLQ.NboQolDefaultSleepTarget", "MLQ.NboQolDefaultSleepTargetDesc", width) + QolRowGap;
            y += MeasureQolSliderRow("MLQ.NboQolHysteresis", "MLQ.NboQolHysteresisDesc", width) + QolRowGap;
            y += MeasureQolToggleRow("MLQ.NboQolShowGizmo", "MLQ.NboQolShowGizmoDesc", width) + QolRowGap;
            y += MeasureQolToggleRow("MLQ.NboQolAntiProcrastination", "MLQ.NboQolAntiProcrastinationDesc", width) + QolRowGap;
            MoonLightQoLSettings settings = MoonLightQoLMod.Settings;
            if (settings != null && settings.sleepQolAntiProcrastination)
            {
                y += MeasureQolSliderRow("MLQ.NboQolMaxOvertime", "MLQ.NboQolMaxOvertimeDesc", width) + QolRowGap;
            }
            y += MeasureQolNoteRow("MLQ.NboQolGizmoNote", width);
            return y + 4f;
        }

        private void DrawNboQolContent(Rect content)
        {
            MoonLightQoLSettings settings = MoonLightQoLMod.Settings;
            if (settings == null)
            {
                return;
            }
            float x = content.x;
            float y = content.y;
            float width = content.width;

            UiText.DrawSectionTitle(new Rect(x, y, width, 26f), "MLQ.NboQolTitle".Translate());
            y += 28f;
            string desc = "MLQ.NboQolDesc".Translate();
            float descHeight = UiText.CalcCaptionHeight(desc, width);
            UiText.DrawWrappedCaption(new Rect(x, y, width, descHeight), desc);
            y += descHeight + QolSectionGap;

            bool smart = settings.sleepQolSmartSchedule;
            bool smartNew;
            DrawQolToggleRow(x, y, width, "MLQ.NboQolSmartSchedule", "MLQ.NboQolSmartScheduleDesc", smart, 78410, out smartNew);
            if (smartNew != smart)
            {
                settings.sleepQolSmartSchedule = smartNew;
                SaveQolSettings();
            }
            y += MeasureQolToggleRow("MLQ.NboQolSmartSchedule", "MLQ.NboQolSmartScheduleDesc", width) + QolRowGap;

            float target = Mathf.Clamp(settings.sleepQolDefaultSleepTarget, 0f, 2f);
            float newTarget = DrawQolSliderRow(
                x,
                y,
                width,
                "MLQ.NboQolDefaultSleepTarget",
                "MLQ.NboQolDefaultSleepTargetDesc",
                target,
                0f,
                2f,
                0.05f,
                true,
                78420);
            if (Mathf.Abs(newTarget - target) > 0.0001f)
            {
                settings.sleepQolDefaultSleepTarget = Mathf.Round(newTarget * 20f) / 20f;
                SaveQolSettings();
            }
            y += MeasureQolSliderRow("MLQ.NboQolDefaultSleepTarget", "MLQ.NboQolDefaultSleepTargetDesc", width) + QolRowGap;

            float hysteresis = Mathf.Clamp(settings.sleepQolHysteresis, 0.05f, 0.35f);
            float newHysteresis = DrawQolSliderRow(
                x,
                y,
                width,
                "MLQ.NboQolHysteresis",
                "MLQ.NboQolHysteresisDesc",
                hysteresis,
                0.05f,
                0.35f,
                0.01f,
                true,
                78430);
            if (Mathf.Abs(newHysteresis - hysteresis) > 0.0001f)
            {
                settings.sleepQolHysteresis = Mathf.Round(newHysteresis * 100f) / 100f;
                SaveQolSettings();
            }
            y += MeasureQolSliderRow("MLQ.NboQolHysteresis", "MLQ.NboQolHysteresisDesc", width) + QolRowGap;

            bool showGizmo = settings.sleepQolShowCompactGizmo;
            bool showNew;
            DrawQolToggleRow(x, y, width, "MLQ.NboQolShowGizmo", "MLQ.NboQolShowGizmoDesc", showGizmo, 78440, out showNew);
            if (showNew != showGizmo)
            {
                settings.sleepQolShowCompactGizmo = showNew;
                SaveQolSettings();
            }
            y += MeasureQolToggleRow("MLQ.NboQolShowGizmo", "MLQ.NboQolShowGizmoDesc", width) + QolRowGap;

            bool anti = settings.sleepQolAntiProcrastination;
            bool antiNew;
            DrawQolToggleRow(x, y, width, "MLQ.NboQolAntiProcrastination", "MLQ.NboQolAntiProcrastinationDesc", anti, 78450, out antiNew);
            if (antiNew != anti)
            {
                settings.sleepQolAntiProcrastination = antiNew;
                SaveQolSettings();
            }
            y += MeasureQolToggleRow("MLQ.NboQolAntiProcrastination", "MLQ.NboQolAntiProcrastinationDesc", width) + QolRowGap;

            if (settings.sleepQolAntiProcrastination)
            {
                float overtime = Mathf.Clamp(settings.sleepQolMaxOvertimeHours, 0f, 8f);
                float newOvertime = DrawQolSliderRow(
                    x,
                    y,
                    width,
                    "MLQ.NboQolMaxOvertime",
                    "MLQ.NboQolMaxOvertimeDesc",
                    overtime,
                    0f,
                    8f,
                    0.5f,
                    false,
                    78460);
                if (Mathf.Abs(newOvertime - overtime) > 0.0001f)
                {
                    settings.sleepQolMaxOvertimeHours = Mathf.Round(newOvertime * 2f) / 2f;
                    SaveQolSettings();
                }
                y += MeasureQolSliderRow("MLQ.NboQolMaxOvertime", "MLQ.NboQolMaxOvertimeDesc", width) + QolRowGap;
            }

            float noteHeight = MeasureQolNoteRow("MLQ.NboQolGizmoNote", width);
            Rect note = new Rect(x, y, width, noteHeight);
            UiWidgets.DrawSurfaceTile(note, UiTheme.SurfaceContainerHigh, 10f);
            string noteText = "MLQ.NboQolGizmoNote".Translate();
            UiText.DrawWrappedCaption(
                new Rect(note.x + QolRowPadX, note.y + QolRowPadY, Mathf.Max(20f, note.width - QolRowPadX * 2f), Mathf.Max(1f, note.height - QolRowPadY * 2f)),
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

        private void DrawQolToggleRow(float x, float y, float width, string labelKey, string descKey, bool value, int controlId, out bool newValueOut)
        {
            float height = MeasureQolToggleRow(labelKey, descKey, width);
            Rect row = new Rect(x, y, width, height);
            UiWidgets.DrawSurfaceTile(row, UiTheme.SurfaceContainerHigh, 10f);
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
            return QolRowPadY * 2f + 18f + 4f + 24f + 6f + descHeight;
        }

        private float DrawQolSliderRow(float x, float y, float width, string labelKey, string descKey, float value, float min, float max, float step, bool percentDisplay, int controlId)
        {
            float height = MeasureQolSliderRow(labelKey, descKey, width);
            Rect row = new Rect(x, y, width, height);
            UiWidgets.DrawSurfaceTile(row, UiTheme.SurfaceContainerHigh, 10f);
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
                new Rect(innerX, sliderY, innerWidth, 24f),
                Mathf.Clamp(value, min, max),
                min,
                max,
                controlId,
                785000 + controlId,
                percentDisplay ? FormatQolPercentInput : FormatQolHoursInput,
                percentDisplay ? ParseQolPercentInput : ParseQolHoursInput,
                step);
            string desc = descKey.Translate();
            float descHeight = UiText.CalcCaptionHeight(desc, innerWidth);
            UiText.DrawWrappedCaption(new Rect(innerX, sliderY + 24f + 6f, innerWidth, descHeight), desc);
            return newValue;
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
            if (text.IndexOf('%') >= 0 || parsed > 2.002f)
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
