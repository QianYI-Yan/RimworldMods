using System.Collections.Generic;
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
            Storage
        }

        private const float ScrollbarReserve = 14f;
        private const float NavGap = 14f;
        private const float SidebarExpandedWidth = 216f;
        private const float SidebarCompactWidth = 76f;
        private const float SidebarExpandedBreakpoint = 960f;
        private const float TwoColumnBreakpoint = 760f;
        private const float PageTitleHeight = 36f;
        private const float MetricCardHeight = 52f;
        private const float PolicyCardPadding = 10f;
        private const float PolicyCardHeaderHeight = 30f;
        private const float EntryRowHeight = 28f;
        private const float GridGap = 10f;
        private const float BottomBarHeight = 68f;
        private const float StorageCardPadding = 18f;

        private PolicyScanResult scanResult;
        private PolicyInsertResult lastInsertResult;
        private Vector2 policyScrollPosition;
        private Vector2 storageScrollPosition;
        private PanelPage currentPage = PanelPage.Policies;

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
        }

        private void DrawPanelContent(Rect contentRect)
        {
            if (scanResult == null)
            {
                RescanPolicies();
            }

            bool expandedNav = contentRect.width >= SidebarExpandedBreakpoint;
            float navWidth = expandedNav ? SidebarExpandedWidth : SidebarCompactWidth;
            Rect navRect = new Rect(contentRect.x, contentRect.y, navWidth, contentRect.height);
            DrawNavigation(navRect, expandedNav);

            Rect mainRect = new Rect(
                navRect.xMax + NavGap,
                contentRect.y,
                Mathf.Max(0f, contentRect.xMax - navRect.xMax - NavGap),
                contentRect.height);
            if (mainRect.width > 80f && mainRect.height > 40f)
            {
                if (currentPage == PanelPage.Policies)
                {
                    DrawPoliciesPage(mainRect);
                }
                else
                {
                    DrawStoragePage(mainRect);
                }
            }

            GUI.color = Color.white;
            Text.Font = GameFont.Small;
            Text.Anchor = TextAnchor.UpperLeft;
            Text.WordWrap = true;
        }

        private void DrawNavigation(Rect rect, bool expanded)
        {
            MD3Widgets.DrawRoundedRect(rect, MD3Theme.SurfaceContainer, 14f);
            float y = rect.y + 14f;
            if (expanded)
            {
                DrawLabelVerticallyCentered(
                    new Rect(rect.x + 18f, y, rect.width - 36f, 20f),
                    "MLQ.NavSections".Translate(),
                    MD3Theme.OnSurfaceVariant,
                    TextAnchor.MiddleLeft,
                    GameFont.Small);
                y += 28f;
            }
            else
            {
                y += 4f;
            }

            string countBadge = scanResult != null ? scanResult.TotalCount.ToString() : null;
            DrawNavItem(rect, ref y, expanded, PanelPage.Policies, PanelGlyphs.Policy, "MLQ.NavPolicies", "MLQ.NavPoliciesShort", countBadge);
            y += 4f;
            DrawNavItem(rect, ref y, expanded, PanelPage.Storage, PanelGlyphs.Storage, "MLQ.NavStorage", "MLQ.NavStorageShort", null);
        }

        private void DrawNavItem(
            Rect navRect,
            ref float y,
            bool expanded,
            PanelPage page,
            Texture2D glyph,
            string expandedLabelKey,
            string compactLabelKey,
            string badge)
        {
            float itemHeight = expanded ? 52f : 68f;
            float itemWidth = expanded ? navRect.width - 16f : 60f;
            Rect itemRect = new Rect(
                expanded ? navRect.x + 8f : navRect.center.x - itemWidth * 0.5f,
                y,
                itemWidth,
                itemHeight);

            bool active = currentPage == page;
            if (active)
            {
                Color activeBg = MD3Theme.Primary;
                activeBg.a = 0.16f;
                MD3Widgets.DrawRoundedRect(itemRect, activeBg, expanded ? 26f : 16f);
            }
            else if (Mouse.IsOver(itemRect))
            {
                MD3Widgets.DrawRoundedRect(itemRect, MD3Theme.HoverStateLayer, expanded ? 26f : 16f);
            }

            Color iconColor = active ? MD3Theme.Primary : MD3Theme.OnSurfaceVariant;
            Color labelColor = active ? MD3Theme.Primary : MD3Theme.OnSurface;
            if (expanded)
            {
                DrawGlyph(new Rect(itemRect.x + 14f, itemRect.y + (itemRect.height - 24f) * 0.5f, 24f, 24f), glyph, iconColor);
                float badgeWidth = string.IsNullOrEmpty(badge) ? 0f : 36f;
                DrawLabelVerticallyCentered(
                    new Rect(itemRect.x + 48f, itemRect.y, Mathf.Max(20f, itemRect.width - 48f - badgeWidth - 8f), itemRect.height),
                    expandedLabelKey.Translate(),
                    labelColor,
                    TextAnchor.MiddleLeft,
                    GameFont.Small);
                if (!string.IsNullOrEmpty(badge))
                {
                    DrawLabelVerticallyCentered(
                        new Rect(itemRect.xMax - 10f - badgeWidth, itemRect.y, badgeWidth, itemRect.height),
                        badge,
                        MD3Theme.OnSurfaceVariant,
                        TextAnchor.MiddleRight,
                        GameFont.Small);
                }
            }
            else
            {
                DrawGlyph(new Rect(itemRect.center.x - 12f, itemRect.y + 12f, 24f, 24f), glyph, iconColor);
                DrawLabelVerticallyCentered(
                    new Rect(itemRect.x, itemRect.y + 38f, itemRect.width, 22f),
                    compactLabelKey.Translate(),
                    labelColor,
                    TextAnchor.MiddleCenter,
                    GameFont.Tiny);
            }

            TooltipHandler.TipRegion(itemRect, expandedLabelKey.Translate());
            if (Widgets.ButtonInvisible(itemRect) && currentPage != page)
            {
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
            if (DrawButton(new Rect(bx, y, 108f, PageTitleHeight), "MLQ.Refresh".Translate(), false, true))
            {
                RescanPolicies();
            }
            bx += 116f;
            if (DrawButton(new Rect(bx, y, 108f, PageTitleHeight), "MLQ.SelectAll".Translate(), false, total > 0 && selected < total))
            {
                SetAllSelected(true);
            }
            bx += 116f;
            DrawButton(new Rect(bx, y, 108f, PageTitleHeight), "MLQ.SelectNone".Translate(), false, selected > 0);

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
            int columnCount = contentWidth >= TwoColumnBreakpoint ? 2 : 1;
            float columnWidth = columnCount == 2 ? (contentWidth - GridGap) * 0.5f : contentWidth;
            List<PolicyCategoryPreview> categories = GetOrderedCategories();
            List<float> heights = new List<float>(categories.Count);
            for (int i = 0; i < categories.Count; i++)
            {
                heights.Add(MeasurePolicyCategoryCardHeight(categories[i], columnWidth));
            }

            float totalHeight = MeasurePolicyGridHeight(heights, columnCount);
            float maxScroll = Mathf.Max(0f, totalHeight - viewRect.height);
            policyScrollPosition.x = 0f;
            policyScrollPosition.y = Mathf.Clamp(policyScrollPosition.y, 0f, maxScroll);

            Rect contentRect = new Rect(0f, 0f, contentWidth, totalHeight);
            MD3Widgets.MD3BeginScrollView(viewRect, ref policyScrollPosition, contentRect);
            try
            {
                DrawPolicyGridContent(categories, heights, columnWidth, columnCount);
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

        private float MeasurePolicyGridHeight(List<float> heights, int columnCount)
        {
            if (heights.Count == 0)
            {
                return 0f;
            }
            float total = 0f;
            if (columnCount == 1)
            {
                for (int i = 0; i < heights.Count; i++)
                {
                    total += heights[i];
                    if (i < heights.Count - 1)
                    {
                        total += GridGap;
                    }
                }
                return total;
            }

            int rows = (heights.Count + 1) / 2;
            for (int row = 0; row < rows; row++)
            {
                int left = row * 2;
                int right = left + 1;
                float rowHeight = right < heights.Count ? Mathf.Max(heights[left], heights[right]) : heights[left];
                total += rowHeight;
                if (row < rows - 1)
                {
                    total += GridGap;
                }
            }
            return total;
        }

        private float MeasurePolicyCategoryCardHeight(PolicyCategoryPreview preview, float cardWidth)
        {
            float innerWidth = cardWidth - PolicyCardPadding * 2f;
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
                y += preview.Entries.Count * EntryRowHeight;
            }
            return y + PolicyCardPadding;
        }

        private void DrawPolicyGridContent(
            List<PolicyCategoryPreview> categories,
            List<float> heights,
            float columnWidth,
            int columnCount)
        {
            float y = 0f;
            if (columnCount == 1)
            {
                for (int i = 0; i < categories.Count; i++)
                {
                    DrawPolicyCategoryCard(new Rect(0f, y, columnWidth, heights[i]), categories[i]);
                    y += heights[i] + GridGap;
                }
                return;
            }

            for (int row = 0; row * 2 < categories.Count; row++)
            {
                int leftIndex = row * 2;
                int rightIndex = leftIndex + 1;
                float rowHeight = rightIndex < categories.Count
                    ? Mathf.Max(heights[leftIndex], heights[rightIndex])
                    : heights[leftIndex];
                DrawPolicyCategoryCard(new Rect(0f, y, columnWidth, rowHeight), categories[leftIndex]);
                if (rightIndex < categories.Count)
                {
                    DrawPolicyCategoryCard(new Rect(columnWidth + GridGap, y, columnWidth, rowHeight), categories[rightIndex]);
                }
                y += rowHeight + GridGap;
            }
        }

        private void DrawPolicyCategoryCard(Rect card, PolicyCategoryPreview preview)
        {
            MD3Widgets.DrawCard(card, MD3Theme.SurfaceContainer, 12f);
            float innerX = card.x + PolicyCardPadding;
            float innerWidth = card.width - PolicyCardPadding * 2f;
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
            if (DrawMiniButton(allRect, "MLQ.SelectAllShort".Translate(), hasEntries && selectedInCategory < preview.Entries.Count))
            {
                SetCategorySelected(preview, true);
            }
            DrawMiniButton(noneRect, "MLQ.SelectNoneShort".Translate(), hasEntries && selectedInCategory > 0);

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
                for (int i = 0; i < preview.Entries.Count; i++)
                {
                    DrawPolicyEntryRow(new Rect(innerX, y, innerWidth, EntryRowHeight), preview.Entries[i]);
                    y += EntryRowHeight;
                }
            }
        }

        private void DrawPolicyEntryRow(Rect row, PolicyPreviewEntry entry)
        {
            bool hover = Mouse.IsOver(row);
            if (entry.Selected)
            {
                Color selectedBg = MD3Theme.Primary;
                selectedBg.a = 0.12f;
                MD3Widgets.DrawRoundedRect(row, selectedBg, 8f);
            }
            if (hover)
            {
                MD3Widgets.DrawRoundedRect(row, MD3Theme.HoverStateLayer, 8f);
            }

            Rect box = new Rect(row.x + 8f, row.center.y - 9f, 18f, 18f);
            if (entry.Selected)
            {
                MD3Widgets.DrawRoundedRect(box, MD3Theme.Primary, 4f);
                DrawGlyph(new Rect(box.center.x - 7f, box.center.y - 7f, 14f, 14f), PanelGlyphs.Check, MD3Theme.OnPrimary);
            }
            else
            {
                MD3Widgets.DrawRoundedRectOutline(box, MD3Theme.OnSurfaceVariant, 4f, 1.5f, MD3Theme.SurfaceContainer);
            }

            Rect labelRect = new Rect(box.xMax + 9f, row.y, Mathf.Max(10f, row.xMax - box.xMax - 16f), row.height);
            DrawLabelVerticallyCentered(labelRect, entry.Label, MD3Theme.OnSurface, TextAnchor.MiddleLeft, GameFont.Small);

            if (Widgets.ButtonInvisible(row))
            {
                entry.Selected = !entry.Selected;
            }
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

            if (DrawButton(selectedButton, "MLQ.InsertSelected".Translate(), true, canInsert && selected > 0))
            {
                DoInsert(false);
            }
            if (DrawButton(allButton, "MLQ.InsertAll".Translate(), false, canInsert && total > 0))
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
                Color oldColor = GUI.color;
                GameFont oldFont = Text.Font;
                TextAnchor oldAnchor = Text.Anchor;
                bool oldWrap = Text.WordWrap;
                GUI.color = GetStatusColor();
                Text.Font = GameFont.Small;
                Text.Anchor = TextAnchor.UpperLeft;
                Text.WordWrap = true;
                Widgets.Label(new Rect(textRect.x, textRect.y + 19f, textRect.width, Mathf.Max(10f, textRect.height - 19f)), status);
                GUI.color = oldColor;
                Text.Font = oldFont;
                Text.Anchor = oldAnchor;
                Text.WordWrap = oldWrap;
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
            bool twoColumns = contentWidth >= 820f;
            float gap = GridGap;
            float mainWidth = twoColumns ? Mathf.Round((contentWidth - gap) * 0.54f) : contentWidth;
            float infoWidth = twoColumns ? contentWidth - gap - mainWidth : contentWidth;
            float mainHeight = MeasureStorageMainCardHeight(mainWidth);
            float infoHeight = MeasureStorageInfoCardHeight(infoWidth);
            float totalHeight = twoColumns ? Mathf.Max(mainHeight, infoHeight) : mainHeight + gap + infoHeight;
            float maxScroll = Mathf.Max(0f, totalHeight - viewRect.height);
            storageScrollPosition.x = 0f;
            storageScrollPosition.y = Mathf.Clamp(storageScrollPosition.y, 0f, maxScroll);

            Rect contentRect = new Rect(0f, 0f, contentWidth, totalHeight);
            MD3Widgets.MD3BeginScrollView(viewRect, ref storageScrollPosition, contentRect);
            try
            {
                if (twoColumns)
                {
                    DrawStorageMainCard(new Rect(0f, 0f, mainWidth, totalHeight));
                    DrawStorageInfoCard(new Rect(mainWidth + gap, 0f, infoWidth, totalHeight));
                }
                else
                {
                    DrawStorageMainCard(new Rect(0f, 0f, mainWidth, mainHeight));
                    DrawStorageInfoCard(new Rect(0f, mainHeight + gap, infoWidth, infoHeight));
                }
            }
            finally
            {
                MD3Widgets.MD3EndScrollView(viewRect, ref storageScrollPosition, totalHeight, 5102, 8f);
            }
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
            DrawWrappedText(innerX, y, innerWidth, state, enabled ? MD3Theme.Primary : MD3Theme.OnSurfaceVariant, GameFont.Small);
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

        private bool DrawButton(Rect rect, string label, bool emphasized, bool enabled)
        {
            if (!enabled)
            {
                MD3Widgets.DrawRoundedRect(rect, MD3Theme.SurfaceContainerHigh, 8f);
                DrawLabelVerticallyCentered(rect, label, MD3Theme.DisabledText, TextAnchor.MiddleCenter, GameFont.Small);
                return false;
            }
            return MD3Widgets.MD3Button(rect, label, emphasized);
        }

        private bool DrawMiniButton(Rect rect, string label, bool enabled)
        {
            if (!enabled)
            {
                MD3Widgets.DrawRoundedRect(rect, MD3Theme.SurfaceContainer, 6f);
                DrawLabelVerticallyCentered(rect, label, MD3Theme.DisabledText, TextAnchor.MiddleCenter, GameFont.Small);
                return false;
            }
            MD3Widgets.DrawRoundedRect(rect, MD3Theme.SurfaceContainer, 6f);
            if (Mouse.IsOver(rect))
            {
                MD3Widgets.DrawHoverState(rect, 6f);
            }
            DrawLabelVerticallyCentered(rect, label, MD3Theme.OnSurface, TextAnchor.MiddleCenter, GameFont.Small);
            return Widgets.ButtonInvisible(rect);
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
