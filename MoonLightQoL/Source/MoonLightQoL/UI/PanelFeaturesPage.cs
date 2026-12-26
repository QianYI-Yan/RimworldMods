using MoonLightQoL.UiKit.Core;
using UnityEngine;
using Verse;

namespace MoonLightQoL.UI
{
    public partial class MoonLightQoLPanel
    {
        private const float FeatureCardPadding = 16f;
        private const float FeatureToggleRowHeight = 44f;
        private const float FeaturesFourColumnBreakpoint = 1450f;

        private Vector2 featuresScrollPosition;

        private void DrawFeaturesPage(Rect rect)
        {
            float y = rect.y;
            DrawPageTitleWithInfo(new Rect(rect.x, y, rect.width, PageTitleHeight), "MLQ.FeaturesTitle", "MLQ.FeaturesDetailTip");
            y += PageTitleHeight + 4f;
            y += UiText.DrawWrappedCaption(rect.x, y, rect.width, "MLQ.FeaturesDesc".Translate()) + 10f;

            Rect scrollRect = new Rect(rect.x, y, rect.width, Mathf.Max(0f, rect.yMax - y));
            if (scrollRect.height > 12f)
            {
                DrawFeaturesContent(scrollRect);
            }
        }

        private void DrawFeaturesContent(Rect viewRect)
        {
            float contentWidth = Mathf.Max(160f, viewRect.width - ScrollbarReserve);
            float gap = 10f;
            string[] labelKeys =
            {
                "MLQ.FeatureDisablePseudoTranslation",
                "MLQ.FeatureSkipUploadWait",
                "MLQ.FeatureForceWorkshopUpload",
                "MLQ.FeatureSpaceOnlyPauses"
            };
            string[] descKeys =
            {
                "MLQ.FeatureDisablePseudoTranslationDesc",
                "MLQ.FeatureSkipUploadWaitDesc",
                "MLQ.FeatureForceWorkshopUploadDesc",
                "MLQ.FeatureSpaceOnlyPausesDesc"
            };
            MoonLightQoLSettings settings = MoonLightQoLMod.Settings;
            bool[] values =
            {
                settings != null && settings.disableDevPseudoTranslation,
                settings != null && settings.skipUploadWait,
                settings != null && settings.forceWorkshopUpload,
                settings != null && settings.spaceOnlyPauses
            };

            int columns = FeaturesColumnsForWidth(contentWidth);
            float cardWidth = (contentWidth - gap * (columns - 1)) / columns;
            float[] heights = new float[labelKeys.Length];
            for (int i = 0; i < heights.Length; i++)
            {
                heights[i] = MeasureFeatureCardHeight(cardWidth, labelKeys[i], descKeys[i]);
            }

            Rect[] cardRects = new Rect[labelKeys.Length];
            float y = 0f;
            for (int start = 0; start < labelKeys.Length; start += columns)
            {
                int count = Mathf.Min(columns, labelKeys.Length - start);
                float rowHeight = 0f;
                for (int k = 0; k < count; k++)
                {
                    rowHeight = Mathf.Max(rowHeight, heights[start + k]);
                }
                for (int k = 0; k < count; k++)
                {
                    cardRects[start + k] = new Rect(k * (cardWidth + gap), y, cardWidth, rowHeight);
                }
                y += rowHeight + gap;
            }
            float noteHeight = UiText.CalcCaptionHeight("MLQ.FeaturesNote".Translate(), contentWidth - FeatureCardPadding * 2f) + FeatureCardPadding * 2f;
            float totalHeight = y + noteHeight;

            float maxScroll = Mathf.Max(0f, totalHeight - viewRect.height);
            featuresScrollPosition.x = 0f;
            featuresScrollPosition.y = Mathf.Clamp(featuresScrollPosition.y, 0f, maxScroll);

            Rect contentRect = new Rect(0f, 0f, contentWidth, totalHeight);
            UiWidgets.BeginScrollView(viewRect, ref featuresScrollPosition, contentRect);
            try
            {
                for (int i = 0; i < labelKeys.Length; i++)
                {
                    Rect card = cardRects[i];
                    bool newValue = DrawFeatureCard(card, labelKeys[i], descKeys[i], values[i], 76010 + i);
                    if (newValue != values[i] && MoonLightQoLMod.Settings != null)
                    {
                        ApplyFeatureSetting(i, newValue);
                    }
                }

                Rect noteRect = new Rect(0f, y, contentWidth, noteHeight);
                UiWidgets.DrawCard(noteRect, UiTheme.SurfaceContainer, 12f);
                UiText.DrawWrappedCaption(
                    new Rect(
                        noteRect.x + FeatureCardPadding,
                        noteRect.y + FeatureCardPadding,
                        noteRect.width - FeatureCardPadding * 2f,
                        noteRect.height - FeatureCardPadding * 2f),
                    "MLQ.FeaturesNote".Translate());
            }
            finally
            {
                UiWidgets.EndScrollView(viewRect, ref featuresScrollPosition, totalHeight, 5111, 8f);
            }
        }

