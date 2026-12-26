using System.Collections.Generic;
using MoonLightQoL.ManyCats;
using MoonLightQoL.Policies;
using MoonLightQoL.Storage;
using MoonLightQoL.UiKit.Core;
using RimWorld;
using UnityEngine;
using Verse;

namespace MoonLightQoL.UI
{
    public partial class MoonLightQoLPanel
    {
        private enum PanelPage
        {
            Policies,
            Storage,
            Features,
            ManyCats
        }

        private const float ScrollbarReserve = 14f;
        private const float NavGap = 14f;
        private const float SidebarExpandedWidth = 216f;
        private const float SidebarCompactWidth = 76f;
        private const float SidebarExpandedBreakpoint = 960f;
        private const float TwoColumnBreakpoint = 760f;
        private const float StorageTwoColumnBreakpoint = 820f;
        private const float PageTitleHeight = 36f;
        private const float MetricCardHeight = 52f;
        private const float PolicyCardPadding = 10f;
        private const float PolicyCardHeaderHeight = 30f;
        private const float EntryChipHeight = 36f;
        private const float EntryChipPadLeft = 12f;
        private const float EntryChipPadRight = 12f;
        private const float EntryChipBoxSize = 18f;
        private const float EntryChipBoxGap = 10f;
        private const float EntryChipMinWidth = 150f;
        private const float EntryChipGapX = 8f;
        private const float EntryChipGapY = 8f;
        private const float EntryChipRadius = 8f;
        private const float EntrySourceGap = 24f;
        private const float GridGap = 10f;
        private const float BottomBarHeight = 68f;
        private const float StorageCardPadding = 18f;
        private const float PageTransitionDuration = 0.22f;
        private const float LayoutMorphSpeed = 11f;
        private const float PolicyReflowSpeed = 16f;

        private readonly List<Rect> chipLayoutScratch = new List<Rect>();
        private readonly Dictionary<string, float> labelWidthCache = new Dictionary<string, float>();
        private readonly Dictionary<string, float> sourceWidthCache = new Dictionary<string, float>();
        private PolicyScanResult scanResult;
        private PolicyInsertResult lastInsertResult;
        private Vector2 policyScrollPosition;
        private Vector2 storageScrollPosition;
        private PanelPage currentPage = PanelPage.Policies;
        private float sidebarExpand;
        private float pageTransition = 1f;
        private int pageSlideDirection = 1;
        private float policyColumnsBlend;
        private float storageColumnsBlend;
        private float storageEnabledAnim = 1f;
        private string policyStatusTextAnim = string.Empty;
        private float policyStatusVisibilityAnim;
        private Color policyStatusColor = UiTheme.OnSurfaceVariant;
        private bool policyStatusColorInitialized;
        private string policySnapshotStatusText = string.Empty;
        private bool policySnapshotStatusError;

        private void EnsureScanned()
        {
            if (scanResult == null)
            {
                RescanPolicies();
            }
        }

        private void RescanPolicies()
        {
            scanResult = PolicyRegenerator.ScanAll();
            lastInsertResult = null;
            policySnapshotStatusText = string.Empty;
            policySnapshotStatusError = false;
            labelWidthCache.Clear();
            sourceWidthCache.Clear();
        }

