using System;
using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace MoonLightQoL.UiKit.Core
{
    /// <summary>
    /// 统一控件 Facade：业务层只调用这里；控件外观 / 结构差异全部直接转发给 UiTheme.Renderer，
    /// 本文件不包含任何风格分支判断。
    /// </summary>
    public static partial class UiWidgets
    {
        // ── 外壳 / 层级 ───────────────────────────────────────
        public static void DrawMainContentBackdrop(Rect mainRect)
        {
            UiTheme.Renderer.DrawMainContentBackdrop(mainRect);
        }

        public static void DrawNavigationBackdrop(Rect navRect)
        {
            UiTheme.Renderer.DrawNavigationBackdrop(navRect);
        }

        public static void DrawTitleBarBackground(Rect titleBar, float radius, bool titleOnly)
        {
            UiTheme.Renderer.DrawTitleBarBackground(titleBar, radius, titleOnly);
        }

        public static void DrawTitleBarDivider(Rect innerCard, float y)
        {
            UiTheme.Renderer.DrawTitleBarDivider(innerCard, y);
        }

        public static void DrawStyleToggleButton(Rect rect, string label, float hover, float pressed)
        {
            UiTheme.Renderer.DrawStyleToggleButton(rect, label, hover, pressed);
        }

        // ── 卡片 / 容器 ───────────────────────────────────────
        public static void DrawCard(Rect rect, Color surfaceColor, float radius)
        {
            UiTheme.Renderer.DrawCard(rect, surfaceColor, radius);
        }

        public static void DrawCard(Rect rect, Color surfaceColor)
        {
            UiTheme.Renderer.DrawCard(rect, surfaceColor, UiTheme.CardCornerRadius);
        }

        public static void DrawSurfaceTile(Rect rect, Color surfaceColor, float radius)
        {
            UiTheme.Renderer.DrawSurfaceTile(rect, surfaceColor, radius);
        }

        public static void DrawSurfaceTile(Rect rect, Color surfaceColor)
        {
            UiTheme.Renderer.DrawSurfaceTile(rect, surfaceColor, UiTheme.ControlCornerRadius);
        }

        public static void DrawInteractiveHover(Rect rect, float radius, float hover, float pressed)
        {
            UiTheme.Renderer.DrawInteractiveHover(rect, radius, hover, pressed);
        }

        // ── 导航 / 页签 ───────────────────────────────────────
        public static void DrawNavIndicator(Rect navRect, Rect itemRect, float expandT, float alpha)
        {
            UiTheme.Renderer.DrawNavIndicator(navRect, itemRect, expandT, alpha);
        }

        public static void DrawNavItem(Rect itemRect, float expandT, float active, float hover, Texture2D glyph, string expandedLabel, string compactLabel, string badge)
        {
            UiTheme.Renderer.DrawNavItem(itemRect, expandT, active, hover, glyph, expandedLabel, compactLabel, badge);
        }

        public static void DrawMasterDetailNavIndicator(Rect containerRect, Rect itemRect, float alpha)
        {
            UiTheme.Renderer.DrawMasterDetailNavIndicator(containerRect, itemRect, alpha);
        }

        public static void DrawMasterDetailNavItem(Rect itemRect, float active, float hover, string label)
        {
            UiTheme.Renderer.DrawMasterDetailNavItem(itemRect, active, hover, label);
        }

        public static float TabGap => UiTheme.Renderer.TabGap;

        public static void DrawTabStripBackground(Rect tabRow)
        {
            UiTheme.Renderer.DrawTabStripBackground(tabRow);
        }

        public static bool DrawTab(Rect rect, string label, bool selected, int animId)
        {
            return UiTheme.Renderer.DrawTab(rect, label, selected, animId);
        }

        public static float TabIndicatorWidth(Rect tabRect, string label)
        {
            return UiTheme.Renderer.GetTabIndicatorWidth(tabRect, label);
        }

        public static void DrawTabIndicator(Rect tabRow, float centerX, float width, float alpha)
        {
            UiTheme.Renderer.DrawTabIndicator(tabRow, centerX, width, alpha);
        }

        // ── 指标卡 ────────────────────────────────────────────
        public static void DrawMetricCard(Rect card, bool isTotal)
        {
            UiTheme.Renderer.DrawMetricCard(card, isTotal);
        }

        public static Color MetricLabelColor(bool isTotal)
        {
            return UiTheme.Renderer.MetricLabelColor(isTotal);
        }

        public static Color MetricValueColor(bool isTotal)
        {
            return UiTheme.Renderer.MetricValueColor(isTotal);
        }

        // ── 按钮 ──────────────────────────────────────────────
        public static bool Button(Rect rect, string label, bool emphasized = false, int animationId = -1, bool enabled = true)
        {
            return UiTheme.Renderer.DrawButton(rect, label, emphasized, animationId, enabled);
        }

        public static bool MiniButton(Rect rect, string label, bool enabled, int animationId = -1)
        {
            return UiTheme.Renderer.DrawMiniButton(rect, label, enabled, animationId);
        }

        // ── 开关 / 滑块 ───────────────────────────────────────
        public static bool ToggleSwitch(Rect rect, bool value, int switchId, Color? backdrop = null, string onLabel = null, string offLabel = null)
        {
            return UiTheme.Renderer.DrawToggleSwitch(rect, value, switchId, backdrop, onLabel, offLabel);
        }

        public static float Slider(Rect rect, float value, float min, float max, int sliderId)
        {
            return UiTheme.Renderer.DrawSlider(rect, value, min, max, sliderId);
        }

        public static int SegmentSlider(Rect rect, int value, int segmentCount, int sliderId)
        {
            return UiTheme.Renderer.DrawSegmentSlider(rect, value, segmentCount, sliderId);
        }

        // ── 输入框（文本输入 / 交互逻辑共享，框体绘制转发给渲染器）──
        public static string TextFieldControlName(int fieldId)
        {
            return "UiTextField" + fieldId;
        }

        private sealed class MultilineScrollState
        {
            public Vector2 Scroll;
            public float LastUsedRealtime;
            public int LastCursorIndex = -1;
            public int LastTextLength = -1;
        }

        private static readonly Dictionary<int, MultilineScrollState> MultilineScrollStates = new Dictionary<int, MultilineScrollState>();
        private static readonly GUIContent MultilineMeasureContent = new GUIContent();

        private static int pendingFocusBlurFrame = -1;
        private static string pendingFocusBlurControlName;

        public static void FlushPendingFocusBlur()
        {
            if (pendingFocusBlurFrame < 0)
            {
                return;
            }
            bool fresh = Time.frameCount - pendingFocusBlurFrame <= 1;
            string expectedControlName = pendingFocusBlurControlName;
            pendingFocusBlurFrame = -1;
            pendingFocusBlurControlName = null;
            if (fresh
                && !string.IsNullOrEmpty(expectedControlName)
                && string.Equals(GUI.GetNameOfFocusedControl(), expectedControlName, StringComparison.Ordinal))
            {
                GUI.FocusControl(string.Empty);
            }
        }

        private static void HandleFocusInteractions(Rect rect, string controlName, ref bool focused)
        {
            if (Event.current == null || !GUI.enabled)
            {
                return;
            }
            if (Event.current.type == EventType.MouseDown && Event.current.button == 0)
            {
                if (Mouse.IsOver(rect))
                {
                    pendingFocusBlurFrame = -1;
                    pendingFocusBlurControlName = null;
                    GUI.FocusControl(controlName);
                    focused = true;
                }
                else if (focused)
                {
                    // 延迟到本帧所有输入框都检查完后再退焦，避免点击另一个输入框时被前一个框提前清掉。
                    pendingFocusBlurFrame = Time.frameCount;
                    pendingFocusBlurControlName = controlName;
                }
                return;
            }
            if (focused && Event.current.type == EventType.KeyDown && Event.current.keyCode == KeyCode.Escape)
            {
                GUI.FocusControl(string.Empty);
                Event.current.Use();
                focused = false;
            }
        }

        public static string TextField(Rect rect, string text, int fieldId, bool valid, string hint = null, float horizontalPadding = 10f, bool alignRight = false)
        {
            string controlName = TextFieldControlName(fieldId);
            bool focused = GUI.GetNameOfFocusedControl() == controlName;
            HandleFocusInteractions(rect, controlName, ref focused);
            UiTheme.Renderer.DrawTextFieldFrame(rect, focused, valid, fieldId);

            GUI.SetNextControlName(controlName);
            float padX = Mathf.Max(0f, horizontalPadding);
            Rect textRect = new Rect(rect.x + padX, rect.y, Mathf.Max(1f, rect.width - padX * 2f), rect.height);
            GUIStyle style = UiDrawPrimitives.GetTransparentTextFieldStyle(alignRight ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft);
            GameFont oldFont = Text.Font;
            string result;
            try
            {
                Text.Font = GameFont.Small;
                result = GUI.TextField(textRect, text ?? string.Empty, style);
            }
            finally
            {
                Text.Font = oldFont;
            }
            if (!focused && string.IsNullOrEmpty(result) && !string.IsNullOrEmpty(hint))
            {
                Color hintColor = UiTheme.OnSurfaceVariant;
                hintColor.a *= 0.75f;
                UiText.DrawLabelEllipsized(
                    textRect,
                    hint,
                    hintColor,
                    alignRight ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft,
                    GameFont.Small);
            }
            return result;
        }

        public static string MultilineTextField(Rect rect, string text, int fieldId, bool valid, string hint = null)
        {
            const float padX = 10f;
            const float padY = 8f;
            float scrollReserve = Mathf.Max(6f, UiTheme.Tokens.ScrollbarHoverWidth + 2f);
            Rect textRect = new Rect(rect.x + padX, rect.y + padY, Mathf.Max(1f, rect.width - padX * 2f), Mathf.Max(1f, rect.height - padY * 2f));
            Rect clickRect = new Rect(rect.x + padX, rect.y, Mathf.Max(1f, rect.width - padX * 2f - scrollReserve), rect.height);
            string controlName = TextFieldControlName(fieldId);
            bool focused = GUI.GetNameOfFocusedControl() == controlName;
            HandleFocusInteractions(clickRect, controlName, ref focused);
            UiTheme.Renderer.DrawTextFieldFrame(rect, focused, valid, fieldId);

            GUIStyle style = UiDrawPrimitives.GetTransparentTextAreaStyle();
            string value = text ?? string.Empty;
            string measureText = focused && !string.IsNullOrEmpty(Input.compositionString)
                ? value + Input.compositionString
                : value;
            float textWidth = Mathf.Max(10f, textRect.width - scrollReserve);
            MultilineMeasureContent.text = measureText;
            float contentHeight = Mathf.Max(textRect.height, style.CalcHeight(MultilineMeasureContent, textWidth) + 2f);

            if (!MultilineScrollStates.TryGetValue(fieldId, out MultilineScrollState state))
            {
                state = new MultilineScrollState();
                MultilineScrollStates[fieldId] = state;
            }
            state.LastUsedRealtime = Time.realtimeSinceStartup;
            float maxScroll = Mathf.Max(0f, contentHeight - textRect.height);
            Vector2 scroll = state.Scroll;
            scroll.x = 0f;
            scroll.y = Mathf.Clamp(scroll.y, 0f, maxScroll);
            int scrollId = 4800000 + (fieldId & 0x7FFF);

            GameFont oldFont = Text.Font;
            string result;
            try
            {
                Text.Font = GameFont.Small;
                // 始终保持 BeginScrollView 包装，避免在临界高度切换控件树丢失焦点或打断中文 IME。
                BeginScrollView(textRect, ref scroll, new Rect(0f, 0f, textRect.width, contentHeight), scrollId);
                try
                {
                    GUI.SetNextControlName(controlName);
                    result = GUI.TextArea(new Rect(0f, 0f, textWidth, contentHeight), value, style);
                    if (focused && Event.current != null && Event.current.type == EventType.Repaint && maxScroll > 0.5f)
                    {
                        try
                        {
                            if (GUIUtility.GetStateObject(typeof(TextEditor), GUIUtility.keyboardControl) is TextEditor editor)
                            {
                                int cursorIdx = editor.cursorIndex;
                                int len = result != null ? result.Length : 0;
                                if (cursorIdx != state.LastCursorIndex || len != state.LastTextLength)
                                {
                                    state.LastCursorIndex = cursorIdx;
                                    state.LastTextLength = len;
                                    float lineHeight = Mathf.Max(16f, Text.LineHeight);
                                    string prefix = result != null && cursorIdx > 0
                                        ? result.Substring(0, Mathf.Clamp(cursorIdx, 0, result.Length))
                                        : string.Empty;
                                    // GUIStyle.CalcHeight 会忽略尾随换行，追加占位空格补足新行高度。
                                    if (prefix.EndsWith("\n", StringComparison.Ordinal))
                                    {
                                        prefix += " ";
                                    }
                                    MultilineMeasureContent.text = prefix;
                                    float cursorY = style.CalcHeight(MultilineMeasureContent, textWidth) - lineHeight;
                                    cursorY = Mathf.Max(0f, cursorY);
                                    if (cursorY < scroll.y)
                                    {
                                        scroll.y = Mathf.Clamp(cursorY, 0f, maxScroll);
                                    }
                                    else if (cursorY + lineHeight > scroll.y + textRect.height)
                                    {
                                        scroll.y = Mathf.Clamp(cursorY + lineHeight - textRect.height, 0f, maxScroll);
                                    }
                                }
                            }
                        }
                        catch
                        {
                            // ignore editor state lookup failures
                        }
                    }
                }
                finally
                {
                    EndScrollView(textRect, ref scroll, contentHeight, scrollId, 4f);
                }
                state.Scroll = scroll;
                if (MultilineScrollStates.Count > 64)
                {
                    PruneMultilineScrollStates();
                }
            }
            finally
            {
                Text.Font = oldFont;
            }
            if (!focused && string.IsNullOrEmpty(result) && !string.IsNullOrEmpty(hint))
            {
                Color hintColor = UiTheme.OnSurfaceVariant;
                hintColor.a *= 0.75f;
                UiText.DrawLabel(textRect, hint, hintColor, TextAnchor.UpperLeft, GameFont.Small, wrap: true);
            }
            return result;
        }

        private static void PruneMultilineScrollStates()
        {
            float now = Time.realtimeSinceStartup;
            var stale = new List<int>();
            foreach (KeyValuePair<int, MultilineScrollState> pair in MultilineScrollStates)
            {
                if (now - pair.Value.LastUsedRealtime > 30f)
                {
                    stale.Add(pair.Key);
                }
            }
            for (int i = 0; i < stale.Count; i++)
            {
                MultilineScrollStates.Remove(stale[i]);
            }
        }

        // ── 滚动视口（统一平滑滚轮阻尼 + 手动拖动即时响应，绘制原语在 UiDrawPrimitives）────────
        public static void BeginScrollView(Rect viewRect, ref Vector2 scrollPosition, Rect contentRect, int scrollbarId)
        {
            UiDrawPrimitives.BeginScrollView(viewRect, ref scrollPosition, contentRect, scrollbarId);
        }

        public static void EndScrollView(Rect viewRect, ref Vector2 scrollPosition, float contentHeight, int scrollbarId, float cornerInset)
        {
            UiDrawPrimitives.EndScrollView();
            UiDrawPrimitives.DrawScrollbar(viewRect, ref scrollPosition, contentHeight, scrollbarId, cornerInset);
        }

        // ── 进度条 / 徽标 / 基础图标 ─────────────────────────────
        public static void ProgressBar(Rect rect, float progress, int animationId = -1)
        {
            float target = Mathf.Clamp01(progress);
            float shown = animationId >= 0 ? Mathf.Clamp01(UiAnim.Float(animationId, target, 16f)) : target;
            float radius = Mathf.Min(UiTheme.Tokens.ControlCornerRadius, rect.height * 0.5f);
            UiDrawPrimitives.DrawRoundedRect(rect, UiTheme.ControlFill, radius);
            if (shown <= 0.001f)
            {
                return;
            }
            Rect fill = new Rect(rect.x, rect.y, rect.width * shown, rect.height);
            if (fill.width >= 1f)
            {
                UiDrawPrimitives.DrawRoundedRect(fill, UiTheme.AccentFill, radius);
            }
        }

        public static float BadgeWidth(string text, float padX = 8f)
        {
            if (string.IsNullOrEmpty(text))
            {
                return padX * 2f;
            }
            return UiText.MeasureTextWidth(text, GameFont.Tiny) + padX * 2f;
        }

        public static void Badge(Rect rect, string text, Color? background = null, Color? textColor = null)
        {
            Color bg = background ?? UiTheme.SecondaryContainer;
            Color fg = textColor ?? UiTheme.OnSecondaryContainer;
            float radius = Mathf.Min(UiTheme.Tokens.InfoBadgeCornerRadius, rect.height * 0.5f);
            UiDrawPrimitives.DrawRoundedRect(rect, bg, radius);
            UiText.DrawLabel(rect, text ?? string.Empty, fg, TextAnchor.MiddleCenter, GameFont.Tiny);
        }

        public static void DrawChevron(Rect rect, bool expanded, Color color)
        {
            UiDrawPrimitives.DrawGlyph(rect, expanded ? UiDrawPrimitives.ChevronDownGlyph : UiDrawPrimitives.ChevronRightGlyph, color);
        }

        public static float ToggleWidth(float innerWidth)
        {
            return Mathf.Min(UiTheme.ToggleReserveWidth, Mathf.Max(52f, innerWidth * 0.25f));
        }

        public static void DrawCloseGlyph(Rect rect, Color color)
        {
            UiDrawPrimitives.DrawGlyph(rect, UiDrawPrimitives.CloseGlyph, color);
        }

        // ── 基础绘制转发（供页面自绘小部件复用圆角原语）────────
        public static void DrawRoundedRect(Rect rect, Color color, float radius)
        {
            UiDrawPrimitives.DrawRoundedRect(rect, color, radius);
        }

        public static void DrawRoundedRectOutline(Rect rect, Color outlineColor, float radius, float thickness, Color fillColor)
        {
            UiDrawPrimitives.DrawRoundedRectOutline(rect, outlineColor, radius, thickness, fillColor);
        }

        public static void DrawDivider(Rect rect, Color color)
        {
            UiDrawPrimitives.DrawDivider(rect, color);
        }

        public static void DrawVerticalFade(Rect rect, Color color, bool opaqueAtBottom)
        {
            UiDrawPrimitives.DrawVerticalFade(rect, color, opaqueAtBottom);
        }
    }
}
