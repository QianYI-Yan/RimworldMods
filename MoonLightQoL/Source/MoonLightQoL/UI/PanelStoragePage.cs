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
            MD3Widgets.DrawSurfaceTile(row, MD3Theme.SurfaceContainerHigh, 10f);
            DrawLabelVerticallyCentered(
                new Rect(row.x + 14f, row.y, Mathf.Max(40f, row.width - 82f), row.height),
                "MLQ.EnableStorageResetGizmo".Translate(),
                MD3Theme.OnSurface,
                TextAnchor.MiddleLeft,
                GameFont.Small);

            bool enabled = IsStorageResetEnabled();
            Rect toggleRect = new Rect(row.xMax - 14f - 52f, row.y + (row.height - 32f) * 0.5f, 52f, 32f);
            bool newValue = MD3Widgets.MD3ToggleSwitch(toggleRect, enabled, 5201, MD3Theme.SurfaceContainerHigh);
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
            MD3Widgets.DrawSurfaceTile(previewRect, MD3Theme.SurfaceContainerHigh, 10f);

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

    }
}
