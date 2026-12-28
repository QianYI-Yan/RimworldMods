using UnityEngine;

namespace MoonLightQoL.UiKit.Core
{
    /// <summary>
    /// 风格渲染器接口：所有 MD3 / Win10 的结构性差异都收敛在各 Style Renderer 中，
    /// 业务页面只通过 UiWidgets 转发调用，不包含任何风格分支判断。
    /// </summary>
    public interface IUiStyleRenderer
    {
        // ── 外壳 / 层级 ───────────────────────────────────────
        void DrawMainContentBackdrop(Rect mainRect);
        void DrawNavigationBackdrop(Rect navRect);
        void DrawTitleBarBackground(Rect titleBar, float radius, bool titleOnly);
        void DrawTitleBarDivider(Rect innerCard, float y);
        void DrawStyleToggleButton(Rect rect, string label, float hover, float pressed);

        // ── 卡片 / 容器 ───────────────────────────────────────
        void DrawCard(Rect rect, Color surfaceColor, float radius);
        void DrawSurfaceTile(Rect rect, Color surfaceColor, float radius);
        void DrawInteractiveHover(Rect rect, float radius, float hover, float pressed);

        // ── 导航 / 页签 ───────────────────────────────────────
        void DrawNavIndicator(Rect navRect, Rect itemRect, float expandT, float alpha);
        void DrawNavItem(Rect itemRect, float expandT, float active, float hover, Texture2D glyph, string expandedLabel, string compactLabel, string badge);
        void DrawMasterDetailNavIndicator(Rect containerRect, Rect itemRect, float alpha);
        void DrawMasterDetailNavItem(Rect itemRect, float active, float hover, string label);
        float TabGap { get; }
        void DrawTabStripBackground(Rect tabRow);
        bool DrawTab(Rect rect, string label, bool selected, int animId);
        float GetTabIndicatorWidth(Rect tabRect, string label);
        void DrawTabIndicator(Rect tabRow, float centerX, float width, float alpha);

        // ── 指标卡 ────────────────────────────────────────────
        void DrawMetricCard(Rect card, bool isTotal);
        Color MetricLabelColor(bool isTotal);
        Color MetricValueColor(bool isTotal);

        // ── 按钮 ──────────────────────────────────────────────
        bool DrawButton(Rect rect, string label, bool emphasized, int animationId, bool enabled);
        bool DrawMiniButton(Rect rect, string label, bool enabled, int animationId);

        // ── 开关 / 滑块 ───────────────────────────────────────
        bool DrawToggleSwitch(Rect rect, bool value, int switchId, Color? backdrop, string onLabel, string offLabel);
        float DrawSlider(Rect rect, float value, float min, float max, int sliderId);
        int DrawSegmentSlider(Rect rect, int value, int segmentCount, int sliderId);

        // ── 输入框 ────────────────────────────────────────────
        void DrawTextFieldFrame(Rect rect, bool focused, bool valid, int fieldId);
        void DrawNumberFieldFrame(Rect rect, int fieldId);
    }
}
