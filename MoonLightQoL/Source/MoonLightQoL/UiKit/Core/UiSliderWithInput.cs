using System.Globalization;
using UnityEngine;
using Verse;

namespace MoonLightQoL.UiKit.Core
{
    public delegate string UiSliderValueFormatter(float value);

    public delegate float UiSliderValueParser(string text, float fallback);

    /// <summary>
    /// 可输入数值的滑条（零业务依赖）：左侧主题滑条 + 右侧紧凑数字输入框。
    /// 回车 / 失焦时解析、钳制范围并回写滑条；转义取消本次编辑。
    /// </summary>
    public static partial class UiWidgets
    {
        private sealed class SliderInputState
        {
            public string Text = string.Empty;
            public bool HadFocus;
            public bool Initialized;
            public float LastUsedRealtime;
        }

        private static readonly System.Collections.Generic.Dictionary<int, SliderInputState> SliderInputStates =
            new System.Collections.Generic.Dictionary<int, SliderInputState>();

        private const float DefaultInputWidth = 84f;
        private const float CompactInputWidth = 76f;
        private const float InputHeight = 28f;
        private const float InputGap = 10f;
        private const float InputPadX = 6f;

        public static float SliderWithInput(
            Rect rect,
            float value,
            float min,
            float max,
            int sliderId,
            int fieldId,
            UiSliderValueFormatter formatter = null,
            UiSliderValueParser parser = null,
            float step = 0f,
            float? defaultValue = null,
            string resetTooltip = null)
        {
            bool showReset = false;
            if (defaultValue.HasValue)
            {
                float dflt = defaultValue.Value;
                bool bothInf = float.IsPositiveInfinity(value) && float.IsPositiveInfinity(dflt);
                showReset = !bothInf && (float.IsInfinity(value) != float.IsInfinity(dflt) || Mathf.Abs(value - dflt) > 0.0005f);
            }
            const float resetBtnSize = 28f;
            const float resetBtnGap = 6f;
            float resetReserve = defaultValue.HasValue ? (resetBtnSize + resetBtnGap) : 0f;
            float usableWidth = Mathf.Max(40f, rect.width - resetReserve);

            float inputWidth = usableWidth >= 260f
                ? DefaultInputWidth
                : Mathf.Min(CompactInputWidth, Mathf.Max(42f, usableWidth * 0.42f));
            Rect sliderRect = new Rect(rect.x, rect.y, Mathf.Max(12f, usableWidth - inputWidth - InputGap), rect.height);
            Rect inputRect = new Rect(sliderRect.xMax + InputGap, rect.center.y - InputHeight * 0.5f, inputWidth, InputHeight);

            bool maxIsPositiveInf = float.IsPositiveInfinity(max);
            float sliderMin = float.IsFinite(min) ? min : 0f;
            float finiteBound = maxIsPositiveInf
                ? Mathf.Max(sliderMin + 100f, float.IsFinite(value) ? Mathf.Max(value * 1.25f, value + 25f) : sliderMin + 100f)
                : (float.IsFinite(max) && max > sliderMin ? max : sliderMin + 1f);
            float sliderMax = maxIsPositiveInf ? finiteBound + Mathf.Max(1f, (finiteBound - sliderMin) * 0.05f) : finiteBound;
            float sliderInputVal = maxIsPositiveInf && float.IsPositiveInfinity(value) ? sliderMax : value;
            float rawSliderValue = Slider(sliderRect, sliderInputVal, sliderMin, sliderMax, sliderId);

            // 轨道上的默认值刻度小圆点（远离两端且与当前值明显分离时才绘制，避免左端半圆破洞）
            if (defaultValue.HasValue && float.IsFinite(defaultValue.Value) && sliderRect.width > 36f)
            {
                float dfltT = Mathf.Clamp01(Mathf.InverseLerp(sliderMin, sliderMax, defaultValue.Value));
                float valT = Mathf.Clamp01(Mathf.InverseLerp(sliderMin, sliderMax, float.IsPositiveInfinity(value) ? sliderMax : value));
                if (dfltT > 0.03f && dfltT < 0.97f && Mathf.Abs(dfltT - valT) >= 0.035f)
                {
                    float trackInset = 4f;
                    float tickX = sliderRect.x + trackInset + Mathf.Max(1f, sliderRect.width - trackInset * 2f) * dfltT;
                    float tickY = sliderRect.center.y;
                    Color tickColor = dfltT <= valT ? UiTheme.OnPrimary : UiTheme.Primary;
                    tickColor.a *= 0.65f;
                    DrawRoundedRect(new Rect(tickX - 2f, tickY - 2f, 4f, 4f), tickColor, 2f);
                }
            }

            if (!maxIsPositiveInf && step > 0.0001f)
            {
                rawSliderValue = Mathf.Clamp(
                    sliderMin + Mathf.Round((rawSliderValue - sliderMin) / step) * step,
                    sliderMin,
                    sliderMax);
            }
            bool snappedToInf = maxIsPositiveInf && rawSliderValue >= sliderMax - 0.0001f;
            float sliderValue = snappedToInf
                ? float.PositiveInfinity
                : (maxIsPositiveInf ? Mathf.Min(rawSliderValue, finiteBound) : rawSliderValue);
            if (!SliderInputStates.TryGetValue(fieldId, out SliderInputState state))
            {
                state = new SliderInputState();
                SliderInputStates[fieldId] = state;
            }
            state.LastUsedRealtime = Time.realtimeSinceStartup;
            string currentDisplay = FormatSliderInputValue(value, formatter);
            string controlName = TextFieldControlName(fieldId);
            bool focusedBefore = GUI.GetNameOfFocusedControl() == controlName;
            bool enterPressed = focusedBefore
                && Event.current != null
                && Event.current.type == EventType.KeyDown
                && (Event.current.keyCode == KeyCode.Return || Event.current.keyCode == KeyCode.KeypadEnter);
            bool cancelRequested = focusedBefore
                && Event.current != null
                && Event.current.type == EventType.KeyDown
                && Event.current.keyCode == KeyCode.Escape;
            bool bothPosInf = float.IsPositiveInfinity(sliderValue) && float.IsPositiveInfinity(value);
            bool sliderChanged = !bothPosInf && (float.IsInfinity(sliderValue) != float.IsInfinity(value) || Mathf.Abs(sliderValue - value) > 0.0001f);
            if (sliderChanged)
            {
                value = sliderValue;
                state.Text = FormatSliderInputValue(value, formatter);
                if (focusedBefore)
                {
                    GUI.FocusControl(string.Empty);
                    focusedBefore = false;
                    state.HadFocus = false;
                }
            }
            if (!state.Initialized)
            {
                state.Text = currentDisplay;
                state.Initialized = true;
            }
            else if (!focusedBefore && !state.HadFocus)
            {
                state.Text = FormatSliderInputValue(value, formatter);
            }
            if (cancelRequested)
            {
                state.Text = FormatSliderInputValue(value, formatter);
            }

            if (defaultValue.HasValue && showReset)
            {
                Rect resetRect = new Rect(inputRect.xMax + resetBtnGap, rect.center.y - resetBtnSize * 0.5f, resetBtnSize, resetBtnSize);
                bool resetHovered = GUI.enabled && Mouse.IsOver(resetRect);
                float resetHoverT = UiAnim.State(sliderId + 9100, resetHovered, 24f);
                if (resetHoverT > 0.01f)
                {
                    Color hoverBg = UiTheme.SurfaceContainerHighest;
                    hoverBg.a *= resetHoverT;
                    DrawRoundedRect(resetRect, hoverBg, resetBtnSize * 0.5f);
                }
                Color iconColor = Color.Lerp(UiTheme.OnSurfaceVariant, UiTheme.Primary, resetHoverT);
                UiText.DrawLabel(resetRect, "↺", iconColor, TextAnchor.MiddleCenter, GameFont.Small);
                if (GUI.enabled && Widgets.ButtonInvisible(resetRect))
                {
                    value = defaultValue.Value;
                    state.Text = FormatSliderInputValue(value, formatter);
                    if (focusedBefore)
                    {
                        GUI.FocusControl(string.Empty);
                        focusedBefore = false;
                        state.HadFocus = false;
                    }
                    return value;
                }
                if (!string.IsNullOrEmpty(resetTooltip))
                {
                    UiTooltip.Register(resetRect, resetTooltip);
                }
            }

            bool validForDisplay = !focusedBefore || ValidateSliderInputText(state.Text, parser, min, max);
            string inputResult = TextField(inputRect, state.Text ?? string.Empty, fieldId, validForDisplay, null, InputPadX, true) ?? string.Empty;
            bool focusedAfter = GUI.GetNameOfFocusedControl() == controlName;

            bool commit = false;
            if (cancelRequested)
            {
                state.HadFocus = false;
            }
            else if (focusedAfter)
            {
                state.Text = inputResult;
                if (enterPressed)
                {
                    commit = true;
                    Event.current?.Use();
                    GUI.FocusControl(null);
                    focusedAfter = false;
                }
            }
            else if (state.HadFocus)
            {
                commit = true;
            }

            if (commit)
            {
                if (TryParseSliderInputValue(state.Text, parser, out float parsed))
                {
                    parsed = ClampParsedValue(parsed, min, max, step);
                    value = parsed;
                }
                state.Text = FormatSliderInputValue(value, formatter);
                state.HadFocus = false;
            }
            else if (!focusedAfter && !state.HadFocus && !sliderChanged)
            {
                state.Text = FormatSliderInputValue(value, formatter);
            }

            state.HadFocus = focusedAfter;
            if (SliderInputStates.Count > 64 || Time.frameCount % 180 == 0)
            {
                PruneSliderInputStates(fieldId);
            }
            return value;
        }

