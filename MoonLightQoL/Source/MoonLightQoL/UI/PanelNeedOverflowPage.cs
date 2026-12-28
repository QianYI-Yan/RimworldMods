using System;
using System.Collections.Generic;
using System.Globalization;
using MoonLightQoL.NeedOverflow;
using MoonLightQoL.UiKit.Core;
using RimWorld;
using UnityEngine;
using Verse;

namespace MoonLightQoL.UI
{
    public partial class MoonLightQoLPanel
    {
        private static readonly string[] NeedOverflowSubTabKeys =
        {
            "MLQ.NboTabSettings",
            "MLQ.NboTabQol"
        };

        private static readonly string[] NboCategoryKeys =
        {
            "MLQ.NboCatOverflow",
            "MLQ.NboCatFood",
            "MLQ.NboCatRate",
            "MLQ.NboCatMembership",
            "MLQ.NboCatDisabling"
        };

        private static readonly string[] NboMembershipLabelKeys =
        {
            "MLQ.NboMemberAllowColonists",
            "MLQ.NboMemberAllowColonySlaves",
            "MLQ.NboMemberAllowColonyGuests",
            "MLQ.NboMemberAllowColonyPrisoners",
            "MLQ.NboMemberAllowOtherHumans",
            "MLQ.NboMemberAllowPlayerAnimals",
            "MLQ.NboMemberAllowWildAnimals",
            "MLQ.NboMemberAllowOtherAnimals",
            "MLQ.NboMemberAllowPlayerMutants",
            "MLQ.NboMemberAllowOtherMutants",
            "MLQ.NboMemberAllowPlayerOthers",
            "MLQ.NboMemberAllowOthers"
        };

        private const float NboCardPadding = 14f;
        private const float NboRowGap = 8f;
        private const float NboToggleRowHeight = 44f;
        private const float NboSliderRowHeight = 66f;
        private const float NboPlainSliderRowHeight = 52f;
        private const float NboSectionHeaderGap = 12f;

        private int needOverflowSubTabIndex;
        private int nboCategoryIndex;
        private Vector2 nboCategoryScrollPosition;
        private Vector2 nboDetailScrollPosition;
        private bool nboHealthStatsExpanded;

        private void DrawNeedOverflowPage(Rect rect)
        {
            if (!NeedOverflowBridge.IsAvailable)
            {
                return;
            }
            NeedOverflowBridge.EnsureSnapshot();

            float y = rect.y;
            DrawPageTitleWithInfo(new Rect(rect.x, y, rect.width, PageTitleHeight), "MLQ.NboTitle", "MLQ.NboDetailTip");
            y += PageTitleHeight + 4f;
            y += UiText.DrawWrappedCaption(rect.x, y, rect.width, "MLQ.NboDesc".Translate()) + 8f;

            Rect tabRow = new Rect(rect.x, y, rect.width, 34f);
            int newTab = DrawSubTabStrip(tabRow, NeedOverflowSubTabKeys, needOverflowSubTabIndex, 78100);
            if (newTab != needOverflowSubTabIndex)
            {
                NeedOverflowBridge.FlushPendingSaves(force: true);
                needOverflowSubTabIndex = newTab;
            }
            y += tabRow.height + 10f;

            Rect body = new Rect(rect.x, y, rect.width, Mathf.Max(0f, rect.yMax - y));
            if (body.height <= 12f)
            {
                return;
            }
            if (needOverflowSubTabIndex == 0)
            {
                DrawNboSettings(body);
            }
            else
            {
                DrawNboQolPlaceholder(body);
            }
        }

        private void DrawNboSettings(Rect body)
        {
            int categoryCount = NboCategoryKeys.Length;
            nboCategoryIndex = Mathf.Clamp(nboCategoryIndex, 0, categoryCount - 1);
            if (body.width >= TwoColumnBreakpoint)
            {
                float leftWidth = Mathf.Clamp(body.width * 0.24f, 188f, 244f);
                Rect leftRect = new Rect(body.x, body.y, leftWidth, body.height);
                Rect detailRect = new Rect(leftRect.xMax + 12f, body.y, Mathf.Max(1f, body.width - leftWidth - 12f), body.height);
                DrawNboCategoryList(leftRect);
                DrawNboDetailCard(detailRect);
            }
            else
            {
                float barHeight = MeasureNboCategoryBarHeight(body.width, categoryCount);
                Rect barRect = new Rect(body.x, body.y, body.width, barHeight);
                DrawNboCategoryBar(barRect, categoryCount);
                Rect detailRect = new Rect(body.x, barRect.yMax + 10f, body.width, Mathf.Max(0f, body.yMax - barRect.yMax - 10f));
                if (detailRect.height > 12f)
                {
                    DrawNboDetailCard(detailRect);
                }
            }
        }