        private void DrawPanelContent(Rect contentRect)
        {
            if (scanResult == null)
            {
                RescanPolicies();
            }

            bool expandedTarget = contentRect.width >= SidebarExpandedBreakpoint;
            if (UiAnim.IsRepaint)
            {
                sidebarExpand = UiAnim.Toward01(sidebarExpand, expandedTarget ? 1f : 0f, 12f, UiAnim.Dt);
                if (pageTransition < 1f)
                {
                    pageTransition = Mathf.Min(1f, pageTransition + UiAnim.Dt / PageTransitionDuration);
                }
            }

            float navT = UiAnim.SmoothStep(sidebarExpand);
            float navWidth = Mathf.Lerp(SidebarCompactWidth, SidebarExpandedWidth, navT);
            Rect navRect = new Rect(contentRect.x, contentRect.y, navWidth, contentRect.height);
            DrawNavigation(navRect, navT);

            Rect mainRect = new Rect(
                navRect.xMax + NavGap,
                contentRect.y,
                Mathf.Max(0f, contentRect.xMax - navRect.xMax - NavGap),
                contentRect.height);
            if (mainRect.width > 80f && mainRect.height > 40f)
            {
                float layerPad = UiTheme.MainContentPadding;
                // 风格渲染器负责主内容区容器（Fluent 为独立抬起的 Layer 1；MD3 无容器直接铺 Surface）。
                UiWidgets.DrawMainContentBackdrop(mainRect);
                float eased = UiAnim.EaseOutCubic(pageTransition);
                float slide = pageTransition >= 0.999f ? 0f : pageSlideDirection * (1f - eased) * 28f;
                GUI.BeginGroup(mainRect);
                try
                {
                    Rect pageRect = new Rect(
                        slide + layerPad,
                        layerPad,
                        Mathf.Max(1f, mainRect.width - layerPad * 2f),
                        Mathf.Max(1f, mainRect.height - layerPad * 2f));
                    switch (currentPage)
                    {
                        case PanelPage.Policies:
                            DrawPoliciesPage(pageRect);
                            break;
                        case PanelPage.Storage:
                            DrawStoragePage(pageRect);
                            break;
                        case PanelPage.Features:
                            DrawFeaturesPage(pageRect);
                            break;
                        case PanelPage.ManyCats:
                            if (ManyCatsBridge.IsAvailable)
                            {
                                DrawManyCatsPage(pageRect);
                            }
                            else
                            {
                                DrawPoliciesPage(pageRect);
                            }
                            break;
                    }
                    if (pageTransition < 0.999f)
                    {
                        Color overlay = UiTheme.Surface;
                        overlay.a = (1f - eased) * 0.78f;
                        Widgets.DrawRectFast(
                            new Rect(layerPad, layerPad, Mathf.Max(0f, mainRect.width - layerPad * 2f), Mathf.Max(0f, mainRect.height - layerPad * 2f)),
                            overlay);
                    }
                }
                finally
                {
                    GUI.EndGroup();
                }
                FlushManyCatsPendingSavesIfReady();
            }

            GUI.color = Color.white;
            Text.Font = GameFont.Small;
            Text.Anchor = TextAnchor.UpperLeft;
            Text.WordWrap = true;
        }

        private void DrawNavigation(Rect rect, float t)
        {
            // 导航容器背景由风格渲染器绘制（MD3 为 SurfaceContainerLow 圆角容器；Fluent 无外框直接铺 Mica Base）。
            UiWidgets.DrawNavigationBackdrop(rect);

            float y = rect.y + Mathf.Lerp(18f, 14f, t);
            float headerAlpha = Mathf.Clamp01(t);
            if (headerAlpha > 0.01f)
            {
                Color headerColor = UiAnim.WithAlphaMul(UiTheme.OnSurfaceVariant, headerAlpha);
                DrawLabelVerticallyCentered(
                    new Rect(rect.x + 18f - (1f - t) * 8f, y, Mathf.Max(0f, rect.width - 36f), 20f),
                    "MLQ.NavSections".Translate(),
                    headerColor,
                    TextAnchor.MiddleLeft,
                    GameFont.Small);
            }
            y += Mathf.Lerp(0f, 28f, t);

            string countBadge = scanResult != null ? scanResult.TotalCount.ToString() : null;
            DrawNavItem(rect, ref y, t, PanelPage.Policies, PanelGlyphs.Policy, "MLQ.NavPolicies", "MLQ.NavPoliciesShort", countBadge);
            y += 6f;
            DrawNavItem(rect, ref y, t, PanelPage.Storage, PanelGlyphs.Storage, "MLQ.NavStorage", "MLQ.NavStorageShort", null);
            y += 6f;
            DrawNavItem(rect, ref y, t, PanelPage.Features, PanelGlyphs.Features, "MLQ.NavFeatures", "MLQ.NavFeaturesShort", null);
            if (ManyCatsBridge.IsAvailable)
            {
                y += 6f;
                DrawNavItem(rect, ref y, t, PanelPage.ManyCats, PanelGlyphs.ManyCats, "MLQ.NavManyCats", "MLQ.NavManyCatsShort", null);
            }
        }

