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
        private void DrawStoragePage(Rect rect)
        {
            float y = rect.y;
            DrawPageTitleWithInfo(new Rect(rect.x, y, rect.width, PageTitleHeight), "MLQ.StorageCardTitle", "MLQ.StorageDetailTip");
            y += PageTitleHeight + 4f;
            y += UiText.DrawWrappedCaption(rect.x, y, rect.width, "MLQ.StorageCardDesc".Translate()) + 12f;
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
            float storageColumnsBlend = UiAnim.Float(5190, twoColumnTarget ? 1f : 0f, LayoutMorphSpeed);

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
            float mainTargetHeight = Mathf.Max(mainRect.height, MeasureStorageMainCardHeight(mainRect.width));
            float infoTargetHeight = Mathf.Max(infoRect.height, MeasureStorageInfoCardHeight(infoRect.width));
            Rect mainAnimated = new Rect(mainRect.x, mainRect.y, mainRect.width, UiAnim.Float(5192, mainTargetHeight, 14f));
            Rect infoAnimated = new Rect(infoRect.x, infoRect.y, infoRect.width, UiAnim.Float(5193, infoTargetHeight, 14f));
            float totalHeight = Mathf.Max(mainAnimated.yMax, infoAnimated.yMax);

            float maxScroll = Mathf.Max(0f, totalHeight - viewRect.height);
            storageScrollPosition.x = 0f;
            storageScrollPosition.y = Mathf.Clamp(storageScrollPosition.y, 0f, maxScroll);

            Rect contentRect = new Rect(0f, 0f, contentWidth, totalHeight);
            UiWidgets.BeginScrollView(viewRect, ref storageScrollPosition, contentRect, 5102);
            try
            {
                // 卡片内容按目标高度绘制、容器按动画高度裁切，让高度过渡平滑且内容不越出卡片。
                GUI.BeginGroup(mainAnimated);
                try
                {
                    DrawStorageMainCard(new Rect(0f, 0f, mainAnimated.width, mainTargetHeight));
                }
                finally
                {
                    GUI.EndGroup();
                }
                GUI.BeginGroup(infoAnimated);
                try
                {
                    DrawStorageInfoCard(new Rect(0f, 0f, infoAnimated.width, infoTargetHeight));
                }
                finally
                {
                    GUI.EndGroup();
                }
            }
            finally
            {
                UiWidgets.EndScrollView(viewRect, ref storageScrollPosition, totalHeight, 5102, 8f);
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
            float y = StorageCardPadding;
            y += 30f + 10f;
            y += 58f + 10f;
            y += MeasureStorageStateTextHeight(innerWidth);
            return y + StorageCardPadding;
        }

        private static float MeasureStorageStateTextHeight(float innerWidth)
        {
            float width = Mathf.Max(40f, innerWidth);
            return Mathf.Max(
                UiText.CalcCaptionHeight("MLQ.StorageStateOn".Translate(), width),
                UiText.CalcCaptionHeight("MLQ.StorageStateOff".Translate(), width));
        }

        private float MeasureStorageInfoCardHeight(float cardWidth)
        {
            float innerWidth = cardWidth - StorageCardPadding * 2f;
            float y = StorageCardPadding;
            y += 30f + 8f;
            y += UiText.CalcCaptionHeight("MLQ.StorageInfoBody".Translate(), Mathf.Max(40f, innerWidth)) + 12f;
            y += MeasureStorageCommandPreviewHeight(innerWidth);
            return y + StorageCardPadding;
        }

        private float MeasureStorageCommandPreviewHeight(float boxWidth)
        {
            float textWidth = Mathf.Max(40f, boxWidth - 72f);
            return 12f + 20f + 4f + UiText.CalcCaptionHeight("MLQ.StorageResetCommandDesc".Translate(), textWidth) + 12f;
        }

        private void DrawStorageMainCard(Rect card)
        {
            UiWidgets.DrawCard(card, UiTheme.SurfaceContainer, 12f);
            float innerX = card.x + StorageCardPadding;
            float innerWidth = card.width - StorageCardPadding * 2f;
            float y = card.y + StorageCardPadding;

            Rect titleIconRect = new Rect(innerX, y + 3f, 24f, 24f);
            DrawGlyph(titleIconRect, PanelGlyphs.Storage, UiTheme.Primary);
            UiText.DrawSectionTitle(
                new Rect(innerX + 34f, y, Mathf.Max(40f, innerWidth - 34f), 30f),
                "MLQ.StorageControlTitle".Translate());
            y += 30f + 10f;

            Rect row = new Rect(innerX, y, innerWidth, 58f);
            UiWidgets.DrawSurfaceTile(row, UiTheme.SurfaceContainerHigh, 10f);
            float rowHover = UiAnim.State(5210, Mouse.IsOver(row), 22f);
            float rowPressed = UiAnim.State(5211, Mouse.IsOver(row) && Input.GetMouseButton(0), 32f);
            UiWidgets.DrawInteractiveHover(row, 10f, rowHover, rowPressed);
            float toggleWidth = Mathf.Min(UiTheme.ToggleReserveWidth, Mathf.Max(52f, innerWidth - 140f));
            DrawLabelVerticallyCentered(
                new Rect(row.x + 16f, row.y, Mathf.Max(40f, row.width - toggleWidth - 44f), row.height),
                "MLQ.EnableStorageResetGizmo".Translate(),
                UiTheme.OnSurface,
                TextAnchor.MiddleLeft,
                GameFont.Small);

            bool enabled = IsStorageResetEnabled();
            Rect toggleRect = new Rect(row.xMax - 16f - toggleWidth, row.y + (row.height - 32f) * 0.5f, toggleWidth, 32f);
            bool newValue = UiWidgets.ToggleSwitch(
                toggleRect,
                enabled,
                5201,
                UiTheme.SurfaceContainerHigh,
                "MLQ.ToggleOn".Translate(),
                "MLQ.ToggleOff".Translate());
            if (newValue != enabled && MoonLightQoLMod.Settings != null)
            {
                MoonLightQoLMod.Settings.enableStorageResetGizmo = newValue;
                if (MoonLightQoLMod.Instance != null)
                {
                    MoonLightQoLMod.Instance.MarkSettingsDirty();
                    MoonLightQoLMod.Instance.SaveSettings();
                }
                enabled = newValue;
            }
            y += 58f + 10f;

            string stateOn = "MLQ.StorageStateOn".Translate();
            string stateOff = "MLQ.StorageStateOff".Translate();
            float storageEnabledAnim = UiAnim.State(5191, enabled, 16f);
            float onAlpha = UiAnim.EaseOutCubic(storageEnabledAnim);
            float offAlpha = 1f - onAlpha;
            Color stateColor = Color.Lerp(UiTheme.OnSurfaceVariant, UiTheme.Primary, storageEnabledAnim);
            float stateHeight = MeasureStorageStateTextHeight(innerWidth);
            Rect stateRect = new Rect(innerX, y, innerWidth, stateHeight);
            if (offAlpha > 0.005f)
            {
                Color offColor = UiAnim.WithAlphaMul(UiTheme.OnSurfaceVariant, offAlpha);
                UiText.DrawLabel(stateRect, stateOff, offColor, TextAnchor.UpperLeft, GameFont.Tiny, wrap: true);
            }
            if (onAlpha > 0.005f)
            {
                Color onColor = UiAnim.WithAlphaMul(stateColor, onAlpha);
                UiText.DrawLabel(stateRect, stateOn, onColor, TextAnchor.UpperLeft, GameFont.Tiny, wrap: true);
            }
        }

        private void DrawStorageInfoCard(Rect card)
        {
            UiWidgets.DrawCard(card, UiTheme.SurfaceContainer, 12f);
            float innerX = card.x + StorageCardPadding;
            float innerWidth = card.width - StorageCardPadding * 2f;
            float y = card.y + StorageCardPadding;

            UiText.DrawSectionTitle(new Rect(innerX, y, innerWidth, 30f), "MLQ.StorageInfoTitle".Translate());
            y += 30f + 8f;
            y += UiText.DrawWrappedCaption(innerX, y, innerWidth, "MLQ.StorageInfoBody".Translate()) + 12f;

            float previewHeight = MeasureStorageCommandPreviewHeight(innerWidth);
            Rect previewRect = new Rect(innerX, y, innerWidth, previewHeight);
            UiWidgets.DrawSurfaceTile(previewRect, UiTheme.SurfaceContainerHigh, 10f);
            float previewHover = UiAnim.State(5220, Mouse.IsOver(previewRect), 22f);
            float previewPressed = UiAnim.State(5221, Mouse.IsOver(previewRect) && Input.GetMouseButton(0), 30f);
            if (previewHover > 0.005f || previewPressed > 0.005f)
            {
                UiWidgets.DrawInteractiveHover(previewRect, 10f, previewHover, previewPressed);
            }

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
                UiTheme.OnSurface,
                TextAnchor.MiddleLeft,
                GameFont.Small);
            UiText.DrawWrappedCaption(
                new Rect(
                    textX,
                    previewRect.y + 36f,
                    textWidth,
                    UiText.CalcCaptionHeight("MLQ.StorageResetCommandDesc".Translate(), textWidth)),
                "MLQ.StorageResetCommandDesc".Translate());
        }

    }
}