        private void DrawNboCategoryList(Rect rect)
        {
            UiWidgets.DrawCard(rect, UiTheme.SurfaceContainer, 12f);
            float pad = 12f;
            float buttonHeight = 38f;
            float gap = 8f;
            int count = NboCategoryKeys.Length;
            float contentHeight = pad * 2f + count * buttonHeight + (count - 1) * gap;
            Rect viewRect = rect.ContractedBy(1f);
            if (contentHeight > viewRect.height + 0.5f)
            {
                float contentWidth = Mathf.Max(1f, viewRect.width - ScrollbarReserve);
                UiWidgets.BeginScrollView(viewRect, ref nboCategoryScrollPosition, new Rect(0f, 0f, contentWidth, contentHeight), 78120);
                try
                {
                    DrawNboCategoryListContent(new Rect(0f, 0f, contentWidth, contentHeight), pad, buttonHeight, gap);
                }
                finally
                {
                    UiWidgets.EndScrollView(viewRect, ref nboCategoryScrollPosition, contentHeight, 78120, 8f);
                }
            }
            else
            {
                DrawNboCategoryListContent(new Rect(viewRect.x, viewRect.y, viewRect.width, viewRect.height), pad, buttonHeight, gap);
            }
        }

        private void DrawNboCategoryListContent(Rect area, float pad, float buttonHeight, float gap)
        {
            float x = area.x + pad;
            float y = area.y + pad;
            float width = Mathf.Max(60f, area.width - pad * 2f);
            for (int i = 0; i < NboCategoryKeys.Length; i++)
            {
                Rect buttonRect = new Rect(x, y, width, buttonHeight);
                if (UiWidgets.Button(buttonRect, NboCategoryKeys[i].Translate(), i == nboCategoryIndex, 78130 + i))
                {
                    if (i != nboCategoryIndex)
                    {
                        nboCategoryIndex = i;
                        nboDetailScrollPosition = Vector2.zero;
                    }
                }
                y += buttonHeight + gap;
            }
        }

        private static float MeasureNboCategoryBarHeight(float width, int count)
        {
            int columns = width >= 520f ? 3 : 2;
            int rows = Mathf.Max(1, (count + columns - 1) / columns);
            return rows * 32f + (rows - 1) * 8f;
        }

        private void DrawNboCategoryBar(Rect rect, int count)
        {
            int columns = rect.width >= 520f ? 3 : 2;
            int rows = Mathf.Max(1, (count + columns - 1) / columns);
            float gap = 8f;
            float buttonWidth = Mathf.Max(80f, (rect.width - gap * (columns - 1)) / columns);
            float buttonHeight = 32f;
            for (int i = 0; i < count; i++)
            {
                int row = i / columns;
                int col = i % columns;
                Rect buttonRect = new Rect(rect.x + col * (buttonWidth + gap), rect.y + row * (buttonHeight + gap), buttonWidth, buttonHeight);
                if (UiWidgets.Button(buttonRect, NboCategoryKeys[i].Translate(), i == nboCategoryIndex, 78140 + i))
                {
                    if (i != nboCategoryIndex)
                    {
                        nboCategoryIndex = i;
                        nboDetailScrollPosition = Vector2.zero;
                    }
                }
            }
        }

        private void DrawNboDetailCard(Rect rect)
        {
            UiWidgets.DrawCard(rect, UiTheme.SurfaceContainer, 12f);
            Rect viewRect = rect.ContractedBy(NboCardPadding);
            if (viewRect.width <= 20f || viewRect.height <= 12f)
            {
                return;
            }
            float contentWidth = Mathf.Max(80f, viewRect.width - ScrollbarReserve);
            float contentHeight = Mathf.Max(viewRect.height - 1f, MeasureNboCategoryContent(nboCategoryIndex, contentWidth));
            UiWidgets.BeginScrollView(viewRect, ref nboDetailScrollPosition, new Rect(0f, 0f, contentWidth, contentHeight), 78150 + nboCategoryIndex);
            try
            {
                DrawNboCategoryContent(nboCategoryIndex, new Rect(0f, 0f, contentWidth, contentHeight));
            }
            finally
            {
                UiWidgets.EndScrollView(viewRect, ref nboDetailScrollPosition, contentHeight, 78150 + nboCategoryIndex, 8f);
            }
        }

