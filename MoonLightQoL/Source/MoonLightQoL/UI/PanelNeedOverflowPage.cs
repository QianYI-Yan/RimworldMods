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
            "MLQ.NboCatRate",
            "MLQ.NboCatFood",
            "MLQ.NboCatScope"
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
        private const float NboSectionHeaderGap = 12f;
        private const float NboLogFiniteMax = 2.0f;
        private const float NboLogInfPos = 2.002f;
        private const float NboLogInfThreshold = 2.0015f;

        private int needOverflowSubTabIndex;
        private int nboCategoryIndex;
        private Vector2 nboCategoryScrollPosition;
        private Vector2 nboDetailScrollPosition;
        private bool nboHealthStatsExpanded;
        private string nboHealthStatsCachedText = "—";
        private readonly UiSubPageHost nboSubPageHost = new UiSubPageHost(78160);
        private readonly UiSubPageHost nboDetailSubPageHost = new UiSubPageHost(78170);
        private readonly UiAccordionCard nboHealthStatsAccordion = new UiAccordionCard(782262);
        private readonly UiFlowLayout nboMembershipFlow = new UiFlowLayout(78180, 15f);
        private readonly UiFlowLayout nboOverflowFlow = new UiFlowLayout(78190, 15f);
        private readonly List<UiFlowItem> nboOverflowFlowItems = new List<UiFlowItem>();
        private readonly float[] nboOverflowSlotWidths = new float[3];
        private readonly UiFlowLayout nboFoodFlow = new UiFlowLayout(78195, 15f);
        private readonly List<UiFlowItem> nboFoodFlowItems = new List<UiFlowItem>();
        private readonly float[] nboFoodSlotWidths = new float[3];
        private readonly List<UiFlowItem> nboMembershipFlowItems = new List<UiFlowItem>();
        private readonly List<int> nboMembershipFlowIndices = new List<int>();
        private readonly float[] nboMembershipSlotWidths = new float[2];
        private float nboMembershipFlowHeight;

        private void DrawNeedOverflowPage(Rect rect)
        {
            if (!NeedOverflowBridge.IsAvailable)
            {
                return;
            }
            NeedOverflowBridge.SyncLatestFromSource();

            float y = rect.y;
            DrawPageTitleWithInfo(new Rect(rect.x, y, rect.width, PageTitleHeight), "MLQ.NboTitle", "MLQ.NboDetailTip");
            y += PageTitleHeight + 4f;
            y += UiText.DrawWrappedCaption(rect.x, y, rect.width, "MLQ.NboDesc".Translate()) + 8f;

            Rect tabRow = new Rect(rect.x, y, rect.width, 34f);
            int newTab = UiSubTabs.Draw(tabRow, NeedOverflowSubTabKeys, needOverflowSubTabIndex, 78100);
            if (newTab != needOverflowSubTabIndex)
            {
                NeedOverflowBridge.FlushPendingSaves(force: true);
                FlushNboQolSettings();
                needOverflowSubTabIndex = newTab;
            }
            y += tabRow.height + 10f;

            Rect body = new Rect(rect.x, y, rect.width, Mathf.Max(0f, rect.yMax - y));
            if (body.height <= 12f)
            {
                return;
            }
            nboSubPageHost.Draw(body, needOverflowSubTabIndex, pageRect =>
            {
                if (nboSubPageHost.DisplayedIndex == 0)
                {
                    DrawNboSettings(pageRect);
                }
                else
                {
                    DrawNboQolPage(pageRect);
                }
            });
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

        private static string[] BuildNboCategoryLabels()
        {
            string[] labels = new string[NboCategoryKeys.Length];
            for (int i = 0; i < NboCategoryKeys.Length; i++)
            {
                labels[i] = NboCategoryKeys[i].Translate();
            }
            return labels;
        }

        private static string[] BuildNboCategoryTooltips()
        {
            string[] tips = new string[NboCategoryKeys.Length];
            for (int i = 0; i < NboCategoryKeys.Length; i++)
            {
                tips[i] = (NboCategoryKeys[i] + "Desc").Translate();
            }
            return tips;
        }

        private void DrawNboCategoryList(Rect rect)
        {
            UiWidgets.DrawCard(rect, UiTheme.SurfaceContainer);
            int newIndex = UiMasterDetailNav.DrawList(
                rect,
                BuildNboCategoryLabels(),
                nboCategoryIndex,
                78120,
                ref nboCategoryScrollPosition,
                78115,
                40f,
                4f,
                8f,
                BuildNboCategoryTooltips());
            if (newIndex != nboCategoryIndex)
            {
                nboCategoryIndex = newIndex;
                nboDetailScrollPosition = Vector2.zero;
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
            int newIndex = UiMasterDetailNav.DrawGrid(
                rect,
                BuildNboCategoryLabels(),
                nboCategoryIndex,
                columns,
                78220,
                32f,
                8f,
                BuildNboCategoryTooltips());
            if (newIndex != nboCategoryIndex)
            {
                nboCategoryIndex = newIndex;
                nboDetailScrollPosition = Vector2.zero;
            }
        }

        private void DrawNboDetailCard(Rect rect)
        {
            UiWidgets.DrawCard(rect, UiTheme.SurfaceContainer);
            Rect viewRect = rect.ContractedBy(NboCardPadding);
            if (viewRect.width <= 20f || viewRect.height <= 12f)
            {
                return;
            }
            nboDetailSubPageHost.Draw(viewRect, nboCategoryIndex, pageRect =>
            {
                int displayedCategory = nboDetailSubPageHost.DisplayedIndex;
                float contentWidth = Mathf.Max(80f, pageRect.width - ScrollbarReserve);
                float contentHeight = Mathf.Max(pageRect.height - 1f, MeasureNboCategoryContent(displayedCategory, contentWidth));
                float maxScroll = Mathf.Max(0f, contentHeight - pageRect.height);
                nboDetailScrollPosition.x = 0f;
                nboDetailScrollPosition.y = Mathf.Clamp(nboDetailScrollPosition.y, 0f, maxScroll);
                int scrollId = 78150 + displayedCategory;
                UiWidgets.BeginScrollView(pageRect, ref nboDetailScrollPosition, new Rect(0f, 0f, contentWidth, contentHeight), scrollId);
                try
                {
                    DrawNboCategoryContent(displayedCategory, new Rect(0f, 0f, contentWidth, contentHeight));
                }
                finally
                {
                    UiWidgets.EndScrollView(pageRect, ref nboDetailScrollPosition, contentHeight, scrollId, 8f);
                }
            });
        }

        private float MeasureNboCategoryContent(int category, float width)
        {
            float y = MeasureNboSectionHeader(category, width);
            switch (category)
            {
                case 0:
                    {
                        IReadOnlyList<Type> types = NeedOverflowBridge.OverflowTypes;
                        int cols = UiFlowLayout.ComputeResponsiveColumns(width, 380f, NboRowGap, 1, 3);
                        UiFlowLayout.ComputeColumns(width, cols, NboRowGap, null, null, nboOverflowSlotWidths);
                        float slotW = nboOverflowSlotWidths[0];
                        nboOverflowFlowItems.Clear();
                        for (int i = 0; i < types.Count; i++)
                        {
                            float raw = NeedOverflowBridge.GetOverflowRaw(types[i]);
                            bool enabled = raw >= 0f;
                            string label = NeedOverflowBridge.GetNeedDisplayName(types[i]);
                            nboOverflowFlowItems.Add(new UiFlowItem(UiSettingsRows.MeasureToggleSliderRow(slotW, label, null, enabled)));
                        }
                        nboOverflowFlow.Update(width, cols, nboOverflowFlowItems, NboRowGap);
                        y += nboOverflowFlow.EffectiveHeight + NboRowGap;
                        break;
                    }
                case 1:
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
                                string label = (stat == 0 ? "MLQ.NboDrainFast" : "MLQ.NboDrainSlow").Translate();
                                y += UiSettingsRows.MeasureToggleSliderRow(width, label, null, enabled) + NboRowGap;
                            }
                        }
                        break;
                    }
                case 2:
                    {
                        for (int i = 0; i < NeedOverflowBridge.FoodStatCount; i++)
                        {
                            y += MeasureNboFoodStatRow(i, width) + NboRowGap;
                        }
                        y += MeasureHealthStatsReadOnly(width) + NboRowGap;
                        break;
                    }
                case 3:
                    {
                        UpdateNboMembershipFlow(width);
                        y += nboMembershipFlowHeight + NboRowGap + 12f;
                        for (int i = 0; i < NeedOverflowBridge.DisablingTypeCount; i++)
                        {
                            if (!IsNboDisablingTypeVisible(i))
                            {
                                continue;
                            }
                            y += MeasureNboDisablingRowHeight(i, width, NeedOverflowBridge.IsDisablingEnabled(i)) + NboRowGap;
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
                case 1: descKey = "MLQ.NboCatRateDesc"; break;
                case 2: descKey = "MLQ.NboCatFoodDesc"; break;
                default: descKey = "MLQ.NboCatScopeDesc"; break;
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
                    titleKey = "MLQ.NboCatRate";
                    descKey = "MLQ.NboCatRateDesc";
                    break;
                case 2:
                    titleKey = "MLQ.NboCatFood";
                    descKey = "MLQ.NboCatFoodDesc";
                    break;
                default:
                    titleKey = "MLQ.NboCatScope";
                    descKey = "MLQ.NboCatScopeDesc";
                    break;
            }
            UiText.DrawSectionTitle(new Rect(content.x, y, width, 26f), titleKey.Translate());
            y += 28f;
            string desc = descKey.Translate();
            float descHeight = UiText.CalcCaptionHeight(desc, width);
            UiText.DrawWrappedCaption(new Rect(content.x, y, width, descHeight), desc);
            UiTooltip.Register(new Rect(content.x, content.y, width, 28f + descHeight), desc);
            y += descHeight + NboSectionHeaderGap;

            switch (category)
            {
                case 0:
                    DrawNboOverflowCategory(content.x, ref y, width);
                    break;
                case 1:
                    DrawNboRateCategory(content.x, ref y, width);
                    break;
                case 2:
                    DrawNboFoodCategory(content.x, ref y, width);
                    break;
                default:
                    DrawNboMembershipCategory(content.x, ref y, width);
                    y += 12f;
                    DrawNboDisablingCategory(content.x, ref y, width);
                    break;
            }
        }

        private void DrawNboOverflowCategory(float x, ref float y, float width)
        {
            IReadOnlyList<Type> types = NeedOverflowBridge.OverflowTypes;
            int cols = UiFlowLayout.ComputeResponsiveColumns(width, 380f, NboRowGap, 1, 3);
            UiFlowLayout.ComputeColumns(width, cols, NboRowGap, null, null, nboOverflowSlotWidths);
            float slotW = nboOverflowSlotWidths[0];
            nboOverflowFlowItems.Clear();
            for (int i = 0; i < types.Count; i++)
            {
                float raw = NeedOverflowBridge.GetOverflowRaw(types[i]);
                bool enabled = raw >= 0f;
                string label = NeedOverflowBridge.GetNeedDisplayName(types[i]);
                nboOverflowFlowItems.Add(new UiFlowItem(UiSettingsRows.MeasureToggleSliderRow(slotW, label, null, enabled)));
            }
            nboOverflowFlow.Update(width, cols, nboOverflowFlowItems, NboRowGap);
            for (int i = 0; i < types.Count; i++)
            {
                Type type = types[i];
                float raw = NeedOverflowBridge.GetOverflowRaw(type);
                bool enabled = raw >= 0f;
                float level = enabled ? raw : -raw - 1f;
                float pos = OverflowLevelToLogPos(level);
                string label = NeedOverflowBridge.GetNeedDisplayName(type);
                Rect drawRect = nboOverflowFlow.DrawRect(i);
                Rect targetRect = nboOverflowFlow.TargetRect(i);
                Rect row = new Rect(x + drawRect.x, y + drawRect.y, drawRect.width, drawRect.height);
                Rect localRow = UiFlowLayout.LocalContentRect(targetRect);
                float oldPos = pos;
                bool oldEnabled = enabled;
                GUI.BeginGroup(row);
                try
                {
                    UiSettingsRows.DrawToggleSliderRow(
                        localRow,
                        label,
                        null,
                        ref enabled,
                        ref pos,
                        782000 + i * 4,
                        782001 + i * 4,
                        786100 + i * 4,
                        0f,
                        NboLogInfPos,
                        FormatNboLogPercent,
                        ParseNboOverflowLogPosition,
                        0f,
                        "MLQ.ToggleOn".Translate(),
                        "MLQ.ToggleOff".Translate(),
                        0f,
                        OverflowLevelToLogPos(1f),
                        "MLQ.SliderResetDefaultTip".Translate());
                }
                finally
                {
                    GUI.EndGroup();
                }
                if (enabled != oldEnabled)
                {
                    float newLevel = OverflowPosToLevel(pos);
                    NeedOverflowBridge.SetOverflowRaw(type, enabled ? newLevel : -newLevel - 1f);
                }
                else if (enabled && Mathf.Abs(pos - oldPos) > 0.0001f)
                {
                    NeedOverflowBridge.SetOverflowRaw(type, OverflowPosToLevel(pos));
                }
                RegisterNboRowTip(row, "MLQ.NboCatOverflowDesc".Translate());
            }
            y += nboOverflowFlow.EffectiveHeight + NboRowGap;
        }

        private static float MeasureNboFoodStatRow(int index, float width)
        {
            string label = ("MLQ.NboFood" + FoodStatKeySuffix(index)).Translate();
            if (index == 1)
            {
                NeedOverflowBridge.DecodeBoolValue(NeedOverflowBridge.GetFoodStat(1), out bool enabled, out _);
                return UiSettingsRows.MeasureToggleSliderRow(width, label, null, enabled);
            }
            return UiSettingsRows.MeasureSliderRow(width, label, null);
        }

        private void DrawNboFoodCategory(float x, ref float y, float width)
        {
            for (int i = 0; i < NeedOverflowBridge.FoodStatCount; i++)
            {
                string label = ("MLQ.NboFood" + FoodStatKeySuffix(i)).Translate();
                float raw = NeedOverflowBridge.GetFoodStat(i);
                if (i == 1)
                {
                    NeedOverflowBridge.DecodeBoolValue(raw, out bool enabled, out float level);
                    float pos = Mathf.Clamp(Mathf.Log10(Mathf.Max(0.5f, level)), -0.301023f, 1f);
                    float rowHeight = UiSettingsRows.MeasureToggleSliderRow(width, label, null, enabled);
                    Rect row = new Rect(x, y, width, rowHeight);
                    bool oldEnabled = enabled;
                    float oldPos = pos;
                    UiSettingsRows.DrawToggleSliderRow(
                        row,
                        label,
                        null,
                        ref enabled,
                        ref pos,
                        782200 + i * 4,
                        782201 + i * 4,
                        786200 + i * 4,
                        -0.301023f,
                        1f,
                        FormatNboFoodRatePercent,
                        ParseNboFoodRateLogPosition,
                        0f,
                        "MLQ.ToggleOn".Translate(),
                        "MLQ.ToggleOff".Translate());
                    if (enabled != oldEnabled)
                    {
                        NeedOverflowBridge.SetFoodStat(i, NeedOverflowBridge.EncodeBoolValue(enabled, RoundLevel(FoodRatePosToLevel(pos))));
                    }
                    else if (enabled && Mathf.Abs(pos - oldPos) > 0.0001f)
                    {
                        NeedOverflowBridge.SetFoodStat(i, NeedOverflowBridge.EncodeBoolValue(true, RoundLevel(FoodRatePosToLevel(pos))));
                    }
                    RegisterNboRowTip(row, "MLQ.NboCatFoodDesc".Translate());
                    y += rowHeight + NboRowGap;
                    continue;
                }

                float rowHeightLinear = UiSettingsRows.MeasureSliderRow(width, label, null);
                Rect rowLinear = new Rect(x, y, width, rowHeightLinear);
                if (i == 0)
                {
                    float pos = FoodBonusValueToLogPos(raw);
                    float dfltPos = FoodBonusValueToLogPos(NeedOverflowBridge.GetDefaultFoodStat(i));
                    float newPos = UiSettingsRows.DrawSliderRow(
                        rowLinear,
                        label,
                        null,
                        pos,
                        -2.002f,
                        NboLogInfPos,
                        782230 + i * 4,
                        786230 + i * 4,
                        FormatNboFoodBonusPercent,
                        ParseNboFoodBonusLogPosition,
                        0f,
                        UiSettingsRows.SliderHeight,
                        dfltPos,
                        "MLQ.SliderResetDefaultTip".Translate());
                    if (Mathf.Abs(newPos - pos) > 0.0001f)
                    {
                        NeedOverflowBridge.SetFoodStat(i, FoodBonusPosToValue(newPos));
                    }
                }
                else if (i == 4)
                {
                    float pos = FoodHediffValueToLogPos(raw);
                    float dfltPos = FoodHediffValueToLogPos(NeedOverflowBridge.GetDefaultFoodStat(i));
                    float newPos = UiSettingsRows.DrawSliderRow(
                        rowLinear,
                        label,
                        null,
                        pos,
                        0f,
                        NboLogInfPos,
                        782230 + i * 4,
                        786230 + i * 4,
                        FormatNboFoodHediffPercent,
                        ParseNboFoodHediffLogPosition,
                        0f,
                        UiSettingsRows.SliderHeight,
                        dfltPos,
                        "MLQ.SliderResetDefaultTip".Translate());
                    if (Mathf.Abs(newPos - pos) > 0.0001f)
                    {
                        NeedOverflowBridge.SetFoodStat(i, FoodHediffPosToValue(newPos));
                    }
                }
                else
                {
                    float value = Mathf.Clamp01(raw);
                    float dfltVal = Mathf.Clamp01(NeedOverflowBridge.GetDefaultFoodStat(i));
                    float newValue = UiSettingsRows.DrawSliderRow(
                        rowLinear,
                        label,
                        null,
                        value,
                        0f,
                        1f,
                        782230 + i * 4,
                        786230 + i * 4,
                        FormatNboLinearPercent,
                        ParseNboLinearPercent,
                        0f,
                        UiSettingsRows.SliderHeight,
                        dfltVal,
                        "MLQ.SliderResetDefaultTip".Translate());
                    if (Mathf.Abs(newValue - value) > 0.0001f)
                    {
                        NeedOverflowBridge.SetFoodStat(i, RoundLevel(newValue));
                    }
                }
                RegisterNboRowTip(rowLinear, "MLQ.NboCatFoodDesc".Translate());
                y += rowHeightLinear + NboRowGap;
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

        private float MeasureNboHealthStatsContentHeight(float width)
        {
            if (!nboHealthStatsExpanded)
            {
                return 34f;
            }
            string text = GetNboHealthStatsReadOnlyText();
            return UiText.CalcCaptionHeight(text, Mathf.Max(20f, width - 24f)) + 14f;
        }

        private float MeasureHealthStatsReadOnly(float width)
        {
            float contentHeight = MeasureNboHealthStatsContentHeight(width);
            return nboHealthStatsAccordion.MeasureHeight(40f, contentHeight, nboHealthStatsExpanded);
        }

        private void DrawNboHealthStatsReadOnly(float x, ref float y, float width)
        {
            float contentHeight = MeasureNboHealthStatsContentHeight(width);
            float height = nboHealthStatsAccordion.MeasureHeight(40f, contentHeight, nboHealthStatsExpanded);
            Rect tile = new Rect(x, y, width, height);
            bool clicked = nboHealthStatsAccordion.Draw(
                tile,
                nboHealthStatsExpanded,
                40f,
                contentHeight,
                header =>
                {
                    UiText.DrawLabelVerticallyCentered(
                        new Rect(header.x + 12f, header.y, Mathf.Max(20f, header.width - 48f), header.height),
                        "MLQ.NboHealthStatsReadOnly".Translate(),
                        UiTheme.OnSurface,
                        TextAnchor.MiddleLeft,
                        GameFont.Small);
                    Rect chevronRect = new Rect(header.xMax - 22f, header.y + (header.height - 12f) * 0.5f, 12f, 12f);
                    UiWidgets.DrawChevron(chevronRect, nboHealthStatsExpanded, UiTheme.OnSurfaceVariant);
                    UiTooltip.Register(header, "MLQ.NboHealthStatsReadOnlyTip".Translate());
                },
                content =>
                {
                    string text = GetNboHealthStatsReadOnlyText();
                    UiText.DrawWrappedCaption(
                        new Rect(12f, 2f, Mathf.Max(20f, content.width - 24f), Mathf.Max(1f, content.height - 4f)),
                        text);
                },
                headerClickable: true,
                expandGap: 0f,
                surfaceColor: UiTheme.SurfaceContainerHigh);
            if (clicked)
            {
                nboHealthStatsExpanded = !nboHealthStatsExpanded;
            }
            y += height + NboRowGap;
        }

        private static void RegisterNboRowTip(Rect rect, string tip)
        {
            UiTooltip.Register(rect, tip);
        }

        private float nboHealthStatsLastRefreshUnscaled = -10f;

        private string GetNboHealthStatsReadOnlyText()
        {
            float now = Time.unscaledTime;
            if (nboHealthStatsCachedText != null && now - nboHealthStatsLastRefreshUnscaled < 0.5f)
            {
                return nboHealthStatsCachedText;
            }
            nboHealthStatsLastRefreshUnscaled = now;
            nboHealthStatsCachedText = BuildNboHealthStatsReadOnlyText();
            return nboHealthStatsCachedText;
        }

        private static string BuildNboHealthStatsReadOnlyText()
        {
            float[,] stats = NeedOverflowBridge.GetHealthStatsReadOnlyCopy();
            string[] names = NeedOverflowBridge.GetHealthEffectNames();
            if (stats == null || stats.GetLength(0) == 0)
            {
                return "—";
            }
            string onText = "MLQ.ToggleOn".Translate();
            string offText = "MLQ.ToggleOff".Translate();
            List<string> lines = new List<string>();
            int rows = Mathf.Min(stats.GetLength(0), names.Length);
            for (int i = 0; i < rows; i++)
            {
                bool enabled = stats[i, 0] >= 0f;
                lines.Add(names[i] + ": " + (enabled ? onText : offText));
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
                    NeedOverflowBridge.DecodeBoolValue(raw, out bool enabled, out float level);
                    level = Mathf.Clamp(level, 0f, 10f);
                    float pos = RateLevelToLogPos(level);
                    string label = (stat == 0 ? "MLQ.NboDrainFast" : "MLQ.NboDrainSlow").Translate();
                    float rowHeight = UiSettingsRows.MeasureToggleSliderRow(width, label, null, enabled);
                    Rect row = new Rect(x, y, width, rowHeight);
                    bool oldEnabled = enabled;
                    float oldPos = pos;
                    UiSettingsRows.DrawToggleSliderRow(
                        row,
                        label,
                        null,
                        ref enabled,
                        ref pos,
                        782300 + slot * 16 + stat * 4,
                        782301 + slot * 16 + stat * 4,
                        786300 + slot * 16 + stat * 4,
                        -2.002f,
                        1f,
                        FormatNboRatePercent,
                        ParseNboRateLogPosition,
                        0f,
                        "MLQ.ToggleOn".Translate(),
                        "MLQ.ToggleOff".Translate());
                    if (enabled != oldEnabled)
                    {
                        NeedOverflowBridge.SetDrainStat(slot, stat, NeedOverflowBridge.EncodeBoolValue(enabled, RoundLevel(RatePosToLevel(pos))));
                    }
                    else if (enabled && Mathf.Abs(pos - oldPos) > 0.0001f)
                    {
                        NeedOverflowBridge.SetDrainStat(slot, stat, NeedOverflowBridge.EncodeBoolValue(true, RoundLevel(RatePosToLevel(pos))));
                    }
                    RegisterNboRowTip(row, "MLQ.NboCatRateDesc".Translate());
                    y += rowHeight + NboRowGap;
                }
            }
        }

        private void UpdateNboMembershipFlow(float width)
        {
            int columns = width >= 620f ? 2 : 1;
            UiFlowLayout.ComputeColumns(width, columns, NboRowGap, null, null, nboMembershipSlotWidths);
            float slotWidth = nboMembershipSlotWidths[0];
            nboMembershipFlowItems.Clear();
            nboMembershipFlowIndices.Clear();
            for (int i = 0; i < NeedOverflowBridge.MembershipCount; i++)
            {
                if (!NeedOverflowBridge.IsMembershipVisible(i))
                {
                    continue;
                }
                string label = GetNboMembershipLabel(i);
                nboMembershipFlowIndices.Add(i);
                nboMembershipFlowItems.Add(new UiFlowItem(UiSettingsRows.MeasureToggleRow(slotWidth, label, null)));
            }
            nboMembershipFlow.Update(width, columns, nboMembershipFlowItems, NboRowGap);
            nboMembershipFlowHeight = Mathf.Max(1f, nboMembershipFlow.EffectiveHeight);
        }

        private void DrawNboMembershipCategory(float x, ref float y, float width)
        {
            for (int k = 0; k < nboMembershipFlowIndices.Count; k++)
            {
                int i = nboMembershipFlowIndices[k];
                Rect localDraw = nboMembershipFlow.DrawRect(k);
                Rect targetRect = nboMembershipFlow.TargetRect(k);
                Rect drawRect = new Rect(x + localDraw.x, y + localDraw.y, localDraw.width, localDraw.height);
                string label = GetNboMembershipLabel(i);
                bool value = NeedOverflowBridge.GetMembership(i);
                bool newValue = value;
                GUI.BeginGroup(drawRect);
                try
                {
                    newValue = UiSettingsRows.DrawToggleRow(
                        UiFlowLayout.LocalContentRect(targetRect),
                        label,
                        null,
                        value,
                        782500 + i * 4,
                        "MLQ.ToggleOn".Translate(),
                        "MLQ.ToggleOff".Translate());
                }
                finally
                {
                    GUI.EndGroup();
                }
                if (newValue != value)
                {
                    NeedOverflowBridge.SetMembership(i, newValue);
                }
                RegisterNboRowTip(drawRect, "MLQ.NboCatMembershipDesc".Translate());
            }
            y += nboMembershipFlowHeight + NboRowGap;
        }

        private static string GetNboMembershipLabel(int index)
        {
            string key = index >= 0 && index < NboMembershipLabelKeys.Length ? NboMembershipLabelKeys[index] : string.Empty;
            string name = NeedOverflowBridge.GetMembershipName(index);
            return string.IsNullOrEmpty(key) ? name : key.Translate();
        }

        private bool IsNboDisablingTypeVisible(int index)
        {
            string typeName = NeedOverflowBridge.GetDisablingTypeName(index);
            return typeName != "Gene" || ModsConfig.BiotechActive;
        }

        private static string LocalizeNboDisablingTypeName(string typeName)
        {
            switch (typeName)
            {
                case "Race": return "MLQ.NboDisablingTypeRace".Translate();
                case "Apparel": return "MLQ.NboDisablingTypeApparel".Translate();
                case "Hediff": return "MLQ.NboDisablingTypeHediff".Translate();
                case "Gene": return "MLQ.NboDisablingTypeGene".Translate();
                default: return typeName ?? string.Empty;
            }
        }

        private float MeasureNboDisablingToggleHeight(int index, float width, out float labelWidth)
        {
            float innerWidth = Mathf.Max(40f, width - 24f);
            float toggleWidth = UiWidgets.ToggleWidth(innerWidth);
            labelWidth = Mathf.Max(40f, innerWidth - toggleWidth - 12f);
            string label = "MLQ.NboDisablingRow".Translate(LocalizeNboDisablingTypeName(NeedOverflowBridge.GetDisablingTypeName(index)));
            float labelHeight = CalcWrappedHeight(label, labelWidth);
            return Mathf.Max(NboToggleRowHeight, 14f + labelHeight);
        }

        private float MeasureNboDisablingRowHeight(int index, float width, bool enabled)
        {
            float toggleHeight = MeasureNboDisablingToggleHeight(index, width, out _);
            return toggleHeight + (enabled ? 8f + 32f : 0f);
        }

        private void DrawNboDisablingCategory(float x, ref float y, float width)
        {
            for (int i = 0; i < NeedOverflowBridge.DisablingTypeCount; i++)
            {
                if (!IsNboDisablingTypeVisible(i))
                {
                    continue;
                }
                bool wasEnabled = NeedOverflowBridge.IsDisablingEnabled(i);
                float toggleRowHeight = MeasureNboDisablingToggleHeight(i, width, out float labelWidth);
                Rect row = new Rect(x, y, width, toggleRowHeight);
                UiWidgets.DrawSurfaceTile(row, UiTheme.SurfaceContainerHigh);
                float innerX = row.x + 12f;
                float innerWidth = Mathf.Max(40f, row.width - 24f);
                float toggleWidth = UiWidgets.ToggleWidth(innerWidth);
                string label = "MLQ.NboDisablingRow".Translate(LocalizeNboDisablingTypeName(NeedOverflowBridge.GetDisablingTypeName(i)));
                float labelHeight = CalcWrappedHeight(label, labelWidth);
                float labelY = labelHeight <= 30f
                    ? row.y + 7f + (30f - labelHeight) * 0.5f
                    : row.y + 7f;
                DrawWrappedText(new Rect(innerX, labelY, labelWidth, labelHeight), label, UiTheme.OnSurface, GameFont.Small);
                bool newEnabled = UiWidgets.ToggleSwitch(
                    new Rect(row.xMax - 12f - toggleWidth, row.y + 7f, toggleWidth, 30f),
                    wasEnabled,
                    781400 + i * 8,
                    UiTheme.SurfaceContainerHigh,
                    "MLQ.ToggleOn".Translate(),
                    "MLQ.ToggleOff".Translate());
                string text = NeedOverflowBridge.GetDisablingText(i);
                if (newEnabled != wasEnabled)
                {
                    NeedOverflowBridge.SetDisabling(i, newEnabled, text);
                }
                if (wasEnabled)
                {
                    Rect fieldRect = new Rect(innerX, row.y + toggleRowHeight + 8f, innerWidth, 32f);
                    string newText = UiWidgets.TextField(fieldRect, text ?? string.Empty, 782701 + i * 8, true, "MLQ.NboDisablingHint".Translate());
                    if (!string.Equals(newText, text, StringComparison.Ordinal))
                    {
                        NeedOverflowBridge.SetDisabling(i, true, newText);
                    }
                }
                float blockHeight = toggleRowHeight + (wasEnabled ? 8f + 32f : 0f);
                RegisterNboRowTip(new Rect(row.x, row.y, row.width, blockHeight), "MLQ.NboCatDisablingDesc".Translate() + "\n" + "MLQ.NboDisablingHint".Translate());
                y += blockHeight + NboRowGap;
            }
        }

        private static bool TryParseNboInfinity(string text)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                return false;
            }
            string s = text.Trim().TrimEnd('%', ' ');
            return s == "∞"
                || s.Equals("inf", StringComparison.OrdinalIgnoreCase)
                || s.Equals("infinity", StringComparison.OrdinalIgnoreCase)
                || s.Equals("+inf", StringComparison.OrdinalIgnoreCase)
                || s.Equals("+infinity", StringComparison.OrdinalIgnoreCase)
                || s == "无限";
        }

        private static bool TryParseNboNumber(string text, out float value)
        {
            value = 0f;
            if (string.IsNullOrWhiteSpace(text))
            {
                return false;
            }
            string cleaned = text.Trim().TrimEnd('%', ' ', 'h', 'H');
            if (!float.TryParse(cleaned, NumberStyles.Float, CultureInfo.InvariantCulture, out value)
                && !float.TryParse(cleaned, NumberStyles.Float, CultureInfo.CurrentCulture, out value))
            {
                return false;
            }
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }

        private static bool TryParseNboPercentLevel(string text, out float level)
        {
            level = 1f;
            if (string.IsNullOrWhiteSpace(text) || TryParseNboInfinity(text))
            {
                return false;
            }
            if (!TryParseNboNumber(text, out float parsed))
            {
                return false;
            }
            if (text.IndexOf('%') >= 0 || parsed > 20f)
            {
                parsed /= 100f;
            }
            level = parsed;
            return true;
        }

        private static string FormatNboLogPercent(float sliderPosition)
        {
            if (sliderPosition >= NboLogInfThreshold)
            {
                return "∞";
            }
            float level = Mathf.Clamp(Mathf.Pow(10f, Mathf.Clamp(sliderPosition, 0f, NboLogFiniteMax)), 1f, 100f);
            return (level * 100f).ToString("0.#", CultureInfo.InvariantCulture) + "%";
        }

        private static float ParseNboOverflowLogPosition(string text, float fallback)
        {
            if (TryParseNboInfinity(text))
            {
                return NboLogInfPos;
            }
            if (!TryParseNboPercentLevel(text, out float level))
            {
                return fallback;
            }
            level = Mathf.Clamp(level, 1f, 100f);
            return Mathf.Clamp(Mathf.Log10(level), 0f, NboLogFiniteMax);
        }

        private static float OverflowLevelToLogPos(float level)
        {
            if (float.IsPositiveInfinity(level))
            {
                return NboLogInfPos;
            }
            if (level <= 0f)
            {
                return 0f;
            }
            return Mathf.Clamp(Mathf.Log10(Mathf.Max(1f, level)), 0f, NboLogFiniteMax);
        }

        private static float OverflowPosToLevel(float pos)
        {
            if (pos >= NboLogInfThreshold)
            {
                return float.PositiveInfinity;
            }
            float level = Mathf.Clamp(Mathf.Pow(10f, Mathf.Clamp(pos, 0f, NboLogFiniteMax)), 1f, 100f);
            return RoundLevel(level);
        }

        private static float FoodBonusValueToLogPos(float raw)
        {
            if (float.IsPositiveInfinity(raw))
            {
                return NboLogInfPos;
            }
            if (raw <= 0f)
            {
                return -2.002f;
            }
            return Mathf.Clamp(Mathf.Log10(Mathf.Max(0.01f, raw)), -2.002f, NboLogFiniteMax);
        }

        private static string FormatNboFoodBonusPercent(float sliderPosition)
        {
            if (sliderPosition >= NboLogInfThreshold)
            {
                return "∞";
            }
            if (sliderPosition <= -2.0015f)
            {
                return "0";
            }
            float value = Mathf.Pow(10f, Mathf.Clamp(sliderPosition, -2.002f, NboLogFiniteMax));
            return value.ToString("0.###", CultureInfo.InvariantCulture);
        }

        private static float ParseNboFoodBonusLogPosition(string text, float fallback)
        {
            if (TryParseNboInfinity(text))
            {
                return NboLogInfPos;
            }
            if (!TryParseNboNumber(text, out float value))
            {
                return fallback;
            }
            if (value <= 0f)
            {
                return -2.002f;
            }
            value = Mathf.Clamp(value, 0.01f, 100f);
            return Mathf.Clamp(Mathf.Log10(value), -2.002f, NboLogFiniteMax);
        }

        private static float FoodBonusPosToValue(float pos)
        {
            if (pos >= NboLogInfThreshold)
            {
                return float.PositiveInfinity;
            }
            if (pos <= -2.0015f)
            {
                return 0f;
            }
            float value = Mathf.Clamp(Mathf.Pow(10f, Mathf.Clamp(pos, -2.002f, NboLogFiniteMax)), 0f, 100f);
            return RoundLevel(value);
        }

        private static float FoodHediffValueToLogPos(float raw)
        {
            if (float.IsPositiveInfinity(raw))
            {
                return NboLogInfPos;
            }
            return Mathf.Clamp(Mathf.Log10(Mathf.Max(1f, raw)), 0f, NboLogFiniteMax);
        }

        private static string FormatNboFoodHediffPercent(float sliderPosition)
        {
            if (sliderPosition >= NboLogInfThreshold)
            {
                return "∞";
            }
            float level = Mathf.Clamp(Mathf.Pow(10f, Mathf.Clamp(sliderPosition, 0f, NboLogFiniteMax)), 1f, 100f);
            return (level * 100f).ToString("0.#", CultureInfo.InvariantCulture) + "%";
        }

        private static float ParseNboFoodHediffLogPosition(string text, float fallback)
        {
            if (TryParseNboInfinity(text))
            {
                return NboLogInfPos;
            }
            if (!TryParseNboPercentLevel(text, out float level))
            {
                return fallback;
            }
            level = Mathf.Clamp(level, 1f, 100f);
            return Mathf.Clamp(Mathf.Log10(level), 0f, NboLogFiniteMax);
        }

        private static float FoodHediffPosToValue(float pos)
        {
            if (pos >= NboLogInfThreshold)
            {
                return float.PositiveInfinity;
            }
            float level = Mathf.Clamp(Mathf.Pow(10f, Mathf.Clamp(pos, 0f, NboLogFiniteMax)), 1f, 100f);
            return RoundLevel(level);
        }

        private static string FormatNboFoodRatePercent(float sliderPosition)
        {
            float level = Mathf.Clamp(Mathf.Pow(10f, Mathf.Clamp(sliderPosition, -0.301023f, 1f)), 0.5f, 10f);
            return (level * 100f).ToString("0.#", CultureInfo.InvariantCulture) + "%";
        }

        private static float ParseNboFoodRateLogPosition(string text, float fallback)
        {
            if (!TryParseNboPercentLevel(text, out float level))
            {
                return fallback;
            }
            level = Mathf.Clamp(level, 0.5f, 10f);
            return Mathf.Clamp(Mathf.Log10(level), -0.301023f, 1f);
        }

        private static float FoodRatePosToLevel(float pos)
        {
            if (pos <= -0.3009f)
            {
                return 0.5f;
            }
            return Mathf.Clamp(Mathf.Pow(10f, Mathf.Clamp(pos, -0.301023f, 1f)), 0.5f, 10f);
        }

        private static string FormatNboLinearPercent(float value)
        {
            return (Mathf.Clamp01(value) * 100f).ToString("0.#", CultureInfo.InvariantCulture) + "%";
        }

        private static float ParseNboLinearPercent(string text, float fallback)
        {
            if (!TryParseNboPercentLevel(text, out float level))
            {
                return fallback;
            }
            return Mathf.Clamp(level, 0f, 1f);
        }

        private static float RateLevelToLogPos(float level)
        {
            if (level <= 0f)
            {
                return -2.002f;
            }
            return Mathf.Clamp(Mathf.Log10(Mathf.Max(0.01f, level)), -2.002f, 1f);
        }

        private static float RatePosToLevel(float pos)
        {
            if (pos <= -2.0015f)
            {
                return 0f;
            }
            return Mathf.Clamp(Mathf.Pow(10f, Mathf.Clamp(pos, -2.002f, 1f)), 0.01f, 10f);
        }

        private static string FormatNboRatePercent(float sliderPosition)
        {
            if (sliderPosition <= -2.0015f)
            {
                return "0%";
            }
            float level = Mathf.Clamp(Mathf.Pow(10f, Mathf.Clamp(sliderPosition, -2.002f, 1f)), 0.01f, 10f);
            return (level * 100f).ToString("0.#", CultureInfo.InvariantCulture) + "%";
        }

        private static float ParseNboRateLogPosition(string text, float fallback)
        {
            if (!TryParseNboPercentLevel(text, out float level))
            {
                return fallback;
            }
            if (level <= 0f)
            {
                return -2.002f;
            }
            level = Mathf.Clamp(level, 0.01f, 10f);
            return Mathf.Clamp(Mathf.Log10(level), -2.002f, 1f);
        }

        private static float RoundLevel(float value)
        {
            if (float.IsPositiveInfinity(value))
            {
                return float.PositiveInfinity;
            }
            if (float.IsNaN(value) || float.IsInfinity(value))
            {
                return 0f;
            }
            return Mathf.Max(0f, Mathf.Round(value * 100f) / 100f);
        }

    }
}
