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
            }

            GUI.color = Color.white;
            Text.Font = GameFont.Small;
            Text.Anchor = TextAnchor.UpperLeft;
            Text.WordWrap = true;
        }

        private void DrawNavigation(Rect rect, float t)
        {
            Color border = Color.Lerp(MD3Theme.SurfaceContainer, MD3Theme.Outline, 0.4f);
            border.a = 1f;
            MD3Widgets.DrawRoundedRect(rect, border, 16f);
            MD3Widgets.DrawRoundedRect(rect.ContractedBy(1f), MD3Theme.SurfaceContainer, 15f);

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
            float radius = Mathf.Lerp(12f, 9f, t);

            if (hover > 0.005f && active < 0.995f)
            {
                Color hoverColor = MD3Theme.HoverStateLayer;
                hoverColor.a *= hover * (1f - active);
                MD3Widgets.DrawRoundedRect(itemRect, hoverColor, radius);
            }
            if (active > 0.005f)
            {
                Color activeBg = MD3Theme.Primary;
                activeBg.a = 0.16f * active;
                MD3Widgets.DrawRoundedRect(itemRect, activeBg, radius);
            }

            Color iconColor = Color.Lerp(MD3Theme.OnSurfaceVariant, MD3Theme.Primary, active);
            Color labelColor = Color.Lerp(MD3Theme.OnSurface, MD3Theme.Primary, active);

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
            return MD3Widgets.MD3Button(rect, label, emphasized, animationId, enabled);
        }

        private bool DrawMiniButton(Rect rect, string label, bool enabled, int animationId)
        {
            const int enabledAnimOffset = 50000;
            float enabledT = UiAnim.State(animationId + enabledAnimOffset, enabled, 18f);
            MD3Widgets.DrawRoundedRect(rect, Color.Lerp(MD3Theme.SurfaceContainer, MD3Theme.SurfaceContainerHigh, enabledT), 6f);
            float hover = UiAnim.State(animationId, enabled && Mouse.IsOver(rect), 22f);
            float hoverAlpha = hover * enabledT;
            if (hoverAlpha > 0.005f)
            {
                MD3Widgets.DrawRoundedRect(rect, UiAnim.WithAlphaMul(MD3Theme.HoverStateLayer, hoverAlpha), 6f);
            }
            DrawLabelVerticallyCentered(
                rect,
                label,
                Color.Lerp(MD3Theme.DisabledText, MD3Theme.OnSurface, enabledT),
                TextAnchor.MiddleCenter,
                GameFont.Small);
            return enabled && Widgets.ButtonInvisible(rect);
        }

        private void DrawPageTitle(Rect rect, string text)
        {
            Color oldColor = GUI.color;
            GameFont oldFont = Text.Font;
            TextAnchor oldAnchor = Text.Anchor;
            bool oldWrap = Text.WordWrap;
            GUI.color = MD3Theme.OnSurface;
            Text.Font = GameFont.Medium;
            Text.Anchor = TextAnchor.MiddleLeft;
            Text.WordWrap = false;
            Widgets.Label(rect, text);
            GUI.color = oldColor;
            Text.Font = oldFont;
            Text.Anchor = oldAnchor;
            Text.WordWrap = oldWrap;
        }

        private void DrawLabelVerticallyCentered(Rect rect, string text, Color color, TextAnchor anchor, GameFont font)
        {
            Color oldColor = GUI.color;
            GameFont oldFont = Text.Font;
            TextAnchor oldAnchor = Text.Anchor;
            bool oldWrap = Text.WordWrap;
            GUI.color = color;
            Text.Font = font;
            Text.Anchor = anchor;
            Text.WordWrap = false;
            Widgets.Label(rect, text);
            GUI.color = oldColor;
            Text.Font = oldFont;
            Text.Anchor = oldAnchor;
            Text.WordWrap = oldWrap;
        }

        private float DrawWrappedText(float x, float y, float width, string text, Color color, GameFont font)
        {
            float height = CalcWrappedHeight(text, width, font);
            Color oldColor = GUI.color;
            GameFont oldFont = Text.Font;
            TextAnchor oldAnchor = Text.Anchor;
            bool oldWrap = Text.WordWrap;
            GUI.color = color;
            Text.Font = font;
            Text.Anchor = TextAnchor.UpperLeft;
            Text.WordWrap = true;
            Widgets.Label(new Rect(x, y, width, height), text);
            GUI.color = oldColor;
            Text.Font = oldFont;
            Text.Anchor = oldAnchor;
            Text.WordWrap = oldWrap;
            return height;
        }

        private float CalcWrappedHeight(string text, float width)
        {
            return CalcWrappedHeight(text, width, GameFont.Small);
        }

        private float CalcWrappedHeight(string text, float width, GameFont font)
        {
            if (string.IsNullOrEmpty(text))
            {
                return 0f;
            }
            float minHeight = Text.LineHeightOf(font);
            GameFont oldFont = Text.Font;
            TextAnchor oldAnchor = Text.Anchor;
            bool oldWrap = Text.WordWrap;
            Text.Font = font;
            Text.Anchor = TextAnchor.UpperLeft;
            Text.WordWrap = true;
            float height = Text.CalcHeight(text, Mathf.Max(10f, width));
            Text.Font = oldFont;
            Text.Anchor = oldAnchor;
            Text.WordWrap = oldWrap;
            return Mathf.Max(minHeight, height);
        }

    }
}