        private float MeasureNboCategoryContent(int category, float width)
        {
            float y = MeasureNboSectionHeader(category, width);
            switch (category)
            {
                case 0:
                    {
                        IReadOnlyList<Type> types = NeedOverflowBridge.OverflowTypes;
                        for (int i = 0; i < types.Count; i++)
                        {
                            float raw = NeedOverflowBridge.GetOverflowRaw(types[i]);
                            bool enabled = raw >= 0f;
                            y += (enabled ? NboSliderRowHeight : NboToggleRowHeight) + NboRowGap;
                        }
                        break;
                    }
                case 1:
                    {
                        for (int i = 0; i < NeedOverflowBridge.FoodStatCount; i++)
                        {
                            y += MeasureFoodStatRow(i) + NboRowGap;
                        }
                        y += MeasureHealthStatsReadOnly(width) + NboRowGap;
                        break;
                    }
                case 2:
                    {
                        for (int slot = 0; slot < NeedOverflowBridge.DrainSlotCount; slot++)
                        {
                            if (!NeedOverflowBridge.IsDrainSlotAvailable(slot))
                            {
                                continue;
                            }
                            y += 28f;
                            for (int stat = 0; stat < 2; stat++)
                            {
                                float raw = NeedOverflowBridge.GetDrainStat(slot, stat);
                                NeedOverflowBridge.DecodeBoolValue(raw, out bool enabled, out _);
                                y += (enabled ? NboSliderRowHeight : NboToggleRowHeight) + NboRowGap;
                            }
                        }
                        break;
                    }
                case 3:
                    {
                        for (int i = 0; i < NeedOverflowBridge.MembershipCount; i++)
                        {
                            if (!NeedOverflowBridge.IsMembershipVisible(i))
                            {
                                continue;
                            }
                            y += NboToggleRowHeight + NboRowGap;
                        }
                        break;
                    }
                case 4:
                    {
                        for (int i = 0; i < NeedOverflowBridge.DisablingTypeCount; i++)
                        {
                            if (!IsNboDisablingTypeVisible(i))
                            {
                                continue;
                            }
                            y += NboToggleRowHeight + (NeedOverflowBridge.IsDisablingEnabled(i) ? 8f + 32f : 0f) + NboRowGap;
                        }
                        break;
                    }
            }
            return y;
        }

        private float MeasureNboSectionHeader(int category, float width)
        {
            string descKey;
            switch (category)
            {
                case 0: descKey = "MLQ.NboCatOverflowDesc"; break;
                case 1: descKey = "MLQ.NboCatFoodDesc"; break;
                case 2: descKey = "MLQ.NboCatRateDesc"; break;
                case 3: descKey = "MLQ.NboCatMembershipDesc"; break;
                default: descKey = "MLQ.NboCatDisablingDesc"; break;
            }
            return 28f + UiText.CalcCaptionHeight(descKey.Translate(), width) + NboSectionHeaderGap;
        }

        private void DrawNboCategoryContent(int category, Rect content)
        {
            float width = content.width;
            float y = content.y;
            string titleKey;
            string descKey;
            switch (category)
            {
                case 0:
                    titleKey = "MLQ.NboCatOverflow";
                    descKey = "MLQ.NboCatOverflowDesc";
                    break;
                case 1:
                    titleKey = "MLQ.NboCatFood";
                    descKey = "MLQ.NboCatFoodDesc";
                    break;
                case 2:
                    titleKey = "MLQ.NboCatRate";
                    descKey = "MLQ.NboCatRateDesc";
                    break;
                case 3:
                    titleKey = "MLQ.NboCatMembership";
                    descKey = "MLQ.NboCatMembershipDesc";
                    break;
                default:
                    titleKey = "MLQ.NboCatDisabling";
                    descKey = "MLQ.NboCatDisablingDesc";
                    break;
            }
            UiText.DrawSectionTitle(new Rect(content.x, y, width, 26f), titleKey.Translate());
            y += 28f;
            float descHeight = UiText.CalcCaptionHeight(descKey.Translate(), width);
            UiText.DrawWrappedCaption(new Rect(content.x, y, width, descHeight), descKey.Translate());
            y += descHeight + NboSectionHeaderGap;

            switch (category)
            {
                case 0:
                    DrawNboOverflowCategory(content.x, ref y, width);
                    break;
                case 1:
                    DrawNboFoodCategory(content.x, ref y, width);
                    break;
                case 2:
                    DrawNboRateCategory(content.x, ref y, width);
                    break;
                case 3:
                    DrawNboMembershipCategory(content.x, ref y, width);
                    break;
                default:
                    DrawNboDisablingCategory(content.x, ref y, width);
                    break;
            }
        }

