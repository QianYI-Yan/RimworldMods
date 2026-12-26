using System.Collections.Generic;
using MoonLightQoL.ManyCats;
using MoonLightQoL.Policies;
using MoonLightQoL.Storage;
using MoonLightQoL.Theme;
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
        private Color policyStatusColor = MD3Theme.OnSurfaceVariant;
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
                float eased = UiAnim.EaseOutCubic(pageTransition);
                float slide = pageTransition >= 0.999f ? 0f : pageSlideDirection * (1f - eased) * 28f;
                GUI.BeginGroup(mainRect);
                try
                {
                    Rect pageRect = new Rect(slide, 0f, mainRect.width, mainRect.height);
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
                        Color overlay = MD3Theme.Surface;
                        overlay.a = (1f - eased) * 0.78f;
                        Widgets.DrawRectFast(new Rect(0f, 0f, mainRect.width, mainRect.height), overlay);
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
            float navRadius = MD3Theme.IsFluent ? MD3Theme.WindowCornerRadius : 16f;
            MD3Widgets.DrawRoundedRect(rect, MD3Theme.OutlineVariant, navRadius);
            MD3Widgets.DrawRoundedRect(rect.ContractedBy(1f), MD3Theme.NavigationSurface, Mathf.Max(0f, navRadius - 1f));

            float y = rect.y + Mathf.Lerp(18f, 14f, t);
            float headerAlpha = Mathf.Clamp01(t);
            if (headerAlpha > 0.01f)
            {
                Color headerColor = UiAnim.WithAlphaMul(MD3Theme.OnSurfaceVariant, headerAlpha);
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
            bool fluent = MD3Theme.IsFluent;
            float radius = fluent ? MD3Theme.NavItemCornerRadius : Mathf.Lerp(12f, 9f, t);

            if (hover > 0.005f && active < 0.995f)
            {
                Color hoverColor = MD3Theme.HoverStateLayer;
                hoverColor.a *= hover * (1f - active);
                MD3Widgets.DrawRoundedRect(itemRect, hoverColor, radius);
            }
            if (active > 0.005f)
            {
                if (fluent)
                {
                    // WinUI 3 NavigationView：浅层选中背景 + 左侧 3px 圆角 Accent 指示条。
                    Color activeBg = MD3Theme.SurfaceContainerHigh;
                    activeBg.a = active;
                    MD3Widgets.DrawRoundedRect(itemRect, activeBg, radius);
                    float barHeight = Mathf.Lerp(10f, itemRect.height * 0.56f, active);
                    Rect indicator = new Rect(itemRect.x + 1f, itemRect.center.y - barHeight * 0.5f, 3f, barHeight);
                    MD3Widgets.DrawRoundedRect(indicator, MD3Theme.WithAlpha(MD3Theme.Primary, active), 1.5f);
                }
                else
                {
                    Color activeBg = MD3Theme.Primary;
                    activeBg.a = 0.16f * active;
                    MD3Widgets.DrawRoundedRect(itemRect, activeBg, radius);
                }
            }

            Color iconColor = Color.Lerp(MD3Theme.OnSurfaceVariant, MD3Theme.Primary, active);
            Color labelColor = fluent
                ? Color.Lerp(MD3Theme.OnSurfaceVariant, MD3Theme.OnSurface, active)
                : Color.Lerp(MD3Theme.OnSurface, MD3Theme.Primary, active);

            float iconX = Mathf.Lerp(itemRect.center.x - 12f, itemRect.x + 14f, t);
            float iconY = Mathf.Lerp(itemRect.y + 12f, itemRect.y + (itemRect.height - 24f) * 0.5f, t);
            DrawGlyph(new Rect(iconX, iconY, 24f, 24f), glyph, iconColor);

            float expandedAlpha = Mathf.Clamp01((t - 0.35f) / 0.65f);
            float compactAlpha = Mathf.Clamp01(1f - t * 1.8f);
            if (expandedAlpha > 0.01f)
            {
                float badgeWidth = string.IsNullOrEmpty(badge) ? 0f : 36f;
                DrawLabelVerticallyCentered(
                    new Rect(itemRect.x + 48f, itemRect.y, Mathf.Max(20f, itemRect.width - 48f - badgeWidth - 8f), itemRect.height),
                    expandedLabelKey.Translate(),
                    UiAnim.WithAlphaMul(labelColor, expandedAlpha),
                    TextAnchor.MiddleLeft,
                    GameFont.Small);
                if (!string.IsNullOrEmpty(badge))
                {
                    DrawLabelVerticallyCentered(
                        new Rect(itemRect.xMax - 10f - badgeWidth, itemRect.y, badgeWidth, itemRect.height),
                        badge,
                        UiAnim.WithAlphaMul(MD3Theme.OnSurfaceVariant, expandedAlpha),
                        TextAnchor.MiddleRight,
                        GameFont.Small);
                }
            }
            if (compactAlpha > 0.01f)
            {
                DrawLabelVerticallyCentered(
                    new Rect(itemRect.x, itemRect.y + 38f, itemRect.width, 22f),
                    compactLabelKey.Translate(),
                    UiAnim.WithAlphaMul(labelColor, compactAlpha),
                    TextAnchor.MiddleCenter,
                    GameFont.Tiny);
            }

            TooltipHandler.TipRegion(itemRect, expandedLabelKey.Translate());
            if (Widgets.ButtonInvisible(itemRect) && currentPage != page)
            {
                pageSlideDirection = pageIndex > (int)currentPage ? 1 : -1;
                pageTransition = 0f;
                currentPage = page;
            }
            y += itemHeight + 6f;
        }

        private bool DrawButton(Rect rect, string label, bool emphasized, bool enabled, int animationId)
        {
            return MD3Text.DrawButton(rect, label, emphasized, enabled, animationId);
        }

        private bool DrawMiniButton(Rect rect, string label, bool enabled, int animationId)
        {
            return MD3Text.DrawMiniButton(rect, label, enabled, animationId);
        }

        private void DrawPageTitle(Rect rect, string text)
        {
            MD3Text.DrawPageTitle(rect, text);
        }

        private void DrawLabelVerticallyCentered(Rect rect, string text, Color color, TextAnchor anchor, GameFont font)
        {
            MD3Text.DrawLabelVerticallyCentered(rect, text, color, anchor, font);
        }

        private float DrawWrappedText(float x, float y, float width, string text, Color color, GameFont font)
        {
            return MD3Text.DrawWrappedText(x, y, width, text, color, font);
        }

        private void DrawWrappedText(Rect rect, string text, Color color, GameFont font)
        {
            MD3Text.DrawWrappedText(rect, text, color, font);
        }

        private float CalcWrappedHeight(string text, float width)
        {
            return MD3Text.CalcWrappedHeight(text, width);
        }

        private float CalcWrappedHeight(string text, float width, GameFont font)
        {
            return MD3Text.CalcWrappedHeight(text, width, font);
        }
    }
}