        private void DrawNavItem(
            Rect navRect,
            ref float y,
            float t,
            PanelPage page,
            Texture2D glyph,
            string expandedLabelKey,
            string compactLabelKey,
            string badge)
        {
            float itemHeight = Mathf.Lerp(68f, 52f, t);
            float itemWidth = Mathf.Max(0f, navRect.width - 16f);
            Rect itemRect = new Rect(navRect.x + 8f, y, itemWidth, itemHeight);
            int pageIndex = (int)page;
            bool isCurrent = currentPage == page;
            float active = UiAnim.State(1000 + pageIndex, isCurrent, 18f);
            float hover = UiAnim.State(1010 + pageIndex, Mouse.IsOver(itemRect), 22f);

            // 导航项视觉完全由风格渲染器绘制（MD3 胶囊指示器 / WinUI Accent 竖条）。
            UiWidgets.DrawNavItem(
                itemRect,
                t,
                active,
                hover,
                glyph,
                expandedLabelKey.Translate(),
                compactLabelKey.Translate(),
                badge);

            TooltipHandler.TipRegion(itemRect, expandedLabelKey.Translate());
            if (Widgets.ButtonInvisible(itemRect) && currentPage != page)
            {
                pageSlideDirection = pageIndex > (int)currentPage ? 1 : -1;
                pageTransition = 0f;
                currentPage = page;
            }
            y += itemHeight + 6f;
        }

        private void DrawPageTitleWithInfo(Rect titleRect, string titleKey, string detailTipKey)
        {
            string title = titleKey.Translate();
            DrawPageTitle(new Rect(titleRect.x, titleRect.y, titleRect.width, titleRect.height), title);
            float titleWidth = UiText.MeasureTextWidth(title, GameFont.Medium);
            const float badgeSize = 20f;
            float badgeX = Mathf.Min(titleRect.x + titleWidth + 8f, titleRect.x + titleRect.width - badgeSize);
            Rect badgeRect = new Rect(badgeX, titleRect.y + (titleRect.height - badgeSize) * 0.5f, badgeSize, badgeSize);
            DrawInfoBadge(badgeRect, detailTipKey.Translate());
        }

        private void DrawInfoBadge(Rect rect, string tooltip)
        {
            bool hovered = Mouse.IsOver(rect);
            float hover = UiAnim.State(6950, hovered, 22f);
            float radius = rect.height * 0.5f;
            UiWidgets.DrawRoundedRectOutline(rect, UiTheme.ControlStroke, radius, 1f, UiTheme.ControlFill);
            if (hover > 0.005f)
            {
                UiWidgets.DrawRoundedRect(rect.ContractedBy(1f), UiAnim.WithAlphaMul(UiTheme.HoverStateLayer, hover), Mathf.Max(0f, radius - 1f));
            }
            UiText.DrawLabel(rect, "?", UiTheme.Primary, TextAnchor.MiddleCenter, GameFont.Small);
            if (!string.IsNullOrEmpty(tooltip))
            {
                TooltipHandler.TipRegion(rect, tooltip);
            }
        }

        private bool DrawButton(Rect rect, string label, bool emphasized, bool enabled, int animationId)
        {
            return UiText.DrawButton(rect, label, emphasized, enabled, animationId);
        }

        private bool DrawMiniButton(Rect rect, string label, bool enabled, int animationId)
        {
            return UiText.DrawMiniButton(rect, label, enabled, animationId);
        }

        private void DrawPageTitle(Rect rect, string text)
        {
            UiText.DrawPageTitle(rect, text);
        }

        private void DrawLabelVerticallyCentered(Rect rect, string text, Color color, TextAnchor anchor, GameFont font)
        {
            UiText.DrawLabelVerticallyCentered(rect, text, color, anchor, font);
        }

        private float DrawWrappedText(float x, float y, float width, string text, Color color, GameFont font)
        {
            return UiText.DrawWrappedText(x, y, width, text, color, font);
        }

        private void DrawWrappedText(Rect rect, string text, Color color, GameFont font)
        {
            UiText.DrawWrappedText(rect, text, color, font);
        }

        private float CalcWrappedHeight(string text, float width)
        {
            return UiText.CalcWrappedHeight(text, width);
        }

        private float CalcWrappedHeight(string text, float width, GameFont font)
        {
            return UiText.CalcWrappedHeight(text, width, font);
        }
    }
}