        private void DrawNboOverflowCategory(float x, ref float y, float width)
        {
            IReadOnlyList<Type> types = NeedOverflowBridge.OverflowTypes;
            for (int i = 0; i < types.Count; i++)
            {
                Type type = types[i];
                float raw = NeedOverflowBridge.GetOverflowRaw(type);
                bool enabled = raw >= 0f;
                float level = enabled ? raw : Mathf.Max(1f, -raw - 1f);
                float rowHeight = enabled ? NboSliderRowHeight : NboToggleRowHeight;
                Rect row = new Rect(x, y, width, rowHeight);
                UiWidgets.DrawSurfaceTile(row, UiTheme.SurfaceContainerHigh, 10f);
                float innerX = row.x + 12f;
                float innerWidth = Mathf.Max(40f, row.width - 24f);
                float toggleWidth = NboToggleWidth(innerWidth);
                float labelWidth = Mathf.Max(40f, innerWidth - toggleWidth - 12f);
                string label = NeedOverflowBridge.GetNeedDisplayName(type);
                float labelHeight = CalcWrappedHeight(label, labelWidth);
                float topY = row.y + 7f;
                DrawWrappedText(new Rect(innerX, topY + (30f - labelHeight) * 0.5f, labelWidth, labelHeight), label, UiTheme.OnSurface, GameFont.Small);
                Rect toggleRect = new Rect(row.xMax - 12f - toggleWidth, topY, toggleWidth, 30f);
                bool newEnabled = UiWidgets.ToggleSwitch(toggleRect, enabled, 782000 + i * 4, UiTheme.SurfaceContainerHigh, "MLQ.ToggleOn".Translate(), "MLQ.ToggleOff".Translate());
                if (newEnabled != enabled)
                {
                    level = Mathf.Max(1f, level);
                    NeedOverflowBridge.SetOverflowRaw(type, newEnabled ? level : -level - 1f);
                    enabled = newEnabled;
                }
                if (enabled)
                {
                    float sliderWidth = Mathf.Max(60f, innerWidth - 76f);
                    Rect sliderRect = new Rect(innerX, row.y + 38f, sliderWidth, 20f);
                    float pos = Mathf.Clamp(Mathf.Log10(Mathf.Max(1f, level)), 0f, 2.002f);
                    float newPos = UiWidgets.Slider(sliderRect, pos, 0f, 2.002f, 782001 + i * 4);
                    if (Mathf.Abs(newPos - pos) > 0.0001f)
                    {
                        float newLevel = RoundLevel(Mathf.Max(1f, Mathf.Pow(10f, newPos)));
                        NeedOverflowBridge.SetOverflowRaw(type, newLevel);
                        level = newLevel;
                    }
                    DrawLabelVerticallyCentered(
                        new Rect(row.xMax - 12f - 70f, row.y + 38f, 70f, 20f),
                        (level * 100f).ToString("0.#", CultureInfo.InvariantCulture) + "%",
                        UiTheme.OnSurfaceVariant,
                        TextAnchor.MiddleRight,
                        GameFont.Tiny);
                }
                y += rowHeight + NboRowGap;
            }
        }

        private float MeasureFoodStatRow(int index)
        {
            switch (index)
            {
                case 0:
                    return NboPlainSliderRowHeight;
                case 1:
                    NeedOverflowBridge.DecodeBoolValue(NeedOverflowBridge.GetFoodStat(1), out bool enabled, out _);
                    return enabled ? NboSliderRowHeight : NboToggleRowHeight;
                default:
                    return NboPlainSliderRowHeight;
            }
        }

