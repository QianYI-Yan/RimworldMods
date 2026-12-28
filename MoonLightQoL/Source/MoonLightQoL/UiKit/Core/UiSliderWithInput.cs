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
        }

        private static readonly System.Collections.Generic.Dictionary<int, SliderInputState> SliderInputStates =
            new System.Collections.Generic.Dictionary<int, SliderInputState>();

        public static float SliderWithInput(
            Rect rect,
            float value,
            float min,
            float max,
            int sliderId,
            int fieldId,
            UiSliderValueFormatter formatter = null,
            UiSliderValueParser parser = null,
            float step = 0f)
        {
            float inputWidth = Mathf.Clamp(rect.width * 0.24f, 58f, 78f);
            float gap = 8f;
            float inputHeight = Mathf.Max(rect.height, 26f);
            Rect sliderRect = new Rect(rect.x, rect.y, Mathf.Max(12f, rect.width - inputWidth - gap), rect.height);
            Rect inputRect = new Rect(sliderRect.xMax + gap, rect.center.y - inputHeight * 0.5f, inputWidth, inputHeight);

            float sliderValue = Slider(sliderRect, value, min, max, sliderId);
            if (!SliderInputStates.TryGetValue(fieldId, out SliderInputState state))
            {
                state = new SliderInputState();
                SliderInputStates[fieldId] = state;
            }
            string currentDisplay = FormatSliderInputValue(value, formatter);
            string controlName = TextFieldControlName(fieldId);
            bool focusedBefore = GUI.GetNameOfFocusedControl() == controlName;
            bool sliderChanged = Mathf.Abs(sliderValue - value) > 0.0001f;
            if (sliderChanged)
            {
                value = sliderValue;
                if (!focusedBefore)
                {
                    state.Text = FormatSliderInputValue(value, formatter);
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

            string inputResult = TextField(inputRect, state.Text ?? string.Empty, fieldId, true, null) ?? string.Empty;
            bool focusedAfter = GUI.GetNameOfFocusedControl() == controlName;

            bool commit = false;
            if (focusedAfter)
            {
                state.Text = inputResult;
                if (Event.current != null && Event.current.type == EventType.KeyDown)
                {
                    if (Event.current.keyCode == KeyCode.Return || Event.current.keyCode == KeyCode.KeypadEnter)
                    {
                        commit = true;
                        Event.current.Use();
                        GUI.FocusControl(null);
                    }
                    else if (Event.current.keyCode == KeyCode.Escape)
                    {
                        state.Text = FormatSliderInputValue(value, formatter);
                        GUI.FocusControl(null);
                        Event.current.Use();
                    }
                }
            }
            else if (state.HadFocus)
            {
                commit = true;
            }

            if (commit)
            {
                float parsed = ParseSliderInputValue(state.Text, parser, value);
                parsed = Mathf.Clamp(parsed, min, max);
                if (step > 0f)
                {
                    parsed = Mathf.Clamp(Mathf.Round(parsed / step) * step, min, max);
                }
                value = parsed;
                state.Text = FormatSliderInputValue(value, formatter);
            }
            else if (!focusedAfter && !state.HadFocus && !sliderChanged)
            {
                state.Text = FormatSliderInputValue(value, formatter);
            }

            state.HadFocus = focusedAfter;
            return value;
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

        private static float ParseSliderInputValue(string text, UiSliderValueParser parser, float fallback)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                return fallback;
            }
            if (parser != null)
            {
                try
                {
                    return parser(text, fallback);
                }
                catch
                {
                    return fallback;
                }
            }
            string cleaned = text.Trim().TrimEnd('%', 'h', 'H', ' ');
            if (float.TryParse(cleaned, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsed))
            {
                return parsed;
            }
            if (float.TryParse(cleaned, NumberStyles.Float, CultureInfo.CurrentCulture, out parsed))
            {
                return parsed;
            }
            return fallback;
        }
    }
}
