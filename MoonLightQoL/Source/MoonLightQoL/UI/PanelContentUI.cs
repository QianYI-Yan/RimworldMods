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

        private void DrawPoliciesPage(Rect rect)
        {
            int total = scanResult?.TotalCount ?? 0;
            int selected = CountSelectedEntries();
            float y = rect.y;

            const float toolbarTotalWidth = 3f * 108f + 2f * 8f;
            float titleWidth = Mathf.Max(120f, rect.width - toolbarTotalWidth - 16f);
            DrawPageTitle(new Rect(rect.x, y, titleWidth, PageTitleHeight), "MLQ.PolicyCardTitle".Translate());

            float bx = rect.xMax - toolbarTotalWidth;
            if (DrawButton(new Rect(bx, y, 108f, PageTitleHeight), "MLQ.Refresh".Translate(), false, true, 6001))
            {
                RescanPolicies();
            }
            bx += 116f;
            if (DrawButton(new Rect(bx, y, 108f, PageTitleHeight), "MLQ.SelectAll".Translate(), false, total > 0 && selected < total, 6002))
            {
                SetAllSelected(true);
            }
            bx += 116f;
            if (DrawButton(new Rect(bx, y, 108f, PageTitleHeight), "MLQ.SelectNone".Translate(), false, selected > 0, 6003))
            {
                SetAllSelected(false);
            }

            y += PageTitleHeight + 6f;
            y += DrawWrappedText(rect.x, y, rect.width, "MLQ.PolicyCardDesc".Translate(), MD3Theme.OnSurfaceVariant, GameFont.Small) + 8f;
            DrawMetricsStrip(new Rect(rect.x, y, rect.width, MetricCardHeight));
            y += MetricCardHeight + 10f;

            Rect bottomRect = new Rect(rect.x, rect.yMax - BottomBarHeight, rect.width, BottomBarHeight);
            Rect scrollRect = new Rect(rect.x, y, rect.width, Mathf.Max(0f, bottomRect.y - 10f - y));
            if (scrollRect.height > 12f)
            {
                DrawPolicyGrid(scrollRect);
            }
            DrawPolicyActionBar(bottomRect);
        }

        private void DrawMetricsStrip(Rect rect)
        {
            string[] labels =
            {
                "MLQ.Total".Translate(),
                PolicyRegenerator.CategoryName(PolicyCategory.Apparel),
                PolicyRegenerator.CategoryName(PolicyCategory.Food),
                PolicyRegenerator.CategoryName(PolicyCategory.Drug),
                PolicyRegenerator.CategoryName(PolicyCategory.Reading)
            };
            int[] values =
            {
                scanResult?.TotalCount ?? 0,
                GetCategoryCount(PolicyCategory.Apparel),
                GetCategoryCount(PolicyCategory.Food),
                GetCategoryCount(PolicyCategory.Drug),
                GetCategoryCount(PolicyCategory.Reading)
            };

            float gap = 8f;
            float cardWidth = Mathf.Max(40f, (rect.width - gap * 4f) / 5f);
            for (int i = 0; i < 5; i++)
            {
                Rect card = new Rect(rect.x + i * (cardWidth + gap), rect.y, cardWidth, rect.height);
                bool isTotal = i == 0;
                Color bg = MD3Theme.SurfaceContainer;
                if (isTotal)
                {
                    bg = MD3Theme.Primary;
                    bg.a = 0.16f;
                }
                MD3Widgets.DrawRoundedRect(card, bg, 10f);
                DrawLabelVerticallyCentered(
                    new Rect(card.x + 12f, card.y + 4f, Mathf.Max(10f, card.width - 24f), 16f),
                    labels[i],
                    isTotal ? MD3Theme.Primary : MD3Theme.OnSurfaceVariant,
                    TextAnchor.MiddleLeft,
                    GameFont.Small);
                DrawLabelVerticallyCentered(
                    new Rect(card.x + 12f, card.y + 20f, Mathf.Max(10f, card.width - 24f), 26f),
                    values[i].ToString(),
                    isTotal ? MD3Theme.Primary : MD3Theme.OnSurface,
                    TextAnchor.MiddleLeft,
                    GameFont.Medium);
                if (isTotal)
                {
                    TooltipHandler.TipRegion(card, GetScanSummaryText());
                }
            }
        }

        private void DrawPolicyGrid(Rect viewRect)
        {
            float contentWidth = Mathf.Max(120f, viewRect.width - ScrollbarReserve);
            bool twoColumnTarget = contentWidth >= TwoColumnBreakpoint;
            if (UiAnim.IsRepaint)
            {
                float target = twoColumnTarget ? 1f : 0f;
                policyColumnsBlend = UiAnim.Toward01(policyColumnsBlend, target, LayoutMorphSpeed, UiAnim.Dt);
                if (Mathf.Abs(policyColumnsBlend - target) < 0.001f)
                {
                    policyColumnsBlend = target;
                }
            }

            List<PolicyCategoryPreview> categories = GetOrderedCategories();
            List<Rect> cardRects = ComputePolicyCardRects(categories, contentWidth, policyColumnsBlend, out float totalHeight);
            float maxScroll = Mathf.Max(0f, totalHeight - viewRect.height);
            policyScrollPosition.x = 0f;
            policyScrollPosition.y = Mathf.Clamp(policyScrollPosition.y, 0f, maxScroll);

            Rect contentRect = new Rect(0f, 0f, contentWidth, totalHeight);
            MD3Widgets.MD3BeginScrollView(viewRect, ref policyScrollPosition, contentRect);
            try
            {
                for (int i = 0; i < categories.Count && i < cardRects.Count; i++)
                {
                    DrawPolicyCategoryCard(cardRects[i], categories[i]);
                }
            }
            finally
            {
                MD3Widgets.MD3EndScrollView(viewRect, ref policyScrollPosition, totalHeight, 5101, 8f);
            }
        }

        private List<PolicyCategoryPreview> GetOrderedCategories()
        {
            List<PolicyCategoryPreview> list = new List<PolicyCategoryPreview>();
            if (scanResult == null)
            {
                return list;
            }
            foreach (PolicyCategory category in PolicyRegenerator.OrderedCategories)
            {
                PolicyCategoryPreview preview = scanResult.GetCategory(category);
                if (preview != null)
                {
                    list.Add(preview);
                }
            }
            return list;
        }

        private List<Rect> ComputePolicyCardRects(List<PolicyCategoryPreview> categories, float contentWidth, float blend, out float totalHeight)
        {
            List<Rect> result = new List<Rect>(categories.Count);
            if (categories.Count == 0)
            {
                totalHeight = 0f;
                return result;
            }

            if (blend <= 0.001f || blend >= 0.999f)
            {
                bool twoColumns = blend >= 0.999f;
                float columnWidth = twoColumns ? (contentWidth - GridGap) * 0.5f : contentWidth;
                float[] heights = new float[categories.Count];
                for (int i = 0; i < categories.Count; i++)
                {
                    float targetHeight = MeasurePolicyCategoryCardHeight(categories[i], columnWidth);
                    heights[i] = AnimatePolicyCardHeight(categories[i], targetHeight);
                }

                float y = 0f;
                if (!twoColumns)
                {
                    for (int i = 0; i < categories.Count; i++)
                    {
                        result.Add(new Rect(0f, y, columnWidth, heights[i]));
                        y += heights[i] + (i < categories.Count - 1 ? GridGap : 0f);
                    }
                }
                else
                {
                    for (int row = 0; row * 2 < categories.Count; row++)
                    {
                        int left = row * 2;
                        int right = left + 1;
                        float rowHeight = right < categories.Count ? Mathf.Max(heights[left], heights[right]) : heights[left];
                        result.Add(new Rect(0f, y, columnWidth, rowHeight));
                        if (right < categories.Count)
                        {
                            result.Add(new Rect(columnWidth + GridGap, y, columnWidth, rowHeight));
                        }
                        y += rowHeight + (row * 2 + 2 < categories.Count ? GridGap : 0f);
                    }
                }
                totalHeight = y;
                return result;
            }

            float[] singleHeights = new float[categories.Count];
            float[] singleY = new float[categories.Count];
            float singleTotal = 0f;
            for (int i = 0; i < categories.Count; i++)
            {
                singleHeights[i] = MeasurePolicyCategoryCardHeight(categories[i], contentWidth);
                singleY[i] = singleTotal;
                singleTotal += singleHeights[i] + (i < categories.Count - 1 ? GridGap : 0f);
            }

            float twoWidth = (contentWidth - GridGap) * 0.5f;
            float[] twoContentHeights = new float[categories.Count];
            for (int i = 0; i < categories.Count; i++)
            {
                twoContentHeights[i] = MeasurePolicyCategoryCardHeight(categories[i], twoWidth);
            }
            float[] twoHeights = new float[categories.Count];
            float[] twoY = new float[categories.Count];
            float twoTotal = 0f;
            for (int row = 0; row * 2 < categories.Count; row++)
            {
                int left = row * 2;
                int right = left + 1;
                float rowHeight = right < categories.Count
                    ? Mathf.Max(twoContentHeights[left], twoContentHeights[right])
                    : twoContentHeights[left];
                twoHeights[left] = rowHeight;
                twoY[left] = twoTotal;
                if (right < categories.Count)
                {
                    twoHeights[right] = rowHeight;
                    twoY[right] = twoTotal;
                }
                twoTotal += rowHeight + (row * 2 + 2 < categories.Count ? GridGap : 0f);
            }

            float maxBottom = 0f;
            for (int i = 0; i < categories.Count; i++)
            {
                float x = Mathf.Lerp(0f, (i % 2) * (twoWidth + GridGap), blend);
                float y = Mathf.Lerp(singleY[i], twoY[i], blend);
                float width = Mathf.Lerp(contentWidth, twoWidth, blend);
                float targetHeight = Mathf.Max(
                    Mathf.Lerp(singleHeights[i], twoHeights[i], blend),
                    MeasurePolicyCategoryCardHeight(categories[i], width));
                float height = AnimatePolicyCardHeight(categories[i], targetHeight);
                result.Add(new Rect(x, y, width, height));
                maxBottom = Mathf.Max(maxBottom, y + height);
            }
            totalHeight = maxBottom;
            return result;
        }

        private static float AnimatePolicyCardHeight(PolicyCategoryPreview preview, float targetHeight)
        {
            if (preview == null)
            {
                return targetHeight;
            }
            if (!preview.LayoutHeightInitialized)
            {
                preview.LayoutHeightAnim = targetHeight;
                preview.LayoutHeightInitialized = true;
            }
            else if (UiAnim.IsRepaint)
            {
                preview.LayoutHeightAnim = UiAnim.Toward(preview.LayoutHeightAnim, targetHeight, PolicyReflowSpeed, UiAnim.Dt);
                if (Mathf.Abs(preview.LayoutHeightAnim - targetHeight) < 0.05f)
                {
                    preview.LayoutHeightAnim = targetHeight;
                }
            }
            return preview.LayoutHeightAnim;
        }

        private float MeasurePolicyCategoryCardHeight(PolicyCategoryPreview preview, float cardWidth)
        {
            float innerWidth = Mathf.Max(40f, cardWidth - PolicyCardPadding * 2f);
            float y = PolicyCardPadding + PolicyCardHeaderHeight + 6f;
            if (!string.IsNullOrEmpty(preview.Error))
            {
                y += CalcWrappedHeight("MLQ.ScanError".Translate(preview.Error), Mathf.Max(20f, innerWidth - 8f)) + 8f;
            }
            else if (preview.Entries.Count == 0)
            {
                y += CalcWrappedHeight("MLQ.CategoryEmpty".Translate(), Mathf.Max(20f, innerWidth - 8f)) + 8f;
            }
            else
            {
                y += LayoutPolicyChips(preview, innerWidth, null);
            }
            return y + PolicyCardPadding;
        }

        private float LayoutPolicyChips(PolicyCategoryPreview preview, float innerWidth, List<Rect> output)
        {
            if (output != null)
            {
                output.Clear();
            }
            if (preview == null || preview.Entries.Count == 0)
            {
                return 0f;
            }
            float maxWidth = Mathf.Max(48f, innerWidth);
            float x = 0f;
            float y = 0f;
            for (int i = 0; i < preview.Entries.Count; i++)
            {
                PolicyPreviewEntry entry = preview.Entries[i];
                float labelWidth = GetEntryLabelWidth(entry.Label);
                float sourceWidth = GetEntrySourceWidth(entry.SourceLabel);
                float desired = EntryChipPadLeft + EntryChipBoxSize + EntryChipBoxGap + labelWidth
                    + EntrySourceGap + sourceWidth + EntryChipPadRight;
                float width = Mathf.Clamp(desired, EntryChipMinWidth, maxWidth);
                if (x > 0f && x + width > maxWidth)
                {
                    x = 0f;
                    y += EntryChipHeight + EntryChipGapY;
                }
                if (output != null)
                {
                    if (!entry.LayoutInitialized)
                    {
                        entry.LayoutX = x;
                        entry.LayoutY = y;
                        entry.LayoutWidth = width;
                        entry.LayoutHeight = EntryChipHeight;
                        entry.LayoutInitialized = true;
                    }
                    else if (UiAnim.IsRepaint)
                    {
                        entry.LayoutX = UiAnim.Toward(entry.LayoutX, x, PolicyReflowSpeed, UiAnim.Dt);
                        entry.LayoutY = UiAnim.Toward(entry.LayoutY, y, PolicyReflowSpeed, UiAnim.Dt);
                        entry.LayoutWidth = UiAnim.Toward(entry.LayoutWidth, width, PolicyReflowSpeed, UiAnim.Dt);
                        entry.LayoutHeight = UiAnim.Toward(entry.LayoutHeight, EntryChipHeight, PolicyReflowSpeed, UiAnim.Dt);
                        if (Mathf.Abs(entry.LayoutX - x) < 0.05f) entry.LayoutX = x;
                        if (Mathf.Abs(entry.LayoutY - y) < 0.05f) entry.LayoutY = y;
                        if (Mathf.Abs(entry.LayoutWidth - width) < 0.05f) entry.LayoutWidth = width;
                        if (Mathf.Abs(entry.LayoutHeight - EntryChipHeight) < 0.05f) entry.LayoutHeight = EntryChipHeight;
                    }
                    output.Add(new Rect(entry.LayoutX, entry.LayoutY, entry.LayoutWidth, entry.LayoutHeight));
                }
                x += width + EntryChipGapX;
            }
            return y + EntryChipHeight;
        }

        private float GetEntryLabelWidth(string label)
        {
            if (string.IsNullOrEmpty(label))
            {
                return 0f;
            }
            if (!labelWidthCache.TryGetValue(label, out float width))
            {
                GameFont oldFont = Text.Font;
                Text.Font = GameFont.Small;
                width = Text.CalcSize(label).x;
                Text.Font = oldFont;
                labelWidthCache[label] = width;
            }
            return width;
        }

        private float GetEntrySourceWidth(string source)
        {
            if (string.IsNullOrEmpty(source))
            {
                return 0f;
            }
            if (!sourceWidthCache.TryGetValue(source, out float width))
            {
                GameFont oldFont = Text.Font;
                Text.Font = GameFont.Tiny;
                width = Text.CalcSize(source).x;
                Text.Font = oldFont;
                sourceWidthCache[source] = width;
            }
            return width;
        }

        private void DrawPolicyCategoryCard(Rect card, PolicyCategoryPreview preview)
        {
            MD3Widgets.DrawCard(card, MD3Theme.SurfaceContainer, 12f);
            float innerX = card.x + PolicyCardPadding;
            float innerWidth = Mathf.Max(40f, card.width - PolicyCardPadding * 2f);
            Rect headerRect = new Rect(innerX, card.y + PolicyCardPadding, innerWidth, PolicyCardHeaderHeight);

            Color dotColor = MD3Theme.Primary;
            MD3Widgets.DrawRoundedRect(
                new Rect(headerRect.x, headerRect.y + (headerRect.height - 8f) * 0.5f, 8f, 8f),
                dotColor,
                4f);

            Rect noneRect = new Rect(
                headerRect.xMax - 56f,
                headerRect.y + (headerRect.height - 24f) * 0.5f,
                56f,
                24f);
            Rect allRect = new Rect(noneRect.x - 6f - 56f, noneRect.y, 56f, 24f);
            float labelX = headerRect.x + 16f;
            DrawLabelVerticallyCentered(
                new Rect(labelX, headerRect.y, Mathf.Max(20f, allRect.x - labelX - 8f), headerRect.height),
                "MLQ.CategoryHeader".Translate(PolicyRegenerator.CategoryName(preview.Category), preview.Entries.Count),
                MD3Theme.OnSurface,
                TextAnchor.MiddleLeft,
                GameFont.Medium);

            bool hasEntries = preview.Entries.Count > 0;
            int selectedInCategory = CountSelectedInCategory(preview);
            int miniIdBase = 6100 + (int)preview.Category * 2;
            if (DrawMiniButton(allRect, "MLQ.SelectAllShort".Translate(), hasEntries && selectedInCategory < preview.Entries.Count, miniIdBase))
            {
                SetCategorySelected(preview, true);
            }
            if (DrawMiniButton(noneRect, "MLQ.SelectNoneShort".Translate(), hasEntries && selectedInCategory > 0, miniIdBase + 1))
            {
                SetCategorySelected(preview, false);
            }

            float y = headerRect.yMax + 6f;
            if (!string.IsNullOrEmpty(preview.Error))
            {
                DrawWrappedText(innerX + 4f, y, innerWidth - 8f, "MLQ.ScanError".Translate(preview.Error), MD3Theme.Error, GameFont.Small);
            }
            else if (preview.Entries.Count == 0)
            {
                DrawWrappedText(innerX + 4f, y, innerWidth - 8f, "MLQ.CategoryEmpty".Translate(), MD3Theme.OnSurfaceVariant, GameFont.Small);
            }
            else
            {
                LayoutPolicyChips(preview, innerWidth, chipLayoutScratch);
                for (int i = 0; i < preview.Entries.Count && i < chipLayoutScratch.Count; i++)
                {
                    Rect local = chipLayoutScratch[i];
                    DrawPolicyEntryChip(
                        new Rect(innerX + local.x, y + local.y, local.width, local.height),
                        preview.Entries[i]);
                }
            }
        }

        private void DrawPolicyEntryChip(Rect chip, PolicyPreviewEntry entry)
        {
            bool hovered = Mouse.IsOver(chip);
            if (UiAnim.IsRepaint)
            {
                entry.SelectionAnim = UiAnim.Toward01(entry.SelectionAnim, entry.Selected ? 1f : 0f, 18f, UiAnim.Dt);
                entry.HoverAnim = UiAnim.Toward01(entry.HoverAnim, hovered ? 1f : 0f, 22f, UiAnim.Dt);
            }
            float selected = entry.SelectionAnim;
            float hover = entry.HoverAnim;

            MD3Widgets.DrawRoundedRect(chip, MD3Theme.SurfaceContainerHigh, EntryChipRadius);
            if (hover > 0.005f)
            {
                MD3Widgets.DrawRoundedRect(chip, UiAnim.WithAlphaMul(MD3Theme.HoverStateLayer, hover), EntryChipRadius);
            }
            if (selected > 0.005f)
            {
                Color selectedBg = MD3Theme.Primary;
                selectedBg.a = 0.16f * selected;
                MD3Widgets.DrawRoundedRect(chip, selectedBg, EntryChipRadius);
            }

            Rect box = new Rect(chip.x + EntryChipPadLeft, chip.center.y - EntryChipBoxSize * 0.5f, EntryChipBoxSize, EntryChipBoxSize);
            Color boxFill = Color.Lerp(MD3Theme.SurfaceContainer, MD3Theme.Primary, selected);
            Color boxOutline = Color.Lerp(MD3Theme.OnSurfaceVariant, MD3Theme.Primary, selected);
            MD3Widgets.DrawRoundedRectOutline(box, boxOutline, 4f, 1.5f, boxFill);

            if (selected > 0.01f)
            {
                float checkScale = Mathf.Lerp(0.65f, 1f, UiAnim.EaseOutCubic(selected));
                float checkSize = 14f * checkScale;
                Rect checkRect = new Rect(box.center.x - checkSize * 0.5f, box.center.y - checkSize * 0.5f, checkSize, checkSize);
                DrawGlyph(checkRect, PanelGlyphs.Check, UiAnim.WithAlphaMul(MD3Theme.OnPrimary, selected));
            }

            float contentX = box.xMax + EntryChipBoxGap;
            float available = Mathf.Max(0f, chip.xMax - EntryChipPadRight - contentX);
            float labelNatural = GetEntryLabelWidth(entry.Label);
            float sourceNatural = GetEntrySourceWidth(entry.SourceLabel);
            float labelWidth = labelNatural;
            float sourceWidth = sourceNatural;
            if (labelNatural + EntrySourceGap + sourceNatural > available)
            {
                float minLabel = Mathf.Min(labelNatural, Mathf.Max(36f, available * 0.45f));
                sourceWidth = Mathf.Min(sourceNatural, Mathf.Max(0f, available - minLabel - EntrySourceGap));
                labelWidth = Mathf.Max(0f, available - sourceWidth - EntrySourceGap);
            }

            Rect labelRect = new Rect(contentX, chip.y, Mathf.Max(0f, labelWidth), chip.height);
            DrawLabelEllipsized(labelRect, entry.Label, MD3Theme.OnSurface, TextAnchor.MiddleLeft, GameFont.Small);

            if (sourceWidth > 0.5f && !string.IsNullOrEmpty(entry.SourceLabel))
            {
                Color sourceColor = MD3Theme.OnSurfaceVariant;
                sourceColor.a = 0.68f;
                Rect sourceRect = new Rect(chip.xMax - EntryChipPadRight - sourceWidth, chip.y, sourceWidth, chip.height);
                DrawLabelEllipsized(sourceRect, entry.SourceLabel, sourceColor, TextAnchor.MiddleRight, GameFont.Tiny);
            }

            if (Widgets.ButtonInvisible(chip))
            {
                entry.Selected = !entry.Selected;
            }
        }

        private void DrawLabelEllipsized(Rect rect, string text, Color color, TextAnchor anchor, GameFont font)
        {
            if (rect.width <= 1f || string.IsNullOrEmpty(text))
            {
                return;
            }
            Color oldColor = GUI.color;
            GameFont oldFont = Text.Font;
            TextAnchor oldAnchor = Text.Anchor;
            bool oldWrap = Text.WordWrap;
            GUI.color = color;
            Text.Font = font;
            Text.Anchor = anchor;
            Text.WordWrap = false;
            Widgets.Label(rect, text.Truncate(rect.width));
            GUI.color = oldColor;
            Text.Font = oldFont;
            Text.Anchor = oldAnchor;
            Text.WordWrap = oldWrap;
        }

        private void DrawPolicyActionBar(Rect bar)
        {
            MD3Widgets.DrawRoundedRect(bar, MD3Theme.SurfaceContainer, 12f);
            const float pad = 10f;
            const float gap = 8f;
            float buttonHeight = 38f;
            float buttonY = bar.y + (bar.height - buttonHeight) * 0.5f;
            float allWidth = 142f;
            float selectedWidth = 172f;
            Rect allButton = new Rect(bar.xMax - pad - allWidth, buttonY, allWidth, buttonHeight);
            Rect selectedButton = new Rect(allButton.x - gap - selectedWidth, buttonY, selectedWidth, buttonHeight);
            Rect textRect = new Rect(bar.x + 14f, bar.y + 6f, Mathf.Max(40f, selectedButton.x - gap - bar.x - 26f), bar.height - 12f);

            int selected = CountSelectedEntries();
            int total = scanResult?.TotalCount ?? 0;
            bool canInsert = PolicyRegenerator.CanInsertNow();

            if (DrawButton(selectedButton, "MLQ.InsertSelected".Translate(), true, canInsert && selected > 0, 6201))
            {
                DoInsert(false);
            }
            if (DrawButton(allButton, "MLQ.InsertAll".Translate(), false, canInsert && total > 0, 6202))
            {
                DoInsert(true);
            }

            string selectedText = "MLQ.SelectedCount".Translate(selected, total);
            DrawLabelVerticallyCentered(
                new Rect(textRect.x, textRect.y, textRect.width, 18f),
                selectedText,
                MD3Theme.OnSurface,
                TextAnchor.MiddleLeft,
                GameFont.Small);

            string status = GetStatusText();
            if (!string.IsNullOrEmpty(status))
            {
                policyStatusTextAnim = status;
            }
            else if (string.IsNullOrEmpty(policyStatusTextAnim))
            {
                policyStatusVisibilityAnim = 0f;
            }
            if (!string.IsNullOrEmpty(policyStatusTextAnim))
            {
                bool hasStatus = !string.IsNullOrEmpty(status);
                if (UiAnim.IsRepaint)
                {
                    policyStatusVisibilityAnim = UiAnim.Toward01(policyStatusVisibilityAnim, hasStatus ? 1f : 0f, 16f, UiAnim.Dt);
                    if (Mathf.Abs(policyStatusVisibilityAnim - (hasStatus ? 1f : 0f)) < 0.001f)
                    {
                        policyStatusVisibilityAnim = hasStatus ? 1f : 0f;
                    }
                }
                if (hasStatus)
                {
                    Color targetColor = GetStatusColor();
                    if (!policyStatusColorInitialized)
                    {
                        policyStatusColor = targetColor;
                        policyStatusColorInitialized = true;
                    }
                    else if (UiAnim.IsRepaint)
                    {
                        policyStatusColor = UiAnim.TowardColor(policyStatusColor, targetColor, 18f, UiAnim.Dt);
                    }
                }
                if (policyStatusVisibilityAnim > 0.005f)
                {
                    Color oldColor = GUI.color;
                    GameFont oldFont = Text.Font;
                    TextAnchor oldAnchor = Text.Anchor;
                    bool oldWrap = Text.WordWrap;
                    GUI.color = UiAnim.WithAlphaMul(policyStatusColor, policyStatusVisibilityAnim);
                    Text.Font = GameFont.Small;
                    Text.Anchor = TextAnchor.UpperLeft;
                    Text.WordWrap = true;
                    Widgets.Label(new Rect(textRect.x, textRect.y + 19f, textRect.width, Mathf.Max(10f, textRect.height - 19f)), policyStatusTextAnim);
                    GUI.color = oldColor;
                    Text.Font = oldFont;
                    Text.Anchor = oldAnchor;
                    Text.WordWrap = oldWrap;
                }
                else if (!hasStatus)
                {
                    policyStatusTextAnim = string.Empty;
                }
            }
        }

        private void DrawStoragePage(Rect rect)
        {
            float y = rect.y;
            DrawPageTitle(new Rect(rect.x, y, rect.width, PageTitleHeight), "MLQ.StorageCardTitle".Translate());
            y += PageTitleHeight + 8f;
            y += DrawWrappedText(rect.x, y, rect.width, "MLQ.StorageCardDesc".Translate(), MD3Theme.OnSurfaceVariant, GameFont.Small) + 12f;
            Rect scrollRect = new Rect(rect.x, y, rect.width, Mathf.Max(0f, rect.yMax - y));
            if (scrollRect.height > 12f)
            {
                DrawStorageContent(scrollRect);
            }
        }

        private void DrawStorageContent(Rect viewRect)
        {
            float contentWidth = Mathf.Max(160f, viewRect.width - ScrollbarReserve);
            bool twoColumnTarget = contentWidth >= StorageTwoColumnBreakpoint;
            if (UiAnim.IsRepaint)
            {
                float target = twoColumnTarget ? 1f : 0f;
                storageColumnsBlend = UiAnim.Toward01(storageColumnsBlend, target, LayoutMorphSpeed, UiAnim.Dt);
                if (Mathf.Abs(storageColumnsBlend - target) < 0.001f)
                {
                    storageColumnsBlend = target;
                }
                storageEnabledAnim = UiAnim.Toward01(storageEnabledAnim, IsStorageResetEnabled() ? 1f : 0f, 16f, UiAnim.Dt);
            }

            float gap = GridGap;
            float mainSingleHeight = MeasureStorageMainCardHeight(contentWidth);
            float infoSingleHeight = MeasureStorageInfoCardHeight(contentWidth);
            Rect mainSingle = new Rect(0f, 0f, contentWidth, mainSingleHeight);
            Rect infoSingle = new Rect(0f, mainSingleHeight + gap, contentWidth, infoSingleHeight);

            float mainTwoWidth = Mathf.Round((contentWidth - gap) * 0.54f);
            float infoTwoWidth = contentWidth - gap - mainTwoWidth;
            float twoHeight = Mathf.Max(MeasureStorageMainCardHeight(mainTwoWidth), MeasureStorageInfoCardHeight(infoTwoWidth));
            Rect mainTwo = new Rect(0f, 0f, mainTwoWidth, twoHeight);
            Rect infoTwo = new Rect(mainTwoWidth + gap, 0f, infoTwoWidth, twoHeight);

            Rect mainRect = LerpRect(mainSingle, mainTwo, storageColumnsBlend);
            Rect infoRect = LerpRect(infoSingle, infoTwo, storageColumnsBlend);
            mainRect.height = Mathf.Max(mainRect.height, MeasureStorageMainCardHeight(mainRect.width));
            infoRect.height = Mathf.Max(infoRect.height, MeasureStorageInfoCardHeight(infoRect.width));
            float totalHeight = Mathf.Max(mainRect.yMax, infoRect.yMax);

            float maxScroll = Mathf.Max(0f, totalHeight - viewRect.height);
            storageScrollPosition.x = 0f;
            storageScrollPosition.y = Mathf.Clamp(storageScrollPosition.y, 0f, maxScroll);

            Rect contentRect = new Rect(0f, 0f, contentWidth, totalHeight);
            MD3Widgets.MD3BeginScrollView(viewRect, ref storageScrollPosition, contentRect);
            try
            {
                DrawStorageMainCard(mainRect);
                DrawStorageInfoCard(infoRect);
            }
            finally
            {
                MD3Widgets.MD3EndScrollView(viewRect, ref storageScrollPosition, totalHeight, 5102, 8f);
            }
        }

        private static Rect LerpRect(Rect from, Rect to, float t)
        {
            return new Rect(
                Mathf.Lerp(from.x, to.x, t),
                Mathf.Lerp(from.y, to.y, t),
                Mathf.Lerp(from.width, to.width, t),
                Mathf.Lerp(from.height, to.height, t));
        }

        private bool IsStorageResetEnabled()
        {
            return MoonLightQoLMod.Settings == null || MoonLightQoLMod.Settings.enableStorageResetGizmo;
        }

        private float MeasureStorageMainCardHeight(float cardWidth)
        {
            float innerWidth = cardWidth - StorageCardPadding * 2f;
            string state = (IsStorageResetEnabled() ? "MLQ.StorageStateOn" : "MLQ.StorageStateOff").Translate();
            float y = StorageCardPadding;
            y += 30f + 10f;
            y += 58f + 10f;
            y += CalcWrappedHeight(state, Mathf.Max(40f, innerWidth));
            return y + StorageCardPadding;
        }

        private float MeasureStorageInfoCardHeight(float cardWidth)
        {
            float innerWidth = cardWidth - StorageCardPadding * 2f;
            float y = StorageCardPadding;
            y += 30f + 8f;
            y += CalcWrappedHeight("MLQ.StorageInfoBody".Translate(), Mathf.Max(40f, innerWidth)) + 12f;
            y += MeasureStorageCommandPreviewHeight(innerWidth);
            return y + StorageCardPadding;
        }

        private float MeasureStorageCommandPreviewHeight(float boxWidth)
        {
            float textWidth = Mathf.Max(40f, boxWidth - 72f);
            return 12f + 20f + 4f + CalcWrappedHeight("MLQ.StorageResetCommandDesc".Translate(), textWidth) + 12f;
        }

        private void DrawStorageMainCard(Rect card)
        {
            MD3Widgets.DrawCard(card, MD3Theme.SurfaceContainer, 12f);
            float innerX = card.x + StorageCardPadding;
            float innerWidth = card.width - StorageCardPadding * 2f;
            float y = card.y + StorageCardPadding;

            Rect titleIconRect = new Rect(innerX, y + 3f, 24f, 24f);
            DrawGlyph(titleIconRect, PanelGlyphs.Storage, MD3Theme.Primary);
            DrawLabelVerticallyCentered(
                new Rect(innerX + 34f, y, Mathf.Max(40f, innerWidth - 34f), 30f),
                "MLQ.StorageControlTitle".Translate(),
                MD3Theme.OnSurface,
                TextAnchor.MiddleLeft,
                GameFont.Medium);
            y += 30f + 10f;

            Rect row = new Rect(innerX, y, innerWidth, 58f);
            MD3Widgets.DrawRoundedRect(row, MD3Theme.SurfaceContainerHigh, 10f);
            DrawLabelVerticallyCentered(
                new Rect(row.x + 14f, row.y, Mathf.Max(40f, row.width - 76f), row.height),
                "MLQ.EnableStorageResetGizmo".Translate(),
                MD3Theme.OnSurface,
                TextAnchor.MiddleLeft,
                GameFont.Small);

            bool enabled = IsStorageResetEnabled();
            Rect toggleRect = new Rect(row.xMax - 14f - 46f, row.y + (row.height - 32f) * 0.5f, 46f, 32f);
            bool newValue = MD3Widgets.MD3ToggleSwitch(toggleRect, enabled, 5201);
            if (newValue != enabled && MoonLightQoLMod.Settings != null)
            {
                MoonLightQoLMod.Settings.enableStorageResetGizmo = newValue;
                if (MoonLightQoLMod.Instance != null)
                {
                    MoonLightQoLMod.Instance.SaveSettings();
                }
                enabled = newValue;
            }
            y += 58f + 10f;

            string state = (enabled ? "MLQ.StorageStateOn" : "MLQ.StorageStateOff").Translate();
            Color stateColor = Color.Lerp(MD3Theme.OnSurfaceVariant, MD3Theme.Primary, storageEnabledAnim);
            DrawWrappedText(innerX, y, innerWidth, state, stateColor, GameFont.Small);
        }

        private void DrawStorageInfoCard(Rect card)
        {
            MD3Widgets.DrawCard(card, MD3Theme.SurfaceContainer, 12f);
            float innerX = card.x + StorageCardPadding;
            float innerWidth = card.width - StorageCardPadding * 2f;
            float y = card.y + StorageCardPadding;

            DrawLabelVerticallyCentered(
                new Rect(innerX, y, innerWidth, 30f),
                "MLQ.StorageInfoTitle".Translate(),
                MD3Theme.OnSurface,
                TextAnchor.MiddleLeft,
                GameFont.Medium);
            y += 30f + 8f;
            y += DrawWrappedText(innerX, y, innerWidth, "MLQ.StorageInfoBody".Translate(), MD3Theme.OnSurfaceVariant, GameFont.Small) + 12f;

            float previewHeight = MeasureStorageCommandPreviewHeight(innerWidth);
            Rect previewRect = new Rect(innerX, y, innerWidth, previewHeight);
            MD3Widgets.DrawRoundedRect(previewRect, MD3Theme.SurfaceContainerHigh, 10f);

            Rect iconRect = new Rect(previewRect.x + 12f, previewRect.y + 12f, 36f, 36f);
            Texture2D commandIcon = StorageResetUtility.CommandIcon;
            if (commandIcon != null)
            {
                Color oldColor = GUI.color;
                GUI.color = Color.white;
                GUI.DrawTexture(iconRect, commandIcon, ScaleMode.ScaleToFit, true);
                GUI.color = oldColor;
            }
            float textX = previewRect.x + 60f;
            float textWidth = Mathf.Max(40f, previewRect.width - 72f);
            DrawLabelVerticallyCentered(
                new Rect(textX, previewRect.y + 12f, textWidth, 20f),
                "MLQ.StorageResetCommandLabel".Translate(),
                MD3Theme.OnSurface,
                TextAnchor.MiddleLeft,
                GameFont.Small);
            DrawWrappedText(
                textX,
                previewRect.y + 36f,
                textWidth,
                "MLQ.StorageResetCommandDesc".Translate(),
                MD3Theme.OnSurfaceVariant,
                GameFont.Small);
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

        private string GetScanSummaryText()
        {
            if (scanResult == null)
            {
                return "MLQ.ScanSummaryPending".Translate();
            }
            int apparel = GetCategoryCount(PolicyCategory.Apparel);
            int food = GetCategoryCount(PolicyCategory.Food);
            int drug = GetCategoryCount(PolicyCategory.Drug);
            int reading = GetCategoryCount(PolicyCategory.Reading);
            return "MLQ.ScanSummary".Translate(scanResult.TotalCount, apparel, food, drug, reading);
        }

        private int GetCategoryCount(PolicyCategory category)
        {
            PolicyCategoryPreview preview = scanResult?.GetCategory(category);
            return preview?.Count ?? 0;
        }

        private string GetStatusText()
        {
            if (lastInsertResult != null)
            {
                int added = lastInsertResult.TotalAdded;
                int errors = lastInsertResult.Errors?.Count ?? 0;
                if (errors > 0)
                {
                    if (added > 0)
                    {
                        return "MLQ.InsertResult".Translate(
                                   added,
                                   GetAddedCount(PolicyCategory.Apparel),
                                   GetAddedCount(PolicyCategory.Food),
                                   GetAddedCount(PolicyCategory.Drug),
                                   GetAddedCount(PolicyCategory.Reading)).ToString()
                               + "\n" + "MLQ.InsertResultErrors".Translate(errors, lastInsertResult.Errors[0]).ToString();
                    }
                    return "MLQ.InsertFailed".Translate(errors, lastInsertResult.Errors[0]).ToString();
                }
                if (added > 0)
                {
                    return "MLQ.InsertResult".Translate(
                        added,
                        GetAddedCount(PolicyCategory.Apparel),
                        GetAddedCount(PolicyCategory.Food),
                        GetAddedCount(PolicyCategory.Drug),
                        GetAddedCount(PolicyCategory.Reading)).ToString();
                }
                return "MLQ.InsertEmptyResult".Translate();
            }

            if (!PolicyRegenerator.CanInsertNow())
            {
                return "MLQ.NoActiveSave".Translate();
            }
            if (scanResult == null || scanResult.TotalCount == 0)
            {
                return "MLQ.NoGeneratedPolicies".Translate();
            }
            if (CountSelectedEntries() == 0)
            {
                return "MLQ.NoSelectionHint".Translate();
            }
            return string.Empty;
        }

        private Color GetStatusColor()
        {
            if (lastInsertResult != null)
            {
                return lastInsertResult.Errors != null && lastInsertResult.Errors.Count > 0 ? MD3Theme.Error : MD3Theme.Primary;
            }
            if (!PolicyRegenerator.CanInsertNow())
            {
                return MD3Theme.Error;
            }
            return MD3Theme.OnSurfaceVariant;
        }

        private int GetAddedCount(PolicyCategory category)
        {
            if (lastInsertResult != null && lastInsertResult.AddedByCategory.TryGetValue(category, out int count))
            {
                return count;
            }
            return 0;
        }

        private int CountSelectedEntries()
        {
            int count = 0;
            if (scanResult == null)
            {
                return count;
            }
            foreach (PolicyCategoryPreview preview in scanResult.Categories)
            {
                count += CountSelectedInCategory(preview);
            }
            return count;
        }

        private int CountSelectedInCategory(PolicyCategoryPreview preview)
        {
            if (preview == null)
            {
                return 0;
            }
            int count = 0;
            for (int i = 0; i < preview.Entries.Count; i++)
            {
                if (preview.Entries[i].Selected)
                {
                    count++;
                }
            }
            return count;
        }

        private void SetAllSelected(bool selected)
        {
            if (scanResult == null)
            {
                return;
            }
            foreach (PolicyCategoryPreview preview in scanResult.Categories)
            {
                SetCategorySelected(preview, selected);
            }
        }

        private void SetCategorySelected(PolicyCategoryPreview preview, bool selected)
        {
            if (preview == null)
            {
                return;
            }
            for (int i = 0; i < preview.Entries.Count; i++)
            {
                preview.Entries[i].Selected = selected;
            }
        }

        private void DoInsert(bool insertAll)
        {
            PolicyInsertResult result = PolicyRegenerator.InsertSelected(scanResult, insertAll);
            lastInsertResult = result;
            if (result.TotalAdded > 0)
            {
                Messages.Message("MLQ.InsertMessage".Translate(result.TotalAdded).ToString(), MessageTypeDefOf.PositiveEvent, false);
            }
            else if (result.Errors != null && result.Errors.Count > 0)
            {
                Messages.Message("MLQ.InsertMessageFailed".Translate(result.Errors.Count, result.Errors[0]).ToString(), MessageTypeDefOf.RejectInput, false);
            }
        }
    }
}