        private static float ClampParsedValue(float parsed, float min, float max, float step)
        {
            if (float.IsPositiveInfinity(parsed) && float.IsPositiveInfinity(max))
            {
                return parsed;
            }
            parsed = Mathf.Clamp(parsed, min, max);
            if (step > 0f)
            {
                parsed = Mathf.Clamp(Mathf.Round(parsed / step) * step, min, max);
            }
            return parsed;
        }

        private static bool ValidateSliderInputText(string text, UiSliderValueParser parser, float min, float max)
        {
            if (!TryParseSliderInputValue(text, parser, out float parsed))
            {
                return false;
            }
            if (float.IsNaN(parsed))
            {
                return false;
            }
            if (float.IsInfinity(parsed) && !float.IsInfinity(max))
            {
                return false;
            }
            return parsed >= min - 0.0005f && parsed <= max + 0.0005f;
        }

        private static bool TryParseSliderInputValue(string text, UiSliderValueParser parser, out float parsed)
        {
            parsed = 0f;
            if (string.IsNullOrWhiteSpace(text))
            {
                return false;
            }
            if (parser != null)
            {
                try
                {
                    parsed = parser(text, float.NaN);
                    return !float.IsNaN(parsed);
                }
                catch
                {
                    return false;
                }
            }
            string cleaned = text.Trim().TrimEnd('%', 'h', 'H', ' ');
            if (float.TryParse(cleaned, NumberStyles.Float, CultureInfo.InvariantCulture, out parsed))
            {
                return !float.IsNaN(parsed);
            }
            if (float.TryParse(cleaned, NumberStyles.Float, CultureInfo.CurrentCulture, out parsed))
            {
                return !float.IsNaN(parsed);
            }
            return false;
        }

        private static readonly System.Collections.Generic.List<int> StaleSliderIds =
            new System.Collections.Generic.List<int>();

        private static void PruneSliderInputStates(int activeFieldId)
        {
            float now = Time.realtimeSinceStartup;
            StaleSliderIds.Clear();
            foreach (System.Collections.Generic.KeyValuePair<int, SliderInputState> pair in SliderInputStates)
            {
                if (pair.Key == activeFieldId)
                {
                    continue;
                }
                if (now - pair.Value.LastUsedRealtime > 30f)
                {
                    StaleSliderIds.Add(pair.Key);
                }
            }
            for (int i = 0; i < StaleSliderIds.Count; i++)
            {
                SliderInputStates.Remove(StaleSliderIds[i]);
            }
        }

        private static string FormatSliderInputValue(float value, UiSliderValueFormatter formatter)
        {
            if (formatter != null)
            {
                try
                {
                    return formatter(value) ?? string.Empty;
                }
                catch
                {
                    // fall back to default formatting
                }
            }
            return value.ToString("0.##", CultureInfo.InvariantCulture);
        }

    }
}
