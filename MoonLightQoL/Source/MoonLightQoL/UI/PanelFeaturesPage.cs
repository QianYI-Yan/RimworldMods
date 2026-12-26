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
            float gap = 12f;
            string[] labelKeys =
            {
                "MLQ.FeatureDisablePseudoTranslation",
                "MLQ.FeatureSkipUploadWait",
                "MLQ.FeatureForceWorkshopUpload",
                "MLQ.FeatureSpaceOnlyPauses",
                "MLQ.FeatureEnableUiAnimations",
                "MLQ.FeatureConfirmAltF4Quit"
            };
            string[] descKeys =
            {
                "MLQ.FeatureDisablePseudoTranslationDesc",
                "MLQ.FeatureSkipUploadWaitDesc",
                "MLQ.FeatureForceWorkshopUploadDesc",
                "MLQ.FeatureSpaceOnlyPausesDesc",
                "MLQ.FeatureEnableUiAnimationsDesc",
                "MLQ.FeatureConfirmAltF4QuitDesc"
            };
            MoonLightQoLSettings settings = MoonLightQoLMod.Settings;
            bool[] values =
            {
                settings != null && settings.disableDevPseudoTranslation,
                settings != null && settings.skipUploadWait,
                settings != null && settings.forceWorkshopUpload,
                settings != null && settings.spaceOnlyPauses,
                settings == null || settings.enableUiAnimations,
                settings == null || settings.confirmAltF4Quit
            };

            int columns = FeaturesColumnsForWidth(contentWidth);
            UiFlowLayout.ComputeColumns(contentWidth, columns, gap, null, null, featuresSlotWidths);
            float cardWidth = featuresSlotWidths[0];
            float noteHeight = UiText.CalcCaptionHeight("MLQ.FeaturesNote".Translate(), contentWidth - FeatureCardPadding * 2f) + FeatureCardPadding * 2f;

            featuresFlowItems.Clear();
            for (int i = 0; i < labelKeys.Length; i++)
            {
                featuresFlowItems.Add(new UiFlowItem(MeasureFeatureCardHeight(cardWidth, labelKeys[i], descKeys[i])));
            }
            featuresFlowItems.Add(new UiFlowItem(noteHeight, fullWidth: true));
            featuresFlow.Update(contentWidth, columns, featuresFlowItems, gap);
            float totalHeight = Mathf.Max(1f, featuresFlow.EffectiveHeight);

            float maxScroll = Mathf.Max(0f, totalHeight - viewRect.height);
            featuresScrollPosition.x = 0f;
            featuresScrollPosition.y = Mathf.Clamp(featuresScrollPosition.y, 0f, maxScroll);

            Rect contentRect = new Rect(0f, 0f, contentWidth, totalHeight);
            UiWidgets.BeginScrollView(viewRect, ref featuresScrollPosition, contentRect, 5111);
            try
            {
                for (int i = 0; i < labelKeys.Length; i++)
                {
                    Rect drawRect = featuresFlow.DrawRect(i);
                    Rect targetRect = featuresFlow.TargetRect(i);
                    UiWidgets.DrawCard(drawRect, UiTheme.SurfaceContainer, 12f);
                    bool newValue;
                    GUI.BeginGroup(drawRect);
                    try
                    {
                        newValue = DrawFeatureCardContent(
                            UiFlowLayout.LocalContentRect(targetRect),
                            labelKeys[i],
                            descKeys[i],
                            values[i],
                            76010 + i);
                    }
                    finally
                    {
                        GUI.EndGroup();
                    }
                    if (newValue != values[i] && MoonLightQoLMod.Settings != null)
                    {
                        ApplyFeatureSetting(i, newValue);
                    }
                }

                Rect noteDrawRect = featuresFlow.DrawRect(labelKeys.Length);
                Rect noteTargetRect = featuresFlow.TargetRect(labelKeys.Length);
                UiWidgets.DrawCard(noteDrawRect, UiTheme.SurfaceContainer, 12f);
                GUI.BeginGroup(noteDrawRect);
                try
                {
                    Rect noteContent = UiFlowLayout.LocalContentRect(noteTargetRect);
                    UiText.DrawWrappedCaption(
                        new Rect(
                            noteContent.x + FeatureCardPadding,
                            noteContent.y + FeatureCardPadding,
                            Mathf.Max(1f, noteContent.width - FeatureCardPadding * 2f),
                            Mathf.Max(1f, noteContent.height - FeatureCardPadding * 2f)),
                        "MLQ.FeaturesNote".Translate());
                }
                finally
                {
                    GUI.EndGroup();
                }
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

        private static float FeatureToggleWidth(float innerWidth)
        {
            return Mathf.Min(UiTheme.ToggleReserveWidth, Mathf.Max(52f, innerWidth - 120f));
        }

        private static float FeatureLabelWidth(float innerWidth)
        {
            return Mathf.Max(40f, innerWidth - FeatureToggleWidth(innerWidth) - 44f);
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

        private bool DrawFeatureCardContent(Rect card, string labelKey, string descKey, bool value, int switchId)
        {
            float innerX = card.x + FeatureCardPadding;
            float innerWidth = Mathf.Max(40f, card.width - FeatureCardPadding * 2f);
            float y = card.y + FeatureCardPadding;

            string label = labelKey.Translate();
            float labelWidth = FeatureLabelWidth(innerWidth);
            float labelHeight = CalcWrappedHeight(label, labelWidth);
            float toggleRowHeight = Mathf.Max(FeatureToggleRowHeight, labelHeight + 16f);
            Rect row = new Rect(innerX, y, innerWidth, toggleRowHeight);
            UiWidgets.DrawSurfaceTile(row, UiTheme.SurfaceContainerHigh, 10f);
            int rowAnimId = 76200 + Mathf.Max(0, switchId - 76010);
            float rowHover = UiAnim.State(rowAnimId, Mouse.IsOver(row), 22f);
            float rowPressed = UiAnim.State(rowAnimId + 10, Mouse.IsOver(row) && Input.GetMouseButton(0), 32f);
            UiWidgets.DrawInteractiveHover(row, 10f, rowHover, rowPressed);
            float toggleWidth = FeatureToggleWidth(innerWidth);
            DrawWrappedText(
                row.x + 16f,
                row.y + (row.height - labelHeight) * 0.5f,
                labelWidth,
                label,
                UiTheme.OnSurface,
                GameFont.Small);

            Rect toggleRect = new Rect(row.xMax - 16f - toggleWidth, row.y + (row.height - 32f) * 0.5f, toggleWidth, 32f);
            value = UiWidgets.ToggleSwitch(
                toggleRect,
                value,
                switchId,
                UiTheme.SurfaceContainerHigh,
                "MLQ.ToggleOn".Translate(),
                "MLQ.ToggleOff".Translate());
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
                case 4:
                    settings.enableUiAnimations = value;
                    MoonLightQoLMod.ApplyUiAnimationsFromSettings();
                    break;
                case 5:
                    settings.confirmAltF4Quit = value;
                    break;
            }
            MoonLightQoLMod.Instance?.MarkSettingsDirty();
            MoonLightQoLMod.Instance?.SaveSettings();
        }
    }
}