        private void DrawNboFoodCategory(float x, ref float y, float width)
        {
            for (int i = 0; i < NeedOverflowBridge.FoodStatCount; i++)
            {
                float rowHeight = MeasureFoodStatRow(i);
                Rect row = new Rect(x, y, width, rowHeight);
                UiWidgets.DrawSurfaceTile(row, UiTheme.SurfaceContainerHigh, 10f);
                float innerX = row.x + 12f;
                float innerWidth = Mathf.Max(40f, row.width - 24f);
                string label = ("MLQ.NboFood" + FoodStatKeySuffix(i)).Translate();
                if (i == 1)
                {
                    float raw = NeedOverflowBridge.GetFoodStat(i);
                    NeedOverflowBridge.DecodeBoolValue(raw, out bool enabled, out float level);
                    float toggleWidth = NboToggleWidth(innerWidth);
                    float labelWidth = Mathf.Max(40f, innerWidth - toggleWidth - 12f);
                    float labelHeight = CalcWrappedHeight(label, labelWidth);
                    DrawWrappedText(new Rect(innerX, row.y + 7f + (30f - labelHeight) * 0.5f, labelWidth, labelHeight), label, UiTheme.OnSurface, GameFont.Small);
                    bool newEnabled = UiWidgets.ToggleSwitch(
                        new Rect(row.xMax - 12f - toggleWidth, row.y + 7f, toggleWidth, 30f),
                        enabled,
                        782200 + i * 4,
                        UiTheme.SurfaceContainerHigh,
                        "MLQ.ToggleOn".Translate(),
                        "MLQ.ToggleOff".Translate());
                    level = Mathf.Max(0.5f, level);
                    if (newEnabled != enabled)
                    {
                        NeedOverflowBridge.SetFoodStat(i, NeedOverflowBridge.EncodeBoolValue(newEnabled, level));
                        enabled = newEnabled;
                    }
                    if (enabled)
                    {
                        float sliderWidth = Mathf.Max(60f, innerWidth - 76f);
                        float pos = Mathf.Clamp(Mathf.Log10(Mathf.Max(0.5f, level)), -0.301023f, 1f);
                        float newPos = UiWidgets.Slider(new Rect(innerX, row.y + 38f, sliderWidth, 20f), pos, -0.301023f, 1f, 782201 + i * 4);
                        if (Mathf.Abs(newPos - pos) > 0.0001f)
                        {
                            level = Mathf.Clamp(newPos <= -0.3009f ? 0.5f : Mathf.Pow(10f, newPos), 0.5f, 10f);
                            NeedOverflowBridge.SetFoodStat(i, NeedOverflowBridge.EncodeBoolValue(true, RoundLevel(level)));
                        }
                        DrawLabelVerticallyCentered(
                            new Rect(row.xMax - 12f - 70f, row.y + 38f, 70f, 20f),
                            (level * 100f).ToString("0.#", CultureInfo.InvariantCulture) + "%",
                            UiTheme.OnSurfaceVariant,
                            TextAnchor.MiddleRight,
                            GameFont.Tiny);
                    }
                }
                else
                {
                    float raw = NeedOverflowBridge.GetFoodStat(i);
                    float value;
                    float sliderMin;
                    float sliderMax;
                    float pos;
                    bool logSlider = i == 0 || i == 4;
                    if (i == 0)
                    {
                        value = Mathf.Max(0f, raw);
                        sliderMin = -2.002f;
                        sliderMax = 2.002f;
                        pos = value <= 0f ? sliderMin : Mathf.Clamp(Mathf.Log10(value), sliderMin, sliderMax);
                    }
                    else if (i == 4)
                    {
                        value = Mathf.Max(1f, raw);
                        sliderMin = 0f;
                        sliderMax = 2.002f;
                        pos = Mathf.Clamp(Mathf.Log10(value), sliderMin, sliderMax);
                    }
                    else
                    {
                        value = Mathf.Clamp01(raw);
                        sliderMin = 0f;
                        sliderMax = 1f;
                        pos = value;
                    }
                    float labelHeight = CalcWrappedHeight(label, innerWidth);
                    DrawWrappedText(new Rect(innerX, row.y + 6f, innerWidth, labelHeight), label, UiTheme.OnSurface, GameFont.Small);
                    float sliderWidth = Mathf.Max(60f, innerWidth - 76f);
                    float newPos = UiWidgets.Slider(new Rect(innerX, row.y + rowHeight - 28f, sliderWidth, 20f), pos, sliderMin, sliderMax, 782230 + i * 4);
                    if (Mathf.Abs(newPos - pos) > 0.0001f)
                    {
                        if (i == 0)
                        {
                            value = newPos <= -2.0019f ? 0f : Mathf.Clamp(Mathf.Pow(10f, newPos), 0f, 100f);
                        }
                        else if (i == 4)
                        {
                            value = Mathf.Max(1f, Mathf.Pow(10f, newPos));
                        }
                        else
                        {
                            value = Mathf.Clamp01(newPos);
                        }
                        NeedOverflowBridge.SetFoodStat(i, RoundLevel(value));
                    }
                    string display = i == 0
                        ? value.ToString("0.###", CultureInfo.InvariantCulture)
                        : (value * 100f).ToString("0.#", CultureInfo.InvariantCulture) + "%";
                    DrawLabelVerticallyCentered(
                        new Rect(row.xMax - 12f - 70f, row.y + rowHeight - 28f, 70f, 20f),
                        display,
                        UiTheme.OnSurfaceVariant,
                        TextAnchor.MiddleRight,
                        GameFont.Tiny);
                }
                y += rowHeight + NboRowGap;
            }
            DrawNboHealthStatsReadOnly(x, ref y, width);
        }

