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

        public static void DrawSurfaceTile(Rect rect, Color surfaceColor, float radius)
        {
            UiTheme.Renderer.DrawSurfaceTile(rect, surfaceColor, radius);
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

        public static string TextField(Rect rect, string text, int fieldId, bool valid, string hint = null)
        {
            string controlName = TextFieldControlName(fieldId);

            // 点击聚焦（聚焦后原生控件才接收键盘输入 / 显示光标）
            if (Event.current.type == EventType.MouseDown && Event.current.button == 0 && Mouse.IsOver(rect))
            {
                GUI.FocusControl(controlName);
            }
            bool focused = GUI.GetNameOfFocusedControl() == controlName;
            UiTheme.Renderer.DrawTextFieldFrame(rect, focused, valid, fieldId);

            GUI.SetNextControlName(controlName);
            GameFont oldFont = Text.Font;
            Text.Font = GameFont.Small;   // 让 GUI.skin.font 使用游戏字体
            string result = GUI.TextField(rect.ContractedBy(8f), text, UiDrawPrimitives.GetTransparentTextFieldStyle());
            Text.Font = oldFont;
            if (!focused && string.IsNullOrEmpty(result) && !string.IsNullOrEmpty(hint))
            {
                Color hintColor = UiTheme.OnSurfaceVariant;
                hintColor.a *= 0.75f;
                UiText.DrawLabelEllipsized(
                    new Rect(rect.x + 9f, rect.y, Mathf.Max(1f, rect.width - 18f), rect.height),
                    hint,
                    hintColor,
                    TextAnchor.MiddleLeft,
                    GameFont.Small);
            }
            return result;
        }

        public static string MultilineTextField(Rect rect, string text, int fieldId, bool valid, string hint = null)
        {
            string controlName = TextFieldControlName(fieldId);
            if (Event.current.type == EventType.MouseDown && Event.current.button == 0 && Mouse.IsOver(rect))
            {
                GUI.FocusControl(controlName);
            }
            bool focused = GUI.GetNameOfFocusedControl() == controlName;
            UiTheme.Renderer.DrawTextFieldFrame(rect, focused, valid, fieldId);

            GUI.SetNextControlName(controlName);
            GameFont oldFont = Text.Font;
            Text.Font = GameFont.Small;
            // 基于原生 Text.CurTextAreaStyle 克隆：保留 Waylith 的输入 / 光标 / 中文输入法行为，只去掉灰底并统一主题文字色。
            GUIStyle areaStyle = GetTransparentNativeTextAreaStyle();
            string result = GUI.TextArea(rect.ContractedBy(8f), text ?? string.Empty, areaStyle);
            Text.Font = oldFont;
            if (!focused && string.IsNullOrEmpty(result) && !string.IsNullOrEmpty(hint))
            {
                Color hintColor = UiTheme.OnSurfaceVariant;
                hintColor.a *= 0.75f;
                UiText.DrawLabel(
                    new Rect(rect.x + 9f, rect.y + 8f, Mathf.Max(1f, rect.width - 18f), Mathf.Max(1f, rect.height - 16f)),
                    hint,
                    hintColor,
                    TextAnchor.UpperLeft,
                    GameFont.Small,
                    wrap: true);
            }
            return result;
        }

        private static GUIStyle transparentNativeTextAreaStyle;

        private static GUIStyle GetTransparentNativeTextAreaStyle()
        {
            if (transparentNativeTextAreaStyle == null)
            {
                transparentNativeTextAreaStyle = new GUIStyle(Text.CurTextAreaStyle);
                transparentNativeTextAreaStyle.border = new RectOffset(0, 0, 0, 0);
                transparentNativeTextAreaStyle.margin = new RectOffset(0, 0, 0, 0);
                transparentNativeTextAreaStyle.padding = new RectOffset(0, 0, 0, 0);
                transparentNativeTextAreaStyle.alignment = TextAnchor.UpperLeft;
                transparentNativeTextAreaStyle.wordWrap = true;
            }
            GUIStyle s = transparentNativeTextAreaStyle;
            Color text = UiTheme.OnSurface;
            s.normal.background = null;
            s.hover.background = null;
            s.active.background = null;
            s.focused.background = null;
            s.normal.textColor = text;
            s.hover.textColor = text;
            s.active.textColor = text;
            s.focused.textColor = text;
            return s;
        }

        public static void NumberField(Rect rect, ref float value, ref string buffer, float min, out bool submitted, out bool cancelled, int fieldId = 0)
        {
            UiTheme.Renderer.DrawNumberFieldFrame(rect, fieldId);

            // 原版可靠的数值输入（无上限，仅按下限限制）；文字画在背景上，不被覆盖
            Widgets.TextFieldNumeric(rect.ContractedBy(1f), ref value, ref buffer, min, 1E+09f);

            submitted = false;
            cancelled = false;
            if (Event.current.type == EventType.KeyDown)
            {
                if (Event.current.keyCode == KeyCode.Return)
                {
                    submitted = true;
                    Event.current.Use();
                }
                else if (Event.current.keyCode == KeyCode.Escape)
                {
                    cancelled = true;
                    Event.current.Use();
                }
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
