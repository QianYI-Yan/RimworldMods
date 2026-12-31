using UnityEngine;
using Verse;

namespace MoonLightQoL.UiKit.Core
{
    /// <summary>
    /// 标准化设置行组合（零业务依赖）：ToggleRow / SliderRow / ToggleSliderRow / ActionRow。
    /// 内置说明文字自动换行测高与安全间距；ToggleSliderRow 为顶部开关与下方滑条留出固定呼吸间距。
    /// </summary>
    public static class UiSettingsRows
    {
        public const float PadX = 12f;
        public const float PadY = 8f;
        public const float ToggleHeight = 30f;
        public const float SliderHeight = 30f;
        public const float LabelHeight = 18f;
        public const float ToggleSliderGap = 8f;
        public const float DescriptionGap = 6f;
        public const float ActionButtonWidth = 128f;

        private static float InnerWidth(float width)
        {
            return Mathf.Max(40f, width - PadX * 2f);
        }

        private static float ResolveToggleWidth(float innerWidth, float toggleReserve)
        {
            if (toggleReserve > 0f)
            {
                return Mathf.Min(toggleReserve, Mathf.Max(40f, innerWidth * 0.55f));
            }
            return UiWidgets.ToggleWidth(innerWidth);
        }

        private static float MeasureTopHeight(string label, float labelWidth)
        {
            float labelHeight = string.IsNullOrEmpty(label) ? 0f : UiText.CalcWrappedHeight(label, labelWidth, GameFont.Small);
            return Mathf.Max(ToggleHeight, labelHeight);
        }

        private static float MeasureDescription(string description, float innerWidth)
        {
            return string.IsNullOrEmpty(description) ? 0f : UiText.CalcCaptionHeight(description, innerWidth);
        }

        private static void DrawTopLabelAndToggle(
            Rect row,
            string label,
            float labelWidth,
            float innerWidth,
            bool value,
            int switchId,
            string onLabel,
            string offLabel,
            float toggleReserve,
            bool enabled,
            out bool newValue)
        {
            float toggleWidth = ResolveToggleWidth(innerWidth, toggleReserve);
            float topHeight = MeasureTopHeight(label, labelWidth);
            if (!string.IsNullOrEmpty(label))
            {
                UiText.DrawLabel(
                    new Rect(row.x + PadX, row.y + PadY, labelWidth, topHeight),
                    label,
                    enabled ? UiTheme.OnSurface : UiTheme.DisabledText,
                    TextAnchor.MiddleLeft,
                    GameFont.Small,
                    wrap: true);
            }
            Rect toggleRect = new Rect(row.xMax - PadX - toggleWidth, row.y + PadY, toggleWidth, ToggleHeight);
            if (enabled)
            {
                newValue = UiWidgets.ToggleSwitch(
                    toggleRect,
                    value,
                    switchId,
                    UiTheme.SurfaceContainerHigh,
                    onLabel,
                    offLabel);
            }
            else
            {
                UiText.DrawLabel(toggleRect, "—", UiTheme.DisabledText, TextAnchor.MiddleRight, GameFont.Small);
                newValue = value;
            }
        }

        private static void DrawDescription(Rect row, float innerX, float innerWidth, float y, string description, float descHeight)
        {
            if (descHeight <= 0f)
            {
                return;
            }
            UiText.DrawWrappedCaption(new Rect(innerX, y, innerWidth, descHeight), description);
        }

        public static float MeasureToggleRow(float width, string label, string description = null, float toggleReserve = 0f)
        {
            float innerWidth = InnerWidth(width);
            float toggleWidth = ResolveToggleWidth(innerWidth, toggleReserve);
            float labelWidth = Mathf.Max(40f, innerWidth - toggleWidth - 12f);
            float topHeight = MeasureTopHeight(label, labelWidth);
            float descHeight = MeasureDescription(description, innerWidth);
            return PadY * 2f + topHeight + (descHeight > 0f ? DescriptionGap + descHeight : 0f);
        }