        private static string FoodStatKeySuffix(int index)
        {
            switch (index)
            {
                case 0: return "OverflowBonus";
                case 1: return "DisableEating";
                case 2: return "NonHumanMult";
                case 3: return "GourmandMult";
                default: return "ShowHediffLvl";
            }
        }

        private float MeasureHealthStatsReadOnly(float width)
        {
            float height = 40f;
            if (!nboHealthStatsExpanded)
            {
                return height;
            }
            string text = BuildNboHealthStatsReadOnlyText();
            return height + 8f + UiText.CalcCaptionHeight(text, width - 24f) + 12f;
        }

        private void DrawNboHealthStatsReadOnly(float x, ref float y, float width)
        {
            float height = MeasureHealthStatsReadOnly(width);
            Rect tile = new Rect(x, y, width, height);
            UiWidgets.DrawSurfaceTile(tile, UiTheme.SurfaceContainerHigh, 10f);
            string label = "MLQ.NboHealthStatsReadOnly".Translate();
            if (UiWidgets.Button(new Rect(tile.x + 10f, tile.y + 5f, Mathf.Max(80f, tile.width - 20f), 30f), label + (nboHealthStatsExpanded ? " ▾" : " ▸"), false, 782260))
            {
                nboHealthStatsExpanded = !nboHealthStatsExpanded;
            }
            if (nboHealthStatsExpanded)
            {
                string text = BuildNboHealthStatsReadOnlyText();
                UiText.DrawWrappedCaption(
                    new Rect(tile.x + 12f, tile.y + 46f, Mathf.Max(20f, tile.width - 24f), Mathf.Max(1f, tile.height - 58f)),
                    text);
            }
            y += height + NboRowGap;
        }

        private static string BuildNboHealthStatsReadOnlyText()
        {
            float[,] stats = NeedOverflowBridge.GetHealthStatsReadOnlyCopy();
            string[] names = NeedOverflowBridge.GetHealthEffectNames();
            if (stats == null || stats.GetLength(0) == 0)
            {
                return "—";
            }
            List<string> lines = new List<string>();
            int rows = Mathf.Min(stats.GetLength(0), names.Length);
            for (int i = 0; i < rows; i++)
            {
                bool enabled = stats[i, 0] >= 0f;
                lines.Add(names[i] + ": " + (enabled ? "enabled" : "disabled"));
            }
            return string.Join("\n", lines);
        }

