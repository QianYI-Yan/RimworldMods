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
                Color labelColor = MD3Theme.OnSurfaceVariant;
                Color valueColor = MD3Theme.OnSurface;
                if (isTotal)
                {
                    if (MD3Theme.IsFluent)
                    {
                        bg = MD3Theme.SurfaceContainerHigh;
                        labelColor = MD3Theme.Primary;
                        valueColor = MD3Theme.Primary;
                    }
                    else
                    {
                        bg = MD3Theme.SecondaryContainer;
                        labelColor = MD3Theme.OnSecondaryContainer;
                        valueColor = MD3Theme.OnSecondaryContainer;
                    }
                }
                MD3Widgets.DrawSurfaceTile(card, bg, 10f);
                DrawLabelVerticallyCentered(
                    new Rect(card.x + 12f, card.y + 4f, Mathf.Max(10f, card.width - 24f), 16f),
                    labels[i],
                    labelColor,
                    TextAnchor.MiddleLeft,
                    GameFont.Small);
                DrawLabelVerticallyCentered(
                    new Rect(card.x + 12f, card.y + 20f, Mathf.Max(10f, card.width - 24f), 26f),
                    values[i].ToString(),
                    valueColor,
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
                policyScrollPosition.y = Mathf.Clamp(policyScrollPosition.y, 0f, maxScroll);
                float viewTop = policyScrollPosition.y;
                float viewBottom = viewTop + viewRect.height;
                for (int i = 0; i < categories.Count && i < cardRects.Count; i++)
                {
                    Rect card = cardRects[i];
                    if (card.yMax < viewTop - 4f || card.y > viewBottom + 4f)
                    {
                        continue;
                    }
                    DrawPolicyCategoryCard(card, categories[i], viewTop, viewBottom);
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

        private void DrawPolicyCategoryCard(Rect card, PolicyCategoryPreview preview, float viewTop, float viewBottom)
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
                    var chipRect = new Rect(innerX + local.x, y + local.y, local.width, local.height);
                    if (chipRect.yMax < viewTop - 1f || chipRect.y > viewBottom + 1f)
                    {
                        continue;
                    }
                    DrawPolicyEntryChip(chipRect, preview.Entries[i]);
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

            MD3Widgets.DrawSurfaceTile(chip, MD3Theme.SurfaceContainerHigh, EntryChipRadius);
            if (hover > 0.005f)
            {
                MD3Widgets.DrawRoundedRect(chip, UiAnim.WithAlphaMul(MD3Theme.HoverStateLayer, hover), EntryChipRadius);
            }
            if (selected > 0.005f)
            {
                Color selectedBg = MD3Theme.IsFluent ? MD3Theme.ControlFill : MD3Theme.SecondaryContainer;
                selectedBg.a *= selected;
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
            if (labelRect.width > 1f && !string.IsNullOrEmpty(entry.Label))
            {
                string truncatedLabel = GetCachedTruncatedText(
                    entry.Label,
                    labelRect.width,
                    GameFont.Small,
                    ref entry.LabelTruncated,
                    ref entry.LabelTruncatedWidth);
                MD3Text.DrawLabel(labelRect, truncatedLabel, MD3Theme.OnSurface, TextAnchor.MiddleLeft, GameFont.Small);
            }

            if (sourceWidth > 0.5f && !string.IsNullOrEmpty(entry.SourceLabel))
            {
                Color sourceColor = MD3Theme.OnSurfaceVariant;
                sourceColor.a = 0.68f;
                Rect sourceRect = new Rect(chip.xMax - EntryChipPadRight - sourceWidth, chip.y, sourceWidth, chip.height);
                if (sourceRect.width > 1f)
                {
                    string truncatedSource = GetCachedTruncatedText(
                        entry.SourceLabel,
                        sourceRect.width,
                        GameFont.Tiny,
                        ref entry.SourceLabelTruncated,
                        ref entry.SourceLabelTruncatedWidth);
                    MD3Text.DrawLabel(sourceRect, truncatedSource, sourceColor, TextAnchor.MiddleRight, GameFont.Tiny);
                }
            }

            if (Widgets.ButtonInvisible(chip))
            {
                entry.Selected = !entry.Selected;
            }
        }

        private static string GetCachedTruncatedText(
            string text,
            float width,
            GameFont font,
            ref string cachedText,
            ref int cachedWidth)
        {
            int widthBucket = Mathf.Max(1, Mathf.FloorToInt(width));
            if (cachedText == null || cachedWidth != widthBucket)
            {
                GameFont oldFont = Text.Font;
                Text.Font = font;
                cachedText = text.Truncate(widthBucket);
                Text.Font = oldFont;
                cachedWidth = widthBucket;
            }
            return cachedText;
        }

        private void DrawPolicyActionBar(Rect bar)
        {
            MD3Widgets.DrawSurfaceTile(bar, MD3Theme.SurfaceContainer, 12f);
            const float pad = 10f;
            const float gap = 8f;
            float buttonHeight = 38f;
            float buttonY = bar.y + (bar.height - buttonHeight) * 0.5f;
            float allWidth = 142f;
            float selectedWidth = 172f;
            Rect allButton = new Rect(bar.xMax - pad - allWidth, buttonY, allWidth, buttonHeight);
            Rect selectedButton = new Rect(allButton.x - gap - selectedWidth, buttonY, selectedWidth, buttonHeight);

            bool compactSnapshotButtons = bar.width < 860f;
            float autoWidth = compactSnapshotButtons ? 108f : 136f;
            float importWidth = compactSnapshotButtons ? 86f : 108f;
            Rect autoButton = new Rect(bar.x + 14f, buttonY, autoWidth, buttonHeight);
            Rect importButton = new Rect(autoButton.xMax + 8f, buttonY, importWidth, buttonHeight);
            string autoLabel = (compactSnapshotButtons ? "MLQ.SnapshotAutoShort" : "MLQ.SnapshotAuto").Translate();
            string importLabel = (compactSnapshotButtons ? "MLQ.SnapshotImportShort" : "MLQ.SnapshotImport").Translate();
            bool canAuto = PolicySnapshotWorkflow.CanAutoCaptureNow();
            if (DrawButton(autoButton, autoLabel, false, canAuto, 6203))
            {
                OnSnapshotAutoClicked();
            }
            TooltipHandler.TipRegion(autoButton, "MLQ.SnapshotAutoTip".Translate());
            if (DrawButton(importButton, importLabel, false, PolicyRegenerator.CanInsertNow(), 6204))
            {
                OnSnapshotImportClicked();
            }
            TooltipHandler.TipRegion(importButton, "MLQ.SnapshotImportTip".Translate(GenFilePaths.ConfigFolderPath));

            Rect textRect = new Rect(importButton.xMax + 10f, bar.y + 6f, Mathf.Max(40f, selectedButton.x - gap - importButton.xMax - 14f), bar.height - 12f);

            int selected = CountSelectedEntries();
            int total = scanResult?.TotalCount ?? 0;
            bool canInsert = PolicyRegenerator.CanInsertNow();

            if (DrawButton(selectedButton, "MLQ.InsertSelected".Translate(), true, canInsert && selected > 0, 6201))
            {
                DoInsert(false);
            }
            if (DrawButton(allButton, "MLQ.InsertAll".Translate(), false, canInsert && total > 0, 6202))
            {
                OnInsertAllClicked();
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
            if (!string.IsNullOrEmpty(policySnapshotStatusText))
            {
                return policySnapshotStatusText;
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
            if (!string.IsNullOrEmpty(policySnapshotStatusText))
            {
                return policySnapshotStatusError ? MD3Theme.Error : MD3Theme.Primary;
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

        private void OnInsertAllClicked()
        {
            int total = scanResult?.TotalCount ?? 0;
            Find.WindowStack.Add(new Dialog_MD3Confirm(
                "MLQ.InsertAllConfirmTitle".Translate(),
                "MLQ.InsertAllConfirmText".Translate(total).ToString(),
                "MLQ.DialogConfirm".Translate(),
                "MLQ.DialogCancel".Translate(),
                () => DoInsert(true)));
        }

        private void DoInsert(bool insertAll)
        {
            PolicyInsertResult result = PolicyRegenerator.InsertSelected(scanResult, insertAll);
            lastInsertResult = result;
            policySnapshotStatusText = string.Empty;
            policySnapshotStatusError = false;
            if (result.TotalAdded > 0)
            {
                Messages.Message("MLQ.InsertMessage".Translate(result.TotalAdded).ToString(), MessageTypeDefOf.PositiveEvent, false);
            }
            else if (result.Errors != null && result.Errors.Count > 0)
            {
                Messages.Message("MLQ.InsertMessageFailed".Translate(result.Errors.Count, result.Errors[0]).ToString(), MessageTypeDefOf.RejectInput, false);
            }
        }

        private void OnSnapshotAutoClicked()
        {
            if (!PolicySnapshotWorkflow.CanStartAutoCapture(out string reason))
            {
                SetPolicySnapshotStatus(reason, true);
                return;
            }
            string target = PolicySnapshotWorkflow.LastKnownSaveFileName;
            Find.WindowStack.Add(new Dialog_MD3Confirm(
                "MLQ.SnapshotAutoConfirmTitle".Translate(),
                "MLQ.SnapshotAutoConfirmText".Translate(target).ToString(),
                "MLQ.DialogConfirm".Translate(),
                "MLQ.DialogCancel".Translate(),
                () =>
                {
                    if (!PolicySnapshotWorkflow.BeginAutoCapture())
                    {
                        Messages.Message("MLQ.SnapshotAutoFailed".Translate(), MessageTypeDefOf.RejectInput, false);
                    }
                }));
        }

        private void OnSnapshotImportClicked()
        {
            if (!PolicyRegenerator.CanInsertNow())
            {
                SetPolicySnapshotStatus("MLQ.NoActiveSave".Translate(), true);
                return;
            }
            if (!PolicyRegenerator.PreviewNewGameSnapshotMerge(out PolicySnapshotMergeResult diff, out PolicySnapshotInfo info))
            {
                if (!PolicyRegenerator.TryGetNewGameSnapshotInfo(out _))
                {
                    SetPolicySnapshotStatus("MLQ.SnapshotImportMissing".Translate(), true);
                }
                else
                {
                    SetPolicySnapshotStatus("MLQ.SnapshotImportFailed".Translate(), true);
                }
                return;
            }
            if (diff.AddedCount <= 0)
            {
                string noDiff = "MLQ.SnapshotNoDifference".Translate(diff.SnapshotTotal);
                SetPolicySnapshotStatus(noDiff, false);
                Messages.Message(noDiff, MessageTypeDefOf.NeutralEvent, false);
                return;
            }
            string currentScenario = Current.Game?.Scenario?.name ?? string.Empty;
            string warning = string.Empty;
            if (!PolicySnapshotWorkflow.ScenarioNamesMatch(info.ScenarioName, currentScenario))
            {
                warning = "\n" + "MLQ.SnapshotScenarioWarning".Translate(
                    PolicySnapshotWorkflow.FormatScenarioName(info.ScenarioName),
                    PolicySnapshotWorkflow.FormatScenarioName(currentScenario)).ToString();
            }
            string confirmText = "MLQ.SnapshotMergeConfirmText".Translate(
                diff.SnapshotTotal,
                diff.SkippedCount,
                diff.AddedCount).ToString() + warning;
            Find.WindowStack.Add(new Dialog_MD3Confirm(
                "MLQ.SnapshotMergeConfirmTitle".Translate(),
                confirmText,
                "MLQ.DialogConfirm".Translate(),
                "MLQ.DialogCancel".Translate(),
                ApplyImportedSnapshotFromPanel));
        }

        private void ApplyImportedSnapshotFromPanel()
        {
            if (!PolicySnapshotWorkflow.ApplyCachedSnapshot(out PolicySnapshotMergeResult result, out string error))
            {
                SetPolicySnapshotStatus(error, true);
                return;
            }
            RescanPolicies();
            if (result.AddedCount > 0)
            {
                string status = "MLQ.SnapshotMergeResult".Translate(result.AddedCount, result.SkippedCount);
                SetPolicySnapshotStatus(status, false);
                Messages.Message(status, MessageTypeDefOf.PositiveEvent, false);
            }
            else
            {
                string status = "MLQ.SnapshotNoDifference".Translate(result.SnapshotTotal);
                SetPolicySnapshotStatus(status, false);
                Messages.Message(status, MessageTypeDefOf.NeutralEvent, false);
            }
        }

        private void SetPolicySnapshotStatus(string text, bool error)
        {
            lastInsertResult = null;
            policySnapshotStatusText = text ?? string.Empty;
            policySnapshotStatusError = error;
        }
    }
}
