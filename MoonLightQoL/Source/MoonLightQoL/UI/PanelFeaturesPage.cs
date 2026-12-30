using System.Collections.Generic;
using MoonLightQoL.UiKit.Core;
using UnityEngine;
using Verse;

namespace MoonLightQoL.UI
{
    public partial class MoonLightQoLPanel
    {
        private enum FeatureSettingId
        {
            EnableUiAnimations,
            ConfirmAltF4Quit,
            DisablePseudoTranslation,
            SpaceOnlyPauses,
            ForceWorkshopUpload,
            SkipUploadWait,
            WorkshopUpdateLog
        }

        private sealed class FeatureCardDef
        {
            public FeatureSettingId Id;
            public string LabelKey;
            public string DescKey;
            public bool HasSpeedControl;
        }

        private static readonly string[] FeatureSubTabKeys =
        {
            "MLQ.FeaturesTabGeneral",
            "MLQ.FeaturesTabModUpload"
        };

        private static readonly string[] UiAnimationSpeedLabelKeys =
        {
            "MLQ.UiAnimSpeedSlow",
            "MLQ.UiAnimSpeedStandard",
            "MLQ.UiAnimSpeedFast"
        };

        private const float FeatureCardPadding = 16f;
        private const float FeatureToggleRowHeight = 44f;
        private const float FeatureSpeedRowHeight = 68f;
        private const float FeaturesFourColumnBreakpoint = 1450f;

        private Vector2 featuresScrollPosition;
        private int featuresSubTabIndex;
        private readonly UiSubPageHost featuresSubPageHost = new UiSubPageHost(76050);
        private readonly List<FeatureCardDef> featuresCardsScratch = new List<FeatureCardDef>(4);

        private void DrawFeaturesPage(Rect rect)
        {
            float y = rect.y;
            DrawPageTitleWithInfo(new Rect(rect.x, y, rect.width, PageTitleHeight), "MLQ.FeaturesTitle", "MLQ.FeaturesDetailTip");
            y += PageTitleHeight + 4f;
            y += UiText.DrawWrappedCaption(rect.x, y, rect.width, "MLQ.FeaturesDesc".Translate()) + 8f;

            Rect tabRow = new Rect(rect.x, y, rect.width, 34f);
            int newTab = UiSubTabs.Draw(tabRow, FeatureSubTabKeys, featuresSubTabIndex, 76020);
            if (newTab != featuresSubTabIndex)
            {
                featuresSubTabIndex = newTab;
                featuresScrollPosition = Vector2.zero;
            }
            y += tabRow.height + 10f;

            Rect scrollRect = new Rect(rect.x, y, rect.width, Mathf.Max(0f, rect.yMax - y));
            if (scrollRect.height > 12f)
            {
                featuresSubPageHost.Draw(scrollRect, featuresSubTabIndex, pageRect =>
                    DrawFeaturesContent(pageRect, featuresSubPageHost.DisplayedIndex));
            }
        }

        private void BuildFeatureCards(int tabIndex)
        {
            featuresCardsScratch.Clear();
            if (tabIndex == 0)
            {
                featuresCardsScratch.Add(new FeatureCardDef
                {
                    Id = FeatureSettingId.EnableUiAnimations,
                    LabelKey = "MLQ.FeatureEnableUiAnimations",
                    DescKey = "MLQ.FeatureEnableUiAnimationsDesc",
                    HasSpeedControl = true
                });
                featuresCardsScratch.Add(new FeatureCardDef
                {
                    Id = FeatureSettingId.ConfirmAltF4Quit,
                    LabelKey = "MLQ.FeatureConfirmAltF4Quit",
                    DescKey = "MLQ.FeatureConfirmAltF4QuitDesc"
                });
                featuresCardsScratch.Add(new FeatureCardDef
                {
                    Id = FeatureSettingId.DisablePseudoTranslation,
                    LabelKey = "MLQ.FeatureDisablePseudoTranslation",
                    DescKey = "MLQ.FeatureDisablePseudoTranslationDesc"
                });
                featuresCardsScratch.Add(new FeatureCardDef
                {
                    Id = FeatureSettingId.SpaceOnlyPauses,
                    LabelKey = "MLQ.FeatureSpaceOnlyPauses",
                    DescKey = "MLQ.FeatureSpaceOnlyPausesDesc"
                });
            }
            else
            {
                featuresCardsScratch.Add(new FeatureCardDef
                {
                    Id = FeatureSettingId.ForceWorkshopUpload,
                    LabelKey = "MLQ.FeatureForceWorkshopUpload",
                    DescKey = "MLQ.FeatureForceWorkshopUploadDesc"
                });
                featuresCardsScratch.Add(new FeatureCardDef
                {
                    Id = FeatureSettingId.SkipUploadWait,
                    LabelKey = "MLQ.FeatureSkipUploadWait",
                    DescKey = "MLQ.FeatureSkipUploadWaitDesc"
                });
                featuresCardsScratch.Add(new FeatureCardDef
                {
                    Id = FeatureSettingId.WorkshopUpdateLog,
                    LabelKey = "MLQ.FeatureWorkshopUpdateLog",
                    DescKey = "MLQ.FeatureWorkshopUpdateLogDesc"
                });
            }
        }