        private void DrawNboRateCategory(float x, ref float y, float width)
        {
            for (int slot = 0; slot < NeedOverflowBridge.DrainSlotCount; slot++)
            {
                if (!NeedOverflowBridge.IsDrainSlotAvailable(slot))
                {
                    continue;
                }
                UiText.DrawSectionTitle(
                    new Rect(x, y, width, 26f),
                    "MLQ.NboRateGroup".Translate(NeedOverflowBridge.GetDrainNeedName(slot)));
                y += 28f;
                for (int stat = 0; stat < 2; stat++)
                {
                    float raw = NeedOverflowBridge.GetDrainStat(slot, stat);
                    NeedOverflowBridge.DecodeBoolValue(raw, out bool enabled, out float decodedLevel);
                    float level = Mathf.Clamp(decodedLevel, 0f, 10f);
                    float rowHeight = enabled ? NboSliderRowHeight : NboToggleRowHeight;
                    Rect row = new Rect(x, y, width, rowHeight);
                    UiWidgets.DrawSurfaceTile(row, UiTheme.SurfaceContainerHigh, 10f);
                    float innerX = row.x + 12f;
                    float innerWidth = Mathf.Max(40f, row.width - 24f);
                    float toggleWidth = NboToggleWidth(innerWidth);
                    float labelWidth = Mathf.Max(40f, innerWidth - toggleWidth - 12f);
                    string label = (stat == 0 ? "MLQ.NboDrainFast" : "MLQ.NboDrainSlow").Translate();
                    float labelHeight = CalcWrappedHeight(label, labelWidth);
                    DrawWrappedText(new Rect(innerX, row.y + 7f + (30f - labelHeight) * 0.5f, labelWidth, labelHeight), label, UiTheme.OnSurface, GameFont.Small);
                    bool newEnabled = UiWidgets.ToggleSwitch(
                        new Rect(row.xMax - 12f - toggleWidth, row.y + 7f, toggleWidth, 30f),
                        enabled,
                        782300 + slot * 16 + stat * 4,
                        UiTheme.SurfaceContainerHigh,
                        "MLQ.ToggleOn".Translate(),
                        "MLQ.ToggleOff".Translate());
                    if (newEnabled != enabled)
                    {
                        level = Mathf.Max(0f, level);
                        NeedOverflowBridge.SetDrainStat(slot, stat, NeedOverflowBridge.EncodeBoolValue(newEnabled, level));
                        enabled = newEnabled;
                    }
                    if (enabled)
                    {
                        float sliderWidth = Mathf.Max(60f, innerWidth - 76f);
                        float pos = level <= 0f ? -2.002f : Mathf.Clamp(Mathf.Log10(level), -2.002f, 1f);
                        float newPos = UiWidgets.Slider(
                            new Rect(innerX, row.y + 38f, sliderWidth, 20f),
                            pos,
                            -2.002f,
                            1f,
                            782301 + slot * 16 + stat * 4);
                        if (Mathf.Abs(newPos - pos) > 0.0001f)
                        {
                            level = newPos <= -2.0019f ? 0f : Mathf.Clamp(Mathf.Pow(10f, newPos), 0f, 10f);
                            NeedOverflowBridge.SetDrainStat(slot, stat, NeedOverflowBridge.EncodeBoolValue(true, RoundLevel(level)));
                        }
                        DrawLabelVerticallyCentered(
                            new Rect(row.xMax - 12f - 70f, row.y + 38f, 70f, 20f),
                            (level * 100f).ToString("0.#", CultureInfo.InvariantCulture) + "%",
                            UiTheme.OnSurfaceVariant,
                            TextAnchor.MiddleRight,
                            GameFont.Tiny);
                    }
                    y += rowHeight + NboRowGap;
                }
            }
        }

        private void DrawNboMembershipCategory(float x, ref float y, float width)
        {
            for (int i = 0; i < NeedOverflowBridge.MembershipCount; i++)
            {
                if (!NeedOverflowBridge.IsMembershipVisible(i))
                {
                    continue;
                }
                Rect row = new Rect(x, y, width, NboToggleRowHeight);
                UiWidgets.DrawSurfaceTile(row, UiTheme.SurfaceContainerHigh, 10f);
                float innerX = row.x + 12f;
                float innerWidth = Mathf.Max(40f, row.width - 24f);
                float toggleWidth = NboToggleWidth(innerWidth);
                float labelWidth = Mathf.Max(40f, innerWidth - toggleWidth - 12f);
                string key = i >= 0 && i < NboMembershipLabelKeys.Length ? NboMembershipLabelKeys[i] : string.Empty;
                string name = NeedOverflowBridge.GetMembershipName(i);
                string label = string.IsNullOrEmpty(key) ? name : key.Translate();
                float labelHeight = CalcWrappedHeight(label, labelWidth);
                DrawWrappedText(new Rect(innerX, row.y + 7f + (30f - labelHeight) * 0.5f, labelWidth, labelHeight), label, UiTheme.OnSurface, GameFont.Small);
                bool value = NeedOverflowBridge.GetMembership(i);
                bool newValue = UiWidgets.ToggleSwitch(
                    new Rect(row.xMax - 12f - toggleWidth, row.y + 7f, toggleWidth, 30f),
                    value,
                    782500 + i * 4,
                    UiTheme.SurfaceContainerHigh,
                    "MLQ.ToggleOn".Translate(),
                    "MLQ.ToggleOff".Translate());
                if (newValue != value)
                {
                    NeedOverflowBridge.SetMembership(i, newValue);
                }
                y += NboToggleRowHeight + NboRowGap;
            }
        }