        public static bool DrawToggleRow(
            Rect row,
            string label,
            string description,
            bool value,
            int switchId,
            string onLabel = null,
            string offLabel = null,
            float toggleReserve = 0f,
            bool enabled = true)
        {
            UiWidgets.DrawSurfaceTile(row, UiTheme.SurfaceContainerHigh);
            float innerWidth = InnerWidth(row.width);
            float toggleWidth = ResolveToggleWidth(innerWidth, toggleReserve);
            float labelWidth = Mathf.Max(40f, innerWidth - toggleWidth - 12f);
            float topHeight = MeasureTopHeight(label, labelWidth);
            DrawTopLabelAndToggle(row, label, labelWidth, innerWidth, value, switchId, onLabel, offLabel, toggleReserve, enabled, out bool newValue);
            float descHeight = MeasureDescription(description, innerWidth);
            DrawDescription(row, row.x + PadX, innerWidth, row.y + PadY + topHeight + DescriptionGap, description, descHeight);
            return newValue;
        }

        public static float MeasureToggleSliderRow(float width, string label, string description, bool enabled, float toggleReserve = 0f)
        {
            float innerWidth = InnerWidth(width);
            float toggleWidth = ResolveToggleWidth(innerWidth, toggleReserve);
            float labelWidth = Mathf.Max(40f, innerWidth - toggleWidth - 12f);
            float topHeight = MeasureTopHeight(label, labelWidth);
            float descHeight = MeasureDescription(description, innerWidth);
            float height = PadY * 2f + topHeight;
            if (enabled)
            {
                height += ToggleSliderGap + SliderHeight;
            }
            if (descHeight > 0f)
            {
                height += DescriptionGap + descHeight;
            }
            return height;
        }

        public static void DrawToggleSliderRow(
            Rect row,
            string label,
            string description,
            ref bool enabled,
            ref float sliderValue,
            int switchId,
            int sliderId,
            int fieldId,
            float min,
            float max,
            UiSliderValueFormatter formatter = null,
            UiSliderValueParser parser = null,
            float step = 0f,
            string onLabel = null,
            string offLabel = null,
            float toggleReserve = 0f,
            float? defaultValue = null,
            string resetTooltip = null)
        {
            UiWidgets.DrawSurfaceTile(row, UiTheme.SurfaceContainerHigh);
            float innerWidth = InnerWidth(row.width);
            float toggleWidth = ResolveToggleWidth(innerWidth, toggleReserve);
            float labelWidth = Mathf.Max(40f, innerWidth - toggleWidth - 12f);
            float topHeight = MeasureTopHeight(label, labelWidth);
            bool wasEnabled = enabled;
            DrawTopLabelAndToggle(row, label, labelWidth, innerWidth, enabled, switchId, onLabel, offLabel, toggleReserve, true, out bool newEnabled);
            if (newEnabled != enabled)
            {
                enabled = newEnabled;
            }
            float y = row.y + PadY + topHeight;
            if (wasEnabled)
            {
                y += ToggleSliderGap;
                Rect sliderRect = new Rect(row.x + PadX, y, innerWidth, SliderHeight);
                sliderValue = UiWidgets.SliderWithInput(sliderRect, sliderValue, min, max, sliderId, fieldId, formatter, parser, step, defaultValue, resetTooltip);
                y += SliderHeight + DescriptionGap;
            }
            else
            {
                y += DescriptionGap;
            }
            float descHeight = MeasureDescription(description, innerWidth);
            DrawDescription(row, row.x + PadX, innerWidth, y, description, descHeight);
        }

        public static float MeasureSliderRow(float width, string label, string description, float controlHeight = SliderHeight)
        {
            float innerWidth = InnerWidth(width);
            float labelHeight = string.IsNullOrEmpty(label) ? 0f : Mathf.Max(LabelHeight, UiText.CalcWrappedHeight(label, innerWidth, GameFont.Small));
            float descHeight = MeasureDescription(description, innerWidth);
            return PadY * 2f + labelHeight + 4f + controlHeight + (descHeight > 0f ? DescriptionGap + descHeight : 0f);
        }