        private static int FeaturesColumnsForWidth(float width)
        {
            if (width >= FeaturesFourColumnBreakpoint)
            {
                return 4;
            }
            if (width >= TwoColumnBreakpoint)
            {
                return 2;
            }
            return 1;
        }

        private static float FeatureLabelWidth(float innerWidth)
        {
            return Mathf.Max(40f, innerWidth - 82f);
        }

        private float MeasureFeatureToggleRowHeight(string labelKey, float innerWidth)
        {
            float labelHeight = CalcWrappedHeight(labelKey.Translate(), FeatureLabelWidth(innerWidth));
            return Mathf.Max(FeatureToggleRowHeight, labelHeight + 16f);
        }

        private float MeasureFeatureCardHeight(float cardWidth, string labelKey, string descKey)
        {
            float innerWidth = Mathf.Max(40f, cardWidth - FeatureCardPadding * 2f);
            float y = FeatureCardPadding + MeasureFeatureToggleRowHeight(labelKey, innerWidth) + 8f;
            y += UiText.CalcCaptionHeight(descKey.Translate(), innerWidth);
            return y + FeatureCardPadding;
        }

        private bool DrawFeatureCard(Rect card, string labelKey, string descKey, bool value, int switchId)
        {
            UiWidgets.DrawCard(card, UiTheme.SurfaceContainer, 12f);
            float innerX = card.x + FeatureCardPadding;
            float innerWidth = Mathf.Max(40f, card.width - FeatureCardPadding * 2f);
            float y = card.y + FeatureCardPadding;

            string label = labelKey.Translate();
            float labelWidth = FeatureLabelWidth(innerWidth);
            float labelHeight = CalcWrappedHeight(label, labelWidth);
            float toggleRowHeight = Mathf.Max(FeatureToggleRowHeight, labelHeight + 16f);
            Rect row = new Rect(innerX, y, innerWidth, toggleRowHeight);
            UiWidgets.DrawSurfaceTile(row, UiTheme.SurfaceContainerHigh, 10f);
            DrawWrappedText(
                row.x + 14f,
                row.y + (row.height - labelHeight) * 0.5f,
                labelWidth,
                label,
                UiTheme.OnSurface,
                GameFont.Small);

            Rect toggleRect = new Rect(row.xMax - 14f - 52f, row.y + (row.height - 32f) * 0.5f, 52f, 32f);
            value = UiWidgets.ToggleSwitch(toggleRect, value, switchId, UiTheme.SurfaceContainerHigh);
            y += toggleRowHeight + 8f;

            UiText.DrawWrappedCaption(new Rect(innerX, y, innerWidth, UiText.CalcCaptionHeight(descKey.Translate(), innerWidth)), descKey.Translate());
            return value;
        }

        private static void ApplyFeatureSetting(int index, bool value)
        {
            MoonLightQoLSettings settings = MoonLightQoLMod.Settings;
            if (settings == null)
            {
                return;
            }
            switch (index)
            {
                case 0:
                    settings.disableDevPseudoTranslation = value;
                    break;
                case 1:
                    settings.skipUploadWait = value;
                    break;
                case 2:
                    settings.forceWorkshopUpload = value;
                    break;
                case 3:
                    settings.spaceOnlyPauses = value;
                    break;
            }
            MoonLightQoLMod.Instance?.MarkSettingsDirty();
            MoonLightQoLMod.Instance?.SaveSettings();
        }
    }
}