        private bool IsNboDisablingTypeVisible(int index)
        {
            string typeName = NeedOverflowBridge.GetDisablingTypeName(index);
            return typeName != "Gene" || ModsConfig.BiotechActive;
        }

        private void DrawNboDisablingCategory(float x, ref float y, float width)
        {
            for (int i = 0; i < NeedOverflowBridge.DisablingTypeCount; i++)
            {
                if (!IsNboDisablingTypeVisible(i))
                {
                    continue;
                }
                bool enabled = NeedOverflowBridge.IsDisablingEnabled(i);
                float blockHeight = NboToggleRowHeight + (enabled ? 8f + 32f : 0f);
                Rect row = new Rect(x, y, width, NboToggleRowHeight);
                UiWidgets.DrawSurfaceTile(row, UiTheme.SurfaceContainerHigh, 10f);
                float innerX = row.x + 12f;
                float innerWidth = Mathf.Max(40f, row.width - 24f);
                float toggleWidth = NboToggleWidth(innerWidth);
                float labelWidth = Mathf.Max(40f, innerWidth - toggleWidth - 12f);
                string label = "MLQ.NboDisablingRow".Translate(NeedOverflowBridge.GetDisablingTypeName(i));
                float labelHeight = CalcWrappedHeight(label, labelWidth);
                DrawWrappedText(new Rect(innerX, row.y + 7f + (30f - labelHeight) * 0.5f, labelWidth, labelHeight), label, UiTheme.OnSurface, GameFont.Small);
                bool newEnabled = UiWidgets.ToggleSwitch(
                    new Rect(row.xMax - 12f - toggleWidth, row.y + 7f, toggleWidth, 30f),
                    enabled,
                    782700 + i * 8,
                    UiTheme.SurfaceContainerHigh,
                    "MLQ.ToggleOn".Translate(),
                    "MLQ.ToggleOff".Translate());
                string text = NeedOverflowBridge.GetDisablingText(i);
                if (newEnabled != enabled)
                {
                    NeedOverflowBridge.SetDisabling(i, newEnabled, text);
                    enabled = newEnabled;
                }
                if (enabled)
                {
                    Rect fieldRect = new Rect(innerX, row.y + NboToggleRowHeight + 8f, innerWidth, 32f);
                    string newText = UiWidgets.TextField(fieldRect, text ?? string.Empty, 782701 + i * 8, true, "MLQ.NboDisablingHint".Translate());
                    if (!string.Equals(newText, text, StringComparison.Ordinal))
                    {
                        NeedOverflowBridge.SetDisabling(i, true, newText);
                    }
                }
                y += blockHeight + NboRowGap;
            }
        }

        private static float NboToggleWidth(float innerWidth)
        {
            return Mathf.Min(UiTheme.ToggleReserveWidth, Mathf.Max(52f, innerWidth * 0.25f));
        }

        private static float RoundLevel(float value)
        {
            return Mathf.Max(0f, Mathf.Round(value * 100f) / 100f);
        }

        private void DrawNboQolPlaceholder(Rect body)
        {
            float y = body.y;
            Rect card = new Rect(body.x, y, body.width, Mathf.Min(190f, Mathf.Max(120f, body.height)));
            UiWidgets.DrawCard(card, UiTheme.SurfaceContainer, 12f);
            float pad = 20f;
            float innerWidth = Mathf.Max(60f, card.width - pad * 2f);
            float cy = card.y + pad;
            UiText.DrawSectionTitle(new Rect(card.x + pad, cy, innerWidth, 28f), "MLQ.NboQolPlaceholderTitle".Translate());
            cy += 34f;
            string text = "MLQ.NboQolPlaceholderBody".Translate();
            float h = UiText.CalcCaptionHeight(text, innerWidth);
            UiText.DrawWrappedCaption(new Rect(card.x + pad, cy, innerWidth, h), text);
        }
    }
}
