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
        private void DrawPoliciesPage(Rect rect)
        {
            int total = scanResult?.TotalCount ?? 0;
            int selected = CountSelectedEntries();
            float y = rect.y;

            const float toolbarTotalWidth = 3f * 108f + 2f * 8f;
            float titleWidth = Mathf.Max(120f, rect.width - toolbarTotalWidth - 16f);
            DrawPageTitleWithInfo(new Rect(rect.x, y, titleWidth, PageTitleHeight), "MLQ.PolicyCardTitle", "MLQ.PoliciesDetailTip");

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

            y += PageTitleHeight + 4f;
            y += UiText.DrawWrappedCaption(rect.x, y, rect.width, "MLQ.PolicyCardDesc".Translate()) + 8f;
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

            if (!metricValuesInitialized)
            {
                metricValuesInitialized = true;
                for (int i = 0; i < 5; i++)
                {
                    lastMetricValues[i] = values[i];
                    UiAnim.SetFloat(6610 + i, 1f);
                }
            }
            else
            {
                for (int i = 0; i < 5; i++)
                {
                    if (values[i] != lastMetricValues[i])
                    {
                        lastMetricValues[i] = values[i];
                        UiAnim.SetFloat(6610 + i, 0f);
                    }
                }
            }

            float gap = 8f;
            float cardWidth = Mathf.Max(40f, (rect.width - gap * 4f) / 5f);
            for (int i = 0; i < 5; i++)
            {
                Rect card = new Rect(rect.x + i * (cardWidth + gap), rect.y, cardWidth, rect.height);
                bool isTotal = i == 0;
                UiWidgets.DrawMetricCard(card, isTotal);
                bool hovered = Mouse.IsOver(card);
                float hover = UiAnim.State(6020 + i * 4, hovered, 22f);
                float pressed = UiAnim.State(6021 + i * 4, hovered && Input.GetMouseButton(0), 30f);
                if (hover > 0.005f || pressed > 0.005f)
                {
                    UiWidgets.DrawInteractiveHover(card, UiTheme.CardCornerRadius, hover, pressed);
                }
                Color labelColor = UiWidgets.MetricLabelColor(isTotal);
                Color valueColor = UiWidgets.MetricValueColor(isTotal);
                float animatedValue = UiAnim.Float(6600 + i, values[i], 14f);
                float pulseIn = UiAnim.Float(6610 + i, 1f, 9f);
                float pulseGlow = 1f - UiAnim.EaseOutCubic(pulseIn);
                if (pulseGlow > 0.005f)
                {
                    valueColor = Color.Lerp(valueColor, UiTheme.Primary, pulseGlow * 0.65f);
                }
                if (hover > 0.005f)
                {
                    valueColor = Color.Lerp(valueColor, UiTheme.OnSurface, hover * 0.12f);
                }
                DrawLabelVerticallyCentered(
                    new Rect(card.x + 12f, card.y + 4f, Mathf.Max(10f, card.width - 24f), 16f),
                    labels[i],
                    labelColor,
                    TextAnchor.MiddleLeft,
                    GameFont.Small);
                DrawLabelVerticallyCentered(
                    new Rect(card.x + 12f, card.y + 20f, Mathf.Max(10f, card.width - 24f), 26f),
                    Mathf.Max(0, Mathf.RoundToInt(animatedValue)).ToString(),
                    valueColor,
                    TextAnchor.MiddleLeft,
                    GameFont.Medium);
                if (isTotal)
                {
                    UiTooltip.Register(card, GetScanSummaryText());
                }
            }
        }

        private void DrawPolicyGrid(Rect viewRect)
        {
            float contentWidth = Mathf.Max(120f, viewRect.width - ScrollbarReserve);
            bool twoColumnTarget = contentWidth >= TwoColumnBreakpoint;
            float policyColumnsBlend = UiAnim.Float(6000, twoColumnTarget ? 1f : 0f, LayoutMorphSpeed);

            List<PolicyCategoryPreview> categories = GetOrderedCategories();
            List<Rect> cardRects = ComputePolicyCardRects(categories, contentWidth, policyColumnsBlend, out float totalHeight);
            float maxScroll = Mathf.Max(0f, totalHeight - viewRect.height);
            policyScrollPosition.x = 0f;
            policyScrollPosition.y = Mathf.Clamp(policyScrollPosition.y, 0f, maxScroll);

            Rect contentRect = new Rect(0f, 0f, contentWidth, totalHeight);
            UiWidgets.BeginScrollView(viewRect, ref policyScrollPosition, contentRect, 5101);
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
                UiWidgets.EndScrollView(viewRect, ref policyScrollPosition, totalHeight, 5101, 8f);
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

        private static int PolicyCategorySlot(PolicyCategory category)
        {
            switch (category)
            {
                case PolicyCategory.Apparel: return 0;
                case PolicyCategory.Food: return 1;
                case PolicyCategory.Drug: return 2;
                case PolicyCategory.Reading: return 3;
                default: return 4;
            }
        }

        private static int PolicyCardHeightAnimId(PolicyCategory category)
        {
            return 3000000 + PolicyCategorySlot(category);
        }

        private static int PolicyChipLayoutAnimId(PolicyCategory category, int index, int offset)
        {
            return 3100000 + PolicyCategorySlot(category) * 100000 + index * 4 + offset;
        }

        private static int PolicyEntryStateAnimId(PolicyCategory category, int index)
        {
            return 3500000 + PolicyCategorySlot(category) * 100000 + index * 2;
        }

        private static float AnimatePolicyCardHeight(PolicyCategoryPreview preview, float targetHeight)
        {
            if (preview == null)
            {
                return targetHeight;
            }
            return UiAnim.Float(PolicyCardHeightAnimId(preview.Category), targetHeight, PolicyReflowSpeed);
        }

        private float MeasurePolicyCategoryCardHeight(PolicyCategoryPreview preview, float cardWidth)
        {
            float innerWidth = Mathf.Max(40f, cardWidth - PolicyCardPadding * 2f);
            float y = PolicyCardPadding + PolicyCardHeaderHeight + 6f;
            if (!string.IsNullOrEmpty(preview.Error))
            {
                y += UiText.CalcCaptionHeight("MLQ.ScanError".Translate(preview.Error), Mathf.Max(20f, innerWidth - 8f)) + 8f;
            }
            else if (preview.Entries.Count == 0)
            {
                y += UiText.CalcCaptionHeight("MLQ.CategoryEmpty".Translate(), Mathf.Max(20f, innerWidth - 8f)) + 8f;
            }
            else
            {
                y += LayoutPolicyChips(preview, innerWidth, null, null);
            }
            return y + PolicyCardPadding;
        }

        private float LayoutPolicyChips(PolicyCategoryPreview preview, float innerWidth, List<Rect> output, List<Rect> targetOutput)
        {
            if (output != null)
            {
                output.Clear();
            }
            if (targetOutput != null)
            {
                targetOutput.Clear();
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
                targetOutput?.Add(new Rect(x, y, width, EntryChipHeight));
                if (output != null)
                {
                    int layoutId = PolicyChipLayoutAnimId(preview.Category, entry.Index, 0);
                    float layoutX = UiAnim.Float(layoutId, x, PolicyReflowSpeed);
                    float layoutY = UiAnim.Float(layoutId + 1, y, PolicyReflowSpeed);
                    float layoutWidth = UiAnim.Float(layoutId + 2, width, PolicyReflowSpeed);
                    float layoutHeight = UiAnim.Float(layoutId + 3, EntryChipHeight, PolicyReflowSpeed);
                    output.Add(new Rect(layoutX, layoutY, layoutWidth, layoutHeight));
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
            UiWidgets.DrawCard(card, UiTheme.SurfaceContainer, 12f);
            int slot = PolicyCategorySlot(preview.Category);
            float cardPulseIn = UiAnim.Float(6620 + slot, 1f, 8f);
            float cardPulse = 1f - UiAnim.EaseOutCubic(cardPulseIn);
            if (cardPulse > 0.005f)
            {
                UiWidgets.DrawRoundedRect(
                    card,
                    UiAnim.WithAlphaMul(UiTheme.Primary, 0.10f * cardPulse),
                    12f);
            }
            float innerX = card.x + PolicyCardPadding;
            float innerWidth = Mathf.Max(40f, card.width - PolicyCardPadding * 2f);
            Rect headerRect = new Rect(innerX, card.y + PolicyCardPadding, innerWidth, PolicyCardHeaderHeight);

            Color dotColor = UiTheme.Primary;
            UiWidgets.DrawRoundedRect(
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
            UiText.DrawSectionTitle(
                new Rect(labelX, headerRect.y, Mathf.Max(20f, allRect.x - labelX - 8f), headerRect.height),
                "MLQ.CategoryHeader".Translate(PolicyRegenerator.CategoryName(preview.Category), preview.Entries.Count));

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
                string errorText = "MLQ.ScanError".Translate(preview.Error);
                float errorHeight = UiText.CalcCaptionHeight(errorText, Mathf.Max(20f, innerWidth - 8f));
                UiText.DrawLabel(new Rect(innerX + 4f, y, innerWidth - 8f, errorHeight), errorText, UiTheme.Error, TextAnchor.UpperLeft, GameFont.Tiny, wrap: true);
            }
            else if (preview.Entries.Count == 0)
            {
                float emptyHeight = UiText.CalcCaptionHeight("MLQ.CategoryEmpty".Translate(), Mathf.Max(20f, innerWidth - 8f));
                UiText.DrawWrappedCaption(new Rect(innerX + 4f, y, innerWidth - 8f, emptyHeight), "MLQ.CategoryEmpty".Translate());
            }
            else
            {
                LayoutPolicyChips(preview, innerWidth, chipLayoutScratch, chipTargetLayoutScratch);
                for (int i = 0; i < preview.Entries.Count && i < chipLayoutScratch.Count; i++)
                {
                    Rect local = chipLayoutScratch[i];
                    float targetWidth = i < chipTargetLayoutScratch.Count ? chipTargetLayoutScratch[i].width : local.width;
                    var chipRect = new Rect(innerX + local.x, y + local.y, local.width, local.height);
                    if (chipRect.yMax < viewTop - 1f || chipRect.y > viewBottom + 1f)
                    {
                        continue;
                    }
                    DrawPolicyEntryChip(chipRect, preview.Entries[i], targetWidth);
                }
            }
        }

        private void DrawPolicyEntryChip(Rect chip, PolicyPreviewEntry entry, float layoutWidth)
        {
            bool hovered = Mouse.IsOver(chip);
            int stateAnimId = PolicyEntryStateAnimId(entry.Category, entry.Index);
            float selected = UiAnim.State(stateAnimId, entry.Selected, 18f);
            float hover = UiAnim.State(stateAnimId + 1, hovered, 22f);
            float pressed = UiAnim.State(stateAnimId + 2, hovered && Input.GetMouseButton(0), 32f);

            float chipRadius = Mathf.Min(EntryChipRadius, UiTheme.CardCornerRadius);
            UiWidgets.DrawSurfaceTile(chip, UiTheme.SurfaceContainerHigh, chipRadius);
            if (hover > 0.005f)
            {
                UiWidgets.DrawRoundedRect(chip, UiAnim.WithAlphaMul(UiTheme.HoverStateLayer, hover), chipRadius);
            }
            if (pressed > 0.005f)
            {
                UiWidgets.DrawRoundedRect(chip, UiAnim.WithAlphaMul(UiTheme.PressedStateLayer, pressed), chipRadius);
            }
            if (selected > 0.005f)
            {
                Color selectedBg = UiTheme.SelectionFill;
                selectedBg.a *= selected;
                UiWidgets.DrawRoundedRect(chip, selectedBg, chipRadius);
            }

            // 文本始终按最终目标宽度截断（缓存键稳定），过渡期间用 chip 容器裁切，避免逐帧改变截断宽度导致文字闪烁。
            float stableWidth = Mathf.Max(1f, layoutWidth);
            bool needsClip = Mathf.Abs(chip.width - stableWidth) > 0.5f;
            Rect contentChip = needsClip ? new Rect(0f, 0f, chip.width, chip.height) : chip;
            if (needsClip)
            {
                GUI.BeginGroup(chip);
                try
                {
                    DrawPolicyEntryChipContent(contentChip, stableWidth, entry, selected);
                }
                finally
                {
                    GUI.EndGroup();
                }
            }
            else
            {
                DrawPolicyEntryChipContent(contentChip, stableWidth, entry, selected);
            }

            if (Widgets.ButtonInvisible(chip))
            {
                entry.Selected = !entry.Selected;
            }
        }

        private void DrawPolicyEntryChipContent(Rect chip, float layoutWidth, PolicyPreviewEntry entry, float selected)
        {
            Rect box = new Rect(chip.x + EntryChipPadLeft, chip.center.y - EntryChipBoxSize * 0.5f, EntryChipBoxSize, EntryChipBoxSize);
            Color boxFill = Color.Lerp(UiTheme.SurfaceContainer, UiTheme.Primary, selected);
            Color boxOutline = Color.Lerp(UiTheme.OnSurfaceVariant, UiTheme.Primary, selected);
            UiWidgets.DrawRoundedRectOutline(box, boxOutline, Mathf.Min(4f, UiTheme.ControlCornerRadius), 1.5f, boxFill);

            if (selected > 0.01f)
            {
                float checkScale = Mathf.Lerp(0.65f, 1f, UiAnim.EaseOutCubic(selected));
                float checkSize = 14f * checkScale;
                Rect checkRect = new Rect(box.center.x - checkSize * 0.5f, box.center.y - checkSize * 0.5f, checkSize, checkSize);
                DrawGlyph(checkRect, PanelGlyphs.Check, UiAnim.WithAlphaMul(UiTheme.OnPrimary, selected));
            }

            float contentX = box.xMax + EntryChipBoxGap;
            float available = Mathf.Max(0f, chip.x + layoutWidth - EntryChipPadRight - contentX);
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
                UiText.DrawLabel(labelRect, truncatedLabel, UiTheme.OnSurface, TextAnchor.MiddleLeft, GameFont.Small);
            }

            if (sourceWidth > 0.5f && !string.IsNullOrEmpty(entry.SourceLabel))
            {
                Color sourceColor = UiTheme.OnSurfaceVariant;
                sourceColor.a = 0.68f;
                Rect sourceRect = new Rect(chip.x + layoutWidth - EntryChipPadRight - sourceWidth, chip.y, sourceWidth, chip.height);
                if (sourceRect.width > 1f)
                {
                    string truncatedSource = GetCachedTruncatedText(
                        entry.SourceLabel,
                        sourceRect.width,
                        GameFont.Tiny,
                        ref entry.SourceLabelTruncated,
                        ref entry.SourceLabelTruncatedWidth);
                    UiText.DrawLabel(sourceRect, truncatedSource, sourceColor, TextAnchor.MiddleRight, GameFont.Tiny);
                }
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
            UiWidgets.DrawSurfaceTile(bar, UiTheme.SurfaceContainer, 12f);
            const float pad = 16f;
            const float gap = 8f;
            float buttonHeight = 38f;
            float buttonY = bar.y + (bar.height - buttonHeight) * 0.5f;
            float allWidth = 142f;
            float selectedWidth = 172f;
            Rect allButton = new Rect(bar.xMax - pad - allWidth, buttonY, allWidth, buttonHeight);
            Rect selectedButton = new Rect(allButton.x - gap - selectedWidth, buttonY, selectedWidth, buttonHeight);

            bool compactSnapshotTarget = bar.width < 860f;
            float compactSnapshotT = UiAnim.Float(6630, compactSnapshotTarget ? 1f : 0f, 14f);
            float autoWidth = Mathf.Lerp(136f, 108f, compactSnapshotT);
            float importWidth = Mathf.Lerp(108f, 86f, compactSnapshotT);
            Rect autoButton = new Rect(bar.x + pad, buttonY, autoWidth, buttonHeight);
            Rect importButton = new Rect(autoButton.xMax + 8f, buttonY, importWidth, buttonHeight);
            bool useCompactLabel = compactSnapshotT >= 0.5f;
            string autoLabel = (useCompactLabel ? "MLQ.SnapshotAutoShort" : "MLQ.SnapshotAuto").Translate();
            string importLabel = (useCompactLabel ? "MLQ.SnapshotImportShort" : "MLQ.SnapshotImport").Translate();
            bool canAuto = PolicySnapshotWorkflow.CanAutoCaptureNow();
            if (DrawButton(autoButton, autoLabel, false, canAuto, 6203))
            {
                OnSnapshotAutoClicked();
            }
            UiTooltip.Register(autoButton, "MLQ.SnapshotAutoTip".Translate());
            if (DrawButton(importButton, importLabel, false, PolicyRegenerator.CanInsertNow(), 6204))
            {
                OnSnapshotImportClicked();
            }
            UiTooltip.Register(importButton, "MLQ.SnapshotImportTip".Translate(GenFilePaths.ConfigFolderPath));

            Rect textRect = new Rect(importButton.xMax + 12f, bar.y + 6f, Mathf.Max(40f, selectedButton.x - gap - importButton.xMax - 12f), bar.height - 12f);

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

            if (lastActionSelectedCount >= 0 && lastActionSelectedCount != selected)
            {
                UiAnim.SetFloat(6631, 0f);
            }
            lastActionSelectedCount = selected;
            float selectedPulseIn = UiAnim.Float(6631, 1f, 10f);
            float selectedPulse = 1f - UiAnim.EaseOutCubic(selectedPulseIn);
            Color selectedTextColor = selectedPulse > 0.005f
                ? Color.Lerp(UiTheme.OnSurface, UiTheme.Primary, selectedPulse * 0.65f)
                : UiTheme.OnSurface;
            string selectedText = "MLQ.SelectedCount".Translate(selected, total);
            DrawLabelVerticallyCentered(
                new Rect(textRect.x, textRect.y, textRect.width, 18f),
                selectedText,
                selectedTextColor,
                TextAnchor.MiddleLeft,
                GameFont.Small);

            string status = GetStatusText();
            bool hasStatus = !string.IsNullOrEmpty(status);
            if (hasStatus && policyStatusTextAnim != status)
            {
                policyStatusTextAnim = status;
                UiAnim.SetFloat(6010, 0f);
            }
            float statusVisibility = UiAnim.Reveal(6010, hasStatus, 16f, 24f);
            Color statusColor = UiAnim.Color(6011, hasStatus ? GetStatusColor() : UiTheme.OnSurfaceVariant, 18f);
            if (statusVisibility > 0.005f && !string.IsNullOrEmpty(policyStatusTextAnim))
            {
                Color oldColor = GUI.color;
                GameFont oldFont = Text.Font;
                TextAnchor oldAnchor = Text.Anchor;
                bool oldWrap = Text.WordWrap;
                GUI.color = UiAnim.WithAlphaMul(statusColor, UiAnim.EaseOutCubic(statusVisibility));
                Text.Font = GameFont.Small;
                Text.Anchor = TextAnchor.UpperLeft;
                Text.WordWrap = true;
                float slide = (1f - UiAnim.EaseOutCubic(statusVisibility)) * 4f;
                Widgets.Label(new Rect(textRect.x, textRect.y + 19f + slide, textRect.width, Mathf.Max(10f, textRect.height - 19f)), policyStatusTextAnim);
                GUI.color = oldColor;
                Text.Font = oldFont;
                Text.Anchor = oldAnchor;
                Text.WordWrap = oldWrap;
            }
            else if (!hasStatus && statusVisibility <= 0.005f)
            {
                policyStatusTextAnim = string.Empty;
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
                return lastInsertResult.Errors != null && lastInsertResult.Errors.Count > 0 ? UiTheme.Error : UiTheme.Primary;
            }
            if (!PolicyRegenerator.CanInsertNow())
            {
                return UiTheme.Error;
            }
            if (!string.IsNullOrEmpty(policySnapshotStatusText))
            {
                return policySnapshotStatusError ? UiTheme.Error : UiTheme.Primary;
            }
            return UiTheme.OnSurfaceVariant;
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
            UiAnim.SetFloat(6620 + PolicyCategorySlot(preview.Category), 0f);
        }

        private void OnInsertAllClicked()
        {
            int total = scanResult?.TotalCount ?? 0;
            Find.WindowStack.Add(new Dialog_UiConfirm(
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
            Find.WindowStack.Add(new Dialog_UiConfirm(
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
            Find.WindowStack.Add(new Dialog_UiConfirm(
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