        private void DrawFeaturesContent(Rect viewRect, int tabIndex)
        {
            BuildFeatureCards(tabIndex);
            float contentWidth = Mathf.Max(160f, viewRect.width - ScrollbarReserve);
            float gap = 12f;
            string noteKey = tabIndex == 0 ? "MLQ.FeaturesNote" : "MLQ.FeaturesUploadNote";
            int columns = FeaturesColumnsForWidth(contentWidth);
            UiFlowLayout.ComputeColumns(contentWidth, columns, gap, null, null, featuresSlotWidths);
            float cardWidth = featuresSlotWidths[0];
            float noteHeight = UiText.CalcCaptionHeight(noteKey.Translate(), contentWidth - FeatureCardPadding * 2f) + FeatureCardPadding * 2f;

            featuresFlowItems.Clear();
            for (int i = 0; i < featuresCardsScratch.Count; i++)
            {
                featuresFlowItems.Add(new UiFlowItem(MeasureFeatureCardHeight(cardWidth, featuresCardsScratch[i])));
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
                MoonLightQoLSettings settings = MoonLightQoLMod.Settings;
                for (int i = 0; i < featuresCardsScratch.Count; i++)
                {
                    FeatureCardDef card = featuresCardsScratch[i];
                    Rect drawRect = featuresFlow.DrawRect(i);
                    Rect targetRect = featuresFlow.TargetRect(i);
                    UiWidgets.DrawCard(drawRect, UiTheme.SurfaceContainer);
                    bool value = GetFeatureValue(settings, card.Id);
                    bool newValue;
                    GUI.BeginGroup(drawRect);
                    try
                    {
                        newValue = DrawFeatureCardContent(
                            UiFlowLayout.LocalContentRect(targetRect),
                            card,
                            value,
                            76010 + tabIndex * 20 + i,
                            tabIndex,
                            i);
                    }
                    finally
                    {
                        GUI.EndGroup();
                    }
                    if (newValue != value && MoonLightQoLMod.Settings != null)
                    {
                        ApplyFeatureSetting(card.Id, newValue);
                    }
                }

                int noteIndex = featuresCardsScratch.Count;
                Rect noteDrawRect = featuresFlow.DrawRect(noteIndex);
                Rect noteTargetRect = featuresFlow.TargetRect(noteIndex);
                UiWidgets.DrawCard(noteDrawRect, UiTheme.SurfaceContainer);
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
                        noteKey.Translate());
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

        private static bool GetFeatureValue(MoonLightQoLSettings settings, FeatureSettingId id)
        {
            switch (id)
            {
                case FeatureSettingId.EnableUiAnimations:
                    return settings == null || settings.enableUiAnimations;
                case FeatureSettingId.ConfirmAltF4Quit:
                    return settings == null || settings.confirmAltF4Quit;
                case FeatureSettingId.DisablePseudoTranslation:
                    return settings != null && settings.disableDevPseudoTranslation;
                case FeatureSettingId.SpaceOnlyPauses:
                    return settings != null && settings.spaceOnlyPauses;
                case FeatureSettingId.ForceWorkshopUpload:
                    return settings != null && settings.forceWorkshopUpload;
                case FeatureSettingId.SkipUploadWait:
                    return settings != null && settings.skipUploadWait;
                case FeatureSettingId.WorkshopUpdateLog:
                    return settings != null && settings.enableWorkshopUpdateLog;
                default:
                    return false;
            }
        }

        private static void ApplyFeatureSetting(FeatureSettingId id, bool value)
        {
            MoonLightQoLSettings settings = MoonLightQoLMod.Settings;
            if (settings == null)
            {
                return;
            }
            switch (id)
            {
                case FeatureSettingId.EnableUiAnimations:
                    settings.enableUiAnimations = value;
                    MoonLightQoLMod.ApplyUiAnimationsFromSettings();
                    break;
                case FeatureSettingId.ConfirmAltF4Quit:
                    settings.confirmAltF4Quit = value;
                    break;
                case FeatureSettingId.DisablePseudoTranslation:
                    settings.disableDevPseudoTranslation = value;
                    break;
                case FeatureSettingId.SpaceOnlyPauses:
                    settings.spaceOnlyPauses = value;
                    break;
                case FeatureSettingId.ForceWorkshopUpload:
                    settings.forceWorkshopUpload = value;
                    break;
                case FeatureSettingId.SkipUploadWait:
                    settings.skipUploadWait = value;
                    break;
                case FeatureSettingId.WorkshopUpdateLog:
                    settings.enableWorkshopUpdateLog = value;
                    break;
            }
            MoonLightQoLMod.Instance?.MarkSettingsDirty();
            MoonLightQoLMod.Instance?.SaveSettings();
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

        private float MeasureFeatureCardHeight(float cardWidth, FeatureCardDef card)
        {
            float innerWidth = Mathf.Max(40f, cardWidth - FeatureCardPadding * 2f);
            float y = FeatureCardPadding + MeasureFeatureToggleRowHeight(card.LabelKey, innerWidth) + 8f;
            if (card.HasSpeedControl)
            {
                y += FeatureSpeedRowHeight;
            }
            y += UiText.CalcCaptionHeight(card.DescKey.Translate(), innerWidth);
            return y + FeatureCardPadding;
        }

        private bool DrawFeatureCardContent(Rect card, FeatureCardDef cardDef, bool value, int switchId, int tabIndex, int cardIndex)
        {
            float innerX = card.x + FeatureCardPadding;
            float innerWidth = Mathf.Max(40f, card.width - FeatureCardPadding * 2f);
            float y = card.y + FeatureCardPadding;

            string label = cardDef.LabelKey.Translate();
            float labelWidth = FeatureLabelWidth(innerWidth);
            float labelHeight = CalcWrappedHeight(label, labelWidth);
            float toggleRowHeight = Mathf.Max(FeatureToggleRowHeight, labelHeight + 16f);
            Rect row = new Rect(innerX, y, innerWidth, toggleRowHeight);
            UiWidgets.DrawSurfaceTile(row, UiTheme.SurfaceContainerHigh);
            int rowAnimId = 76200 + tabIndex * 40 + cardIndex * 2;
            float rowHover = UiAnim.State(rowAnimId, Mouse.IsOver(row), 22f);
            float rowPressed = UiAnim.State(rowAnimId + 1, Mouse.IsOver(row) && Input.GetMouseButton(0), 32f);
            UiWidgets.DrawInteractiveHover(row, UiTheme.ControlCornerRadius, rowHover, rowPressed);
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

            if (cardDef.HasSpeedControl)
            {
                DrawFeatureAnimationSpeedRow(innerX, y, innerWidth, switchId);
                y += FeatureSpeedRowHeight;
            }

            UiText.DrawWrappedCaption(new Rect(innerX, y, innerWidth, UiText.CalcCaptionHeight(cardDef.DescKey.Translate(), innerWidth)), cardDef.DescKey.Translate());
            return value;
        }

        private void DrawFeatureAnimationSpeedRow(float x, float y, float width, int controlId)
        {
            MoonLightQoLSettings settings = MoonLightQoLMod.Settings;
            bool animEnabled = settings == null || settings.enableUiAnimations;
            float enabledT = UiAnim.State(76085, animEnabled, 18f);
            bool prevGuiEnabled = GUI.enabled;
            float prevAlpha = UiTheme.GlobalAlpha;
            if (!animEnabled)
            {
                GUI.enabled = false;
            }
            UiTheme.GlobalAlpha = prevAlpha * Mathf.Lerp(0.45f, 1f, enabledT);
            try
            {
                UiText.DrawLabel(
                    new Rect(x, y, width, 16f),
                    "MLQ.FeatureUiAnimationSpeed".Translate(),
                    UiTheme.OnSurfaceVariant,
                    TextAnchor.MiddleLeft,
                    GameFont.Tiny);
                y += 18f;
                int index = settings != null ? settings.UiAnimationSpeedIndex : 0;
                int newIndex = UiWidgets.SegmentSlider(new Rect(x, y, width, 30f), index, UiAnimationSpeedLabelKeys.Length, 76080);
                if (animEnabled && newIndex != index && settings != null)
                {
                    settings.UiAnimationSpeedIndex = newIndex;
                    MoonLightQoLMod.ApplyUiAnimationsFromSettings();
                    MoonLightQoLMod.Instance?.MarkSettingsDirty();
                    MoonLightQoLMod.Instance?.SaveSettings();
                    index = newIndex;
                }
                y += 32f;
                const float padX = 10f;
                float trackX = x + padX;
                float trackWidth = Mathf.Max(1f, width - padX * 2f);
                float step = trackWidth / Mathf.Max(1, UiAnimationSpeedLabelKeys.Length - 1);
                for (int i = 0; i < UiAnimationSpeedLabelKeys.Length; i++)
                {
                    float centerX = trackX + step * i;
                    Rect labelRect;
                    TextAnchor anchor;
                    if (i == 0)
                    {
                        labelRect = new Rect(trackX, y, 86f, 16f);
                        anchor = TextAnchor.MiddleLeft;
                    }
                    else if (i == UiAnimationSpeedLabelKeys.Length - 1)
                    {
                        labelRect = new Rect(trackX + trackWidth - 86f, y, 86f, 16f);
                        anchor = TextAnchor.MiddleRight;
                    }
                    else
                    {
                        labelRect = new Rect(centerX - 43f, y, 86f, 16f);
                        anchor = TextAnchor.MiddleCenter;
                    }
                    UiText.DrawLabel(
                        labelRect,
                        UiAnimationSpeedLabelKeys[i].Translate(),
                        i == index ? UiTheme.Primary : UiTheme.OnSurfaceVariant,
                        anchor,
                        GameFont.Tiny);
                }
            }
            finally
            {
                UiTheme.GlobalAlpha = prevAlpha;
                GUI.enabled = prevGuiEnabled;
            }
        }
    }
}