        public static float DrawSliderRow(
            Rect row,
            string label,
            string description,
            float value,
            float min,
            float max,
            int sliderId,
            int fieldId,
            UiSliderValueFormatter formatter = null,
            UiSliderValueParser parser = null,
            float step = 0f,
            float controlHeight = SliderHeight,
            float? defaultValue = null,
            string resetTooltip = null)
        {
            UiWidgets.DrawSurfaceTile(row, UiTheme.SurfaceContainerHigh);
            float innerWidth = InnerWidth(row.width);
            float labelHeight = string.IsNullOrEmpty(label) ? 0f : Mathf.Max(LabelHeight, UiText.CalcWrappedHeight(label, innerWidth, GameFont.Small));
            if (!string.IsNullOrEmpty(label))
            {
                UiText.DrawLabel(new Rect(row.x + PadX, row.y + PadY, innerWidth, labelHeight), label, UiTheme.OnSurface, TextAnchor.MiddleLeft, GameFont.Small, wrap: true);
            }
            float sliderY = row.y + PadY + labelHeight + 4f;
            float newValue = UiWidgets.SliderWithInput(
                new Rect(row.x + PadX, sliderY, innerWidth, controlHeight),
                value,
                min,
                max,
                sliderId,
                fieldId,
                formatter,
                parser,
                step,
                defaultValue,
                resetTooltip);
            float descHeight = MeasureDescription(description, innerWidth);
            DrawDescription(row, row.x + PadX, innerWidth, sliderY + controlHeight + DescriptionGap, description, descHeight);
            return newValue;
        }

        public static float MeasureActionRow(float width, string label, string description, float buttonWidth = ActionButtonWidth)
        {
            float innerWidth = InnerWidth(width);
            float labelWidth = Mathf.Max(40f, innerWidth - buttonWidth - 12f);
            float topHeight = Mathf.Max(ToggleHeight, string.IsNullOrEmpty(label) ? 0f : UiText.CalcWrappedHeight(label, labelWidth, GameFont.Small));
            float descHeight = MeasureDescription(description, innerWidth);
            return PadY * 2f + topHeight + (descHeight > 0f ? DescriptionGap + descHeight : 0f);
        }

        public static bool DrawActionRow(
            Rect row,
            string label,
            string description,
            string buttonLabel,
            int animationId,
            bool enabled = true,
            float buttonWidth = ActionButtonWidth)
        {
            UiWidgets.DrawSurfaceTile(row, UiTheme.SurfaceContainerHigh);
            float innerWidth = InnerWidth(row.width);
            float labelWidth = Mathf.Max(40f, innerWidth - buttonWidth - 12f);
            float topHeight = Mathf.Max(ToggleHeight, string.IsNullOrEmpty(label) ? 0f : UiText.CalcWrappedHeight(label, labelWidth, GameFont.Small));
            if (!string.IsNullOrEmpty(label))
            {
                UiText.DrawLabel(
                    new Rect(row.x + PadX, row.y + PadY, labelWidth, topHeight),
                    label,
                    UiTheme.OnSurface,
                    TextAnchor.MiddleLeft,
                    GameFont.Small,
                    wrap: true);
            }
            Rect buttonRect = new Rect(row.xMax - PadX - buttonWidth, row.y + PadY, buttonWidth, ToggleHeight);
            bool clicked = UiWidgets.Button(buttonRect, buttonLabel, false, animationId, enabled);
            float descHeight = MeasureDescription(description, innerWidth);
            DrawDescription(row, row.x + PadX, innerWidth, row.y + PadY + topHeight + DescriptionGap, description, descHeight);
            return clicked;
        }
    }
}
