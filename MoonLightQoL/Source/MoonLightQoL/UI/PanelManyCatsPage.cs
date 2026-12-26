using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using MoonLightQoL.ManyCats;
using MoonLightQoL.UiKit.Core;
using RimWorld;
using UnityEngine;
using Verse;

namespace MoonLightQoL.UI
{
    public partial class MoonLightQoLPanel
    {
        private sealed class ManyCatsLayoutEntry
        {
            public ManyCatsRow[] Rows;
            public int[] Indices;
            public float Y;
            public float Height;
            public bool FullWidth;
        }

        private const float ManyCatsRowPadX = 16f;
        private const float ManyCatsRowPadY = 16f;
        private const float ManyCatsRowGap = 8f;
        private const float ManyCatsRowDescGap = 4f;
        private const float ManyCatsBoolRowMinHeight = 40f;
        private const float ManyCatsControlHeight = 32f;
        private const float ManyCatsButtonHeight = 34f;
        private const float ManyCatsColorRowHeight = 48f;
        private const float ManyCatsHeaderHeight = 30f;
        private const float ManyCatsMinColumnWidth = 400f;

        private static readonly string[] ManyCatsTabKeys =
        {
            "MCT_Settings_Tab_Combat",
            "MCT_Settings_Tab_QoL",
            "MCT_Settings_Tab_DLC",
            "MCT_Settings_Tab_Extra"
        };

        private static readonly string[] RangeFinderKeyLabelKeys =
        {
            "MCT_RangeFinder_Key_None",
            "MCT_RangeFinder_Key_Alt",
            "MCT_RangeFinder_Key_Ctrl",
            "MCT_RangeFinder_Key_Shift",
            "MCT_RangeFinder_Key_Meta"
        };

        private static readonly string[] RandomRelationModeLabelKeys =
        {
            "MCT_Relation_Random_Allow",
            "MCT_Relation_Random_ProtectPermanent",
            "MCT_Relation_Random_ProtectSelected",
            "MCT_Relation_Random_BlockAll"
        };

        private static readonly string[] RomanceGlobalModeLabelKeys =
        {
            "MCT_Relation_Romance_Allow",
            "MCT_Relation_Romance_BlockAll",
            "MCT_Relation_Romance_PermanentOnly",
            "MCT_Relation_Romance_PerPawn"
        };

        private static readonly Color[] RangeFinderPalette =
        {
            Color.red,
            Color.green,
            Color.blue,
            Color.yellow,
            Color.cyan,
            Color.magenta
        };

        private static List<ManyCatsRow>[] manyCatsRowsByTab;
        private int manyCatsTabIndex;
        private Vector2 manyCatsScrollPosition;
        private string manyCatsSkillCapBuffer;
        private int manyCatsSkillCapBufferValue = int.MinValue;
        private bool manyCatsSkillCapBufferInitialized;
        private readonly Dictionary<string, string> manyCatsAutoBuffers = new Dictionary<string, string>(StringComparer.Ordinal);
        private readonly Dictionary<ManyCatsRow, string> manyCatsLabelCache = new Dictionary<ManyCatsRow, string>();
        private readonly Dictionary<ManyCatsRow, string> manyCatsTooltipCache = new Dictionary<ManyCatsRow, string>();
        private readonly List<ManyCatsLayoutEntry> manyCatsLayoutEntries = new List<ManyCatsLayoutEntry>();
        private readonly UiFlowLayout manyCatsFlow = new UiFlowLayout(6840, 15f);
        private readonly List<Rect> manyCatsTargetRects = new List<Rect>();
        private readonly List<ManyCatsRow> manyCatsDrawRows = new List<ManyCatsRow>();
        private readonly List<int> manyCatsDrawIndices = new List<int>();
        private bool suppressManyCatsRowSurface;
        private bool manyCatsLayoutValid;
        private List<ManyCatsRow> manyCatsLayoutRows;
        private int manyCatsLayoutRowCount = -1;
        private int manyCatsLayoutTabIndex = -1;
        private float manyCatsLayoutContentWidth = -1f;
        private float manyCatsLayoutTotalHeight;
        private object manyCatsLayoutLanguage;
        private int manyCatsLayoutColorCount = -1;
        private float manyCatsLayoutToggleWidth = -1f;
        private int manyCatsLastColumnCount = -1;
        private int manyCatsContentSlideDirection = 1;
        private string manyCatsSearchQuery = string.Empty;
        private List<ManyCatsRow> manyCatsSearchRows;
        private string manyCatsSearchCachedQuery;
        private object manyCatsSearchLanguage;
        private int manyCatsSearchMatchCount;
        private readonly ManyCatsRow[] manyCatsSearchTabHeaders = new ManyCatsRow[ManyCatsTabKeys.Length];

        private bool IsManyCatsSearchActive => !string.IsNullOrWhiteSpace(manyCatsSearchQuery);

        private void DrawManyCatsPage(Rect rect)
        {
            if (!ManyCatsBridge.IsAvailable)
            {
                return;
            }
            float y = rect.y;
            Rect enableAllRect = new Rect(rect.xMax - 280f, y + 2f, 280f, Mathf.Max(28f, PageTitleHeight - 4f));
            DrawPageTitleWithInfo(new Rect(rect.x, y, Mathf.Max(120f, rect.width - 296f), PageTitleHeight), "MLQ.ManyCatsTitle", "MLQ.ManyCatsDetailTip");
            if (DrawButton(enableAllRect, ManyCatsText("MCT_Settings_EnableAllFeatures", true), false, true, 77001))
            {
                ConfirmEnableAllFeatures();
            }
            string enableAllTip = ManyCatsText("MCT_Settings_EnableAllFeatures_Tooltip", false);
            if (!string.IsNullOrEmpty(enableAllTip))
            {
                UiTooltip.Register(enableAllRect, enableAllTip);
            }
            y += PageTitleHeight + 4f;
            y += UiText.DrawWrappedCaption(rect.x, y, rect.width, ManyCatsText("MLQ.ManyCatsDesc", true)) + 8f;

            y += DrawManyCatsSearchRow(rect.x, y, rect.width) + 8f;

            float tabGap = UiWidgets.TabGap;
            float tabWidth = Mathf.Max(60f, (rect.width - tabGap * 3f) / 4f);
            Rect tabRow = new Rect(rect.x, y, rect.width, 34f);
            UiWidgets.DrawTabStripBackground(tabRow);
            var tabRects = new Rect[ManyCatsTabKeys.Length];
            for (int i = 0; i < ManyCatsTabKeys.Length; i++)
            {
                tabRects[i] = new Rect(tabRow.x + i * (tabWidth + tabGap), tabRow.y, tabWidth, tabRow.height);
                if (UiWidgets.DrawTab(tabRects[i], ManyCatsText(ManyCatsTabKeys[i], true), i == manyCatsTabIndex, 77100 + i))
                {
                    if (manyCatsTabIndex != i)
                    {
                        int oldIndex = manyCatsTabIndex;
                        manyCatsTabIndex = i;
                        manyCatsScrollPosition = Vector2.zero;
                        manyCatsContentSlideDirection = i > oldIndex ? 1 : -1;
                        UiAnim.SetFloat(77922, 0f);
                        InvalidateManyCatsLayout();
                    }
                }
            }
            int selectedTab = Mathf.Clamp(manyCatsTabIndex, 0, ManyCatsTabKeys.Length - 1);
            Rect selectedTabRect = tabRects[selectedTab];
            float targetCenterX = selectedTabRect.center.x;
            float targetIndicatorWidth = UiWidgets.TabIndicatorWidth(selectedTabRect, ManyCatsText(ManyCatsTabKeys[selectedTab], true));
            float tabIndicatorCenterX = UiAnim.Float(77920, targetCenterX, 18f);
            float tabIndicatorWidth = UiAnim.Float(77921, targetIndicatorWidth, 18f);
            UiWidgets.DrawTabIndicator(tabRow, tabIndicatorCenterX, tabIndicatorWidth, 1f);
            y += tabRow.height + 10f;

            Rect scrollRect = new Rect(rect.x, y, rect.width, Mathf.Max(0f, rect.yMax - y));
            if (scrollRect.height > 12f)
            {
                DrawManyCatsContent(scrollRect);
            }
        }

        private float DrawManyCatsSearchRow(float x, float y, float width)
        {
            const float rowHeight = 32f;
            const float clearWidth = 68f;
            const float countWidth = 108f;
            const float gap = 8f;
            Rect clearRect = new Rect(x + width - clearWidth, y, clearWidth, rowHeight);
            Rect countRect = new Rect(clearRect.x - gap - countWidth, y, countWidth, rowHeight);
            Rect fieldRect = new Rect(x, y, Mathf.Max(120f, countRect.x - gap - x), rowHeight);

            string hint = "MLQ.ManyCatsSearchHint".Translate();
            string newQuery = UiWidgets.TextField(fieldRect, manyCatsSearchQuery ?? string.Empty, 77900, true, hint);
            if (!string.Equals(newQuery, manyCatsSearchQuery, StringComparison.Ordinal))
            {
                manyCatsSearchQuery = newQuery ?? string.Empty;
                OnManyCatsSearchChanged();
            }

            bool searching = IsManyCatsSearchActive;
            float countReveal = UiAnim.Reveal(77924, searching, 18f, 22f);
            if (searching)
            {
                EnsureManyCatsSearchResults();
                if (countReveal > 0.005f)
                {
                    float eased = UiAnim.EaseOutCubic(countReveal);
                    Color countColor = UiAnim.WithAlphaMul(UiTheme.OnSurfaceVariant, eased);
                    DrawLabelVerticallyCentered(
                        new Rect(countRect.x, countRect.y + (1f - eased) * 4f, countRect.width, countRect.height),
                        "MLQ.ManyCatsSearchMatches".Translate(manyCatsSearchMatchCount),
                        countColor,
                        TextAnchor.MiddleRight,
                        GameFont.Tiny);
                }
            }
            bool canClear = searching;
            float clearReveal = UiAnim.Reveal(77923, canClear, 18f, 22f);
            if (clearReveal > 0.005f)
            {
                float oldGlobalAlpha = UiTheme.GlobalAlpha;
                UiTheme.GlobalAlpha = oldGlobalAlpha * UiAnim.EaseOutCubic(clearReveal);
                bool clearClicked = DrawMiniButton(clearRect, "MLQ.ManyCatsSearchClear".Translate(), canClear, 77901);
                UiTheme.GlobalAlpha = oldGlobalAlpha;
                if (clearReveal > 0.5f)
                {
                    UiTooltip.Register(clearRect, "MLQ.ManyCatsSearchClearTip".Translate());
                }
                if (clearClicked && canClear)
                {
                    manyCatsSearchQuery = string.Empty;
                    OnManyCatsSearchChanged();
                }
            }
            return rowHeight;
        }

        private void OnManyCatsSearchChanged()
        {
            manyCatsSearchRows = null;
            manyCatsSearchCachedQuery = null;
            manyCatsSearchLanguage = null;
            manyCatsSearchMatchCount = 0;
            manyCatsScrollPosition.y = 0f;
            manyCatsContentSlideDirection = 1;
            UiAnim.SetFloat(77922, 0f);
            UiAnim.SetFloat(77924, 0f);
            UiAnim.SetFloat(77925, 0f);
            InvalidateManyCatsLayout();
        }

        private void EnsureManyCatsSearchResults()
        {
            string query = manyCatsSearchQuery ?? string.Empty;
            object language = LanguageDatabase.activeLanguage;
            if (manyCatsSearchRows != null
                && string.Equals(manyCatsSearchCachedQuery, query, StringComparison.Ordinal)
                && ReferenceEquals(manyCatsSearchLanguage, language))
            {
                return;
            }
            List<ManyCatsRow> result = new List<ManyCatsRow>();
            string[] tokens = query.Split(new[] { ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            int matchCount = 0;
            for (int tab = 0; tab < ManyCatsTabKeys.Length; tab++)
            {
                List<ManyCatsRow> source = GetManyCatsRows(tab);
                if (source == null || source.Count == 0)
                {
                    continue;
                }
                ManyCatsRow pendingHeader = null;
                bool tabHeaderAdded = false;
                for (int i = 0; i < source.Count; i++)
                {
                    ManyCatsRow row = source[i];
                    if (row == null || row.Kind == ManyCatsRowKind.Info)
                    {
                        continue;
                    }
                    if (row.Kind == ManyCatsRowKind.Header)
                    {
                        pendingHeader = row;
                        continue;
                    }
                    if (!ManyCatsRowMatchesTokens(row, tokens))
                    {
                        continue;
                    }
                    if (!tabHeaderAdded)
                    {
                        // 复用每个页签固定的搜索标题行对象，避免每次输入搜索词都生成新临时行并污染标签/提示缓存。
                        ManyCatsRow tabHeader = manyCatsSearchTabHeaders[tab];
                        if (tabHeader == null)
                        {
                            tabHeader = new ManyCatsRow
                            {
                                Kind = ManyCatsRowKind.Header,
                                LabelKey = ManyCatsTabKeys[tab],
                                FallbackLabel = ManyCatsText(ManyCatsTabKeys[tab], true)
                            };
                            manyCatsSearchTabHeaders[tab] = tabHeader;
                        }
                        result.Add(tabHeader);
                        tabHeaderAdded = true;
                    }
                    if (pendingHeader != null)
                    {
                        result.Add(pendingHeader);
                        pendingHeader = null;
                    }
                    result.Add(row);
                    matchCount++;
                }
            }
            manyCatsSearchRows = result;
            manyCatsSearchCachedQuery = query;
            manyCatsSearchLanguage = language;
            manyCatsSearchMatchCount = matchCount;
        }

        private bool ManyCatsRowMatchesTokens(ManyCatsRow row, string[] tokens)
        {
            string label = GetManyCatsLabel(row);
            string tooltip = GetManyCatsTooltip(row);
            string member = row.Member ?? string.Empty;
            for (int i = 0; i < tokens.Length; i++)
            {
                string token = tokens[i];
                if (!ManyCatsTextContains(label, token)
                    && !ManyCatsTextContains(tooltip, token)
                    && !ManyCatsTextContains(member, token))
                {
                    return false;
                }
            }
            return true;
        }

        private static bool ManyCatsTextContains(string haystack, string token)
        {
            if (string.IsNullOrEmpty(haystack) || string.IsNullOrEmpty(token))
            {
                return false;
            }
            if (haystack.IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return true;
            }
            return PinyinSearchBridge.TrySearch(haystack, token);
        }

        private void DrawManyCatsContent(Rect viewRect)
        {
            bool searching = IsManyCatsSearchActive;
            List<ManyCatsRow> rows;
            if (searching)
            {
                EnsureManyCatsSearchResults();
                rows = manyCatsSearchRows;
            }
            else
            {
                rows = GetManyCatsRows(manyCatsTabIndex);
            }
            bool empty = rows == null || rows.Count == 0;
            float emptyReveal = UiAnim.Reveal(77925, searching && empty, 18f, 22f);
            if (empty)
            {
                if (searching && emptyReveal > 0.005f)
                {
                    float eased = UiAnim.EaseOutCubic(emptyReveal);
                    UiText.DrawLabel(
                        new Rect(viewRect.x + 8f, viewRect.y + Mathf.Max(16f, viewRect.height * 0.28f) + (1f - eased) * 4f, Mathf.Max(20f, viewRect.width - 16f), 28f),
                        "MLQ.ManyCatsSearchEmpty".Translate(),
                        UiAnim.WithAlphaMul(UiTheme.OnSurfaceVariant, eased),
                        TextAnchor.MiddleCenter,
                        GameFont.Tiny);
                }
                return;
            }
            float contentWidth = Mathf.Max(160f, viewRect.width - ScrollbarReserve);
            int columns = ManyCatsColumnsForWidth(contentWidth);
            if (manyCatsLastColumnCount != columns)
            {
                if (manyCatsLastColumnCount > 0)
                {
                    manyCatsContentSlideDirection = columns > manyCatsLastColumnCount ? 1 : -1;
                    UiAnim.SetFloat(77922, 0f);
                }
                manyCatsLastColumnCount = columns;
            }
            float columnWidth = columns > 1
                ? Mathf.Max(120f, Mathf.Floor((contentWidth - ManyCatsRowGap * (columns - 1)) / columns))
                : Mathf.Round(contentWidth);
            EnsureManyCatsLayout(rows, contentWidth, columns, columnWidth);
            manyCatsFlow.UpdateTargets(columns, contentWidth, manyCatsTargetRects, manyCatsLayoutTotalHeight);
            float totalHeight = Mathf.Max(1f, manyCatsFlow.EffectiveHeight);
            float maxScroll = Mathf.Max(0f, totalHeight - viewRect.height);
            manyCatsScrollPosition.x = 0f;
            manyCatsScrollPosition.y = Mathf.Clamp(manyCatsScrollPosition.y, 0f, maxScroll);

            float contentTransition = UiAnim.Float(77922, 1f, 20f);
            float easedTransition = UiAnim.EaseOutCubic(contentTransition);
            float slideX = contentTransition >= 0.999f
                ? 0f
                : manyCatsContentSlideDirection * (1f - easedTransition) * 12f;
            float fadeAlpha = contentTransition >= 0.999f
                ? 0f
                : (1f - easedTransition) * 0.55f;

            Rect contentRect = new Rect(0f, 0f, contentWidth, totalHeight);
            UiWidgets.BeginScrollView(viewRect, ref manyCatsScrollPosition, contentRect, 5112);
            try
            {
                manyCatsScrollPosition.y = Mathf.Clamp(manyCatsScrollPosition.y, 0f, maxScroll);
                float viewTop = manyCatsScrollPosition.y;
                float viewBottom = viewTop + viewRect.height;
                int count = Mathf.Min(manyCatsFlow.Count, manyCatsDrawRows.Count);
                for (int i = 0; i < count; i++)
                {
                    Rect drawRect = manyCatsFlow.DrawRect(i);
                    Rect targetRect = manyCatsFlow.TargetRect(i);
                    if (Mathf.Max(drawRect.yMax, targetRect.yMax) < viewTop - 1f
                        || Mathf.Min(drawRect.y, targetRect.y) > viewBottom + 1f)
                    {
                        continue;
                    }
                    Rect shiftedDraw = new Rect(Mathf.Round(drawRect.x + slideX), drawRect.y, drawRect.width, drawRect.height);
                    DrawManyCatsRowClipped(shiftedDraw, targetRect, manyCatsDrawRows[i], manyCatsDrawIndices[i]);
                }
                if (fadeAlpha > 0.004f)
                {
                    Color overlay = UiTheme.Surface;
                    overlay.a = fadeAlpha;
                    Widgets.DrawRectFast(new Rect(0f, manyCatsScrollPosition.y, contentWidth, viewRect.height), overlay);
                }
            }
            finally
            {
                UiWidgets.EndScrollView(viewRect, ref manyCatsScrollPosition, totalHeight, 5112, 8f);
            }
        }

        private void DrawManyCatsRowClipped(Rect drawRect, Rect targetRect, ManyCatsRow row, int index)
        {
            if (!UiFlowLayout.NeedsClip(drawRect, targetRect))
            {
                DrawManyCatsRow(drawRect, row, index);
                return;
            }
            bool hasSurface = row.Kind != ManyCatsRowKind.Header
                && row.Kind != ManyCatsRowKind.Info
                && row.Kind != ManyCatsRowKind.ColorList;
            if (hasSurface)
            {
                Color surfaceColor = row.Kind == ManyCatsRowKind.Bool && row.Indent
                    ? UiTheme.SurfaceContainerHigh
                    : UiTheme.SurfaceContainer;
                UiWidgets.DrawSurfaceTile(drawRect, surfaceColor, 8f);
            }
            bool previousSuppress = suppressManyCatsRowSurface;
            suppressManyCatsRowSurface = true;
            GUI.BeginGroup(drawRect);
            try
            {
                DrawManyCatsRow(UiFlowLayout.LocalContentRect(targetRect), row, index);
            }
            finally
            {
                GUI.EndGroup();
                suppressManyCatsRowSurface = previousSuppress;
            }
        }

        private void EnsureManyCatsLayout(List<ManyCatsRow> rows, float contentWidth, int columns, float columnWidth)
        {
            object activeLanguage = LanguageDatabase.activeLanguage;
            bool languageChanged = !ReferenceEquals(manyCatsLayoutLanguage, activeLanguage);
            int colorCount = ManyCatsRangeFinderColorCount();
            float toggleWidth = UiTheme.ToggleReserveWidth;
            if (!manyCatsLayoutValid
                || languageChanged
                || !ReferenceEquals(manyCatsLayoutRows, rows)
                || manyCatsLayoutRowCount != rows.Count
                || manyCatsLayoutTabIndex != manyCatsTabIndex
                || manyCatsLayoutColorCount != colorCount
                || Mathf.Abs(manyCatsLayoutToggleWidth - toggleWidth) > 0.01f
                || Mathf.Abs(manyCatsLayoutContentWidth - contentWidth) > 0.01f)
            {
                if (languageChanged)
                {
                    manyCatsLayoutLanguage = activeLanguage;
                    manyCatsLabelCache.Clear();
                    manyCatsTooltipCache.Clear();
                }
                RebuildManyCatsLayout(rows, contentWidth, columns, columnWidth);
            }
        }

        private void RebuildManyCatsLayout(List<ManyCatsRow> rows, float contentWidth, int columns, float columnWidth)
        {
            manyCatsLayoutEntries.Clear();
            manyCatsTargetRects.Clear();
            manyCatsDrawRows.Clear();
            manyCatsDrawIndices.Clear();
            float fullWidth = Mathf.Max(1f, Mathf.Round(contentWidth));
            float snappedColumnWidth = Mathf.Max(1f, Mathf.Round(columnWidth));
            float y = 0f;
            for (int i = 0; i < rows.Count; i++)
            {
                ManyCatsRow row = rows[i];
                if (columns <= 1 || ManyCatsRowIsFullWidth(row))
                {
                    float fullHeight = MeasureManyCatsRowHeight(row, contentWidth);
                    manyCatsLayoutEntries.Add(new ManyCatsLayoutEntry
                    {
                        Rows = new[] { row },
                        Indices = new[] { i },
                        Y = y,
                        Height = fullHeight,
                        FullWidth = true
                    });
                    manyCatsTargetRects.Add(new Rect(0f, Mathf.Round(y), fullWidth, Mathf.Max(1f, Mathf.Round(fullHeight))));
                    manyCatsDrawRows.Add(row);
                    manyCatsDrawIndices.Add(i);
                    y += fullHeight + ManyCatsRowGap;
                    continue;
                }

                int count = 0;
                while (i + count < rows.Count && count < columns && !ManyCatsRowIsFullWidth(rows[i + count]))
                {
                    count++;
                }
                var groupRows = new ManyCatsRow[count];
                var groupIndices = new int[count];
                float rowHeight = 0f;
                for (int k = 0; k < count; k++)
                {
                    groupRows[k] = rows[i + k];
                    groupIndices[k] = i + k;
                    rowHeight = Mathf.Max(rowHeight, MeasureManyCatsRowHeight(rows[i + k], columnWidth));
                }
                manyCatsLayoutEntries.Add(new ManyCatsLayoutEntry
                {
                    Rows = groupRows,
                    Indices = groupIndices,
                    Y = y,
                    Height = rowHeight,
                    FullWidth = false
                });
                for (int k = 0; k < count; k++)
                {
                    manyCatsTargetRects.Add(new Rect(
                        Mathf.Round(k * (snappedColumnWidth + ManyCatsRowGap)),
                        Mathf.Round(y),
                        snappedColumnWidth,
                        Mathf.Max(1f, Mathf.Round(rowHeight))));
                    manyCatsDrawRows.Add(groupRows[k]);
                    manyCatsDrawIndices.Add(groupIndices[k]);
                }
                y += rowHeight + ManyCatsRowGap;
                i += count - 1;
            }
            manyCatsLayoutTotalHeight = manyCatsLayoutEntries.Count > 0 ? Mathf.Max(0f, y - ManyCatsRowGap) : 0f;
            manyCatsLayoutRows = rows;
            manyCatsLayoutRowCount = rows.Count;
            manyCatsLayoutTabIndex = manyCatsTabIndex;
            manyCatsLayoutColorCount = ManyCatsRangeFinderColorCount();
            manyCatsLayoutToggleWidth = UiTheme.ToggleReserveWidth;
            manyCatsLayoutContentWidth = contentWidth;
            manyCatsLayoutValid = true;
        }

        private static float ManyCatsToggleWidth(float innerWidth)
        {
            float reserve = UiTheme.ToggleReserveWidth;
            return Mathf.Min(reserve, Mathf.Max(52f, innerWidth - 96f));
        }

        private static int ManyCatsRangeFinderColorCount()
        {
            IList colors = ManyCatsBridge.GetRangeFinderColors();
            return colors?.Count ?? -1;
        }

        private void InvalidateManyCatsLayout()
        {
            manyCatsLayoutValid = false;
            manyCatsFlow.Reset();
        }

        private static int ManyCatsColumnsForWidth(float width)
        {
            if (width < TwoColumnBreakpoint)
            {
                return 1;
            }
            int columns = Mathf.FloorToInt((width + ManyCatsRowGap) / (ManyCatsMinColumnWidth + ManyCatsRowGap));
            return Mathf.Clamp(columns, 2, 6);
        }

        private static bool ManyCatsRowIsFullWidth(ManyCatsRow row)
        {
            return row.Kind == ManyCatsRowKind.Header
                || row.Kind == ManyCatsRowKind.Info
                || row.Kind == ManyCatsRowKind.ColorList;
        }

        private void ConfirmEnableAllFeatures()
        {
            string title = ManyCatsText("MLQ.ManyCatsEnableAllConfirmTitle", true);
            string text = ManyCatsText("MLQ.ManyCatsEnableAllConfirmText", true);
            string confirmLabel = ManyCatsText("MLQ.DialogConfirm", true);
            string cancelLabel = ManyCatsText("MLQ.DialogCancel", true);
            Find.WindowStack?.Add(new Dialog_UiConfirm(title, text, confirmLabel, cancelLabel, () =>
            {
                ManyCatsBridge.FlushPendingSaves(force: true);
                ManyCatsBridge.InvokeEnableAllFeatures();
            }));
        }

        private void FlushManyCatsPendingSavesIfReady()
        {
            Event current = Event.current;
            if (current == null)
            {
                return;
            }
            if (current.type == EventType.MouseUp
                || current.type == EventType.KeyDown
                || (current.type == EventType.Repaint && !Input.GetMouseButton(0)))
            {
                ManyCatsBridge.FlushPendingSaves();
            }
        }

        private void HandleManyCatsButton(string actionName)
        {
            ManyCatsBridge.FlushPendingSaves(force: true);
            switch (actionName)
            {
                case "EmergencyGroups":
                case "ManageGroups":
                    if (Current.Game == null)
                    {
                        Messages.Message(ManyCatsText("MCT_Emergency_NeedGame", true), MessageTypeDefOf.RejectInput, false);
                    }
                    else
                    {
                        ManyCatsBridge.OpenManyCatsDialog("Dialog_EmergencyGroups");
                    }
                    break;
                case "EmergencyProgress":
                    if (Current.Game == null)
                    {
                        Messages.Message(ManyCatsText("MCT_Emergency_NeedGame", true), MessageTypeDefOf.RejectInput, false);
                    }
                    else if (Find.CurrentMap == null)
                    {
                        Messages.Message(ManyCatsText("MCT_Emergency_NoCurrentMap", true), MessageTypeDefOf.RejectInput, false);
                    }
                    else
                    {
                        ManyCatsBridge.OpenManyCatsDialog("Dialog_EmergencyProgress", Find.CurrentMap);
                    }
                    break;
                case "GroupShortcuts":
                    if (Current.Game == null)
                    {
                        Messages.Message(ManyCatsText("MCT_GroupShortcut_NeedGameSlots", true), MessageTypeDefOf.RejectInput, false);
                    }
                    else
                    {
                        ManyCatsBridge.OpenManyCatsDialog("Dialog_ColonistGroupShortcuts");
                    }
                    break;
                case "RelationManager":
                    if (Current.Game == null)
                    {
                        Messages.Message(ManyCatsText("MCT_Relation_RequiresGame", true), MessageTypeDefOf.RejectInput, false);
                    }
                    else
                    {
                        ManyCatsBridge.OpenManyCatsDialog("Dialog_RelationControlManager");
                    }
                    break;
            }
        }

        private bool TryParseSkillCapBuffer(out int value)
        {
            value = -1;
            if (string.IsNullOrEmpty(manyCatsSkillCapBuffer))
            {
                return false;
            }
            if (!int.TryParse(manyCatsSkillCapBuffer, NumberStyles.Integer, CultureInfo.InvariantCulture, out value))
            {
                return false;
            }
            return value == -1 || value >= 20;
        }

        private string GetSkillCapInvalidText()
        {
            const string key = "MCT_Settings_CustomSkillLevelCap_Invalid";
            if (key.CanTranslate())
            {
                return key.Translate(manyCatsSkillCapBufferValue).ToString();
            }
            return string.Empty;
        }

        private string GetManyCatsLabel(ManyCatsRow row)
        {
            if (manyCatsLabelCache.TryGetValue(row, out string cached))
            {
                return cached;
            }
            string text = ManyCatsText(row.LabelKey, false);
            if (string.IsNullOrEmpty(text))
            {
                if (!string.IsNullOrEmpty(row.FallbackLabel))
                {
                    text = row.FallbackLabel;
                }
                else
                {
                    text = row.LabelKey ?? row.Member ?? string.Empty;
                }
            }
            manyCatsLabelCache[row] = text;
            return text;
        }

        private string GetManyCatsTooltip(ManyCatsRow row)
        {
            if (manyCatsTooltipCache.TryGetValue(row, out string cached))
            {
                return cached;
            }
            string tip = ManyCatsText(row.TooltipKey, false);
            if (!string.IsNullOrEmpty(row.ExtraTooltipKey))
            {
                string extra = ManyCatsText(row.ExtraTooltipKey, false);
                if (!string.IsNullOrEmpty(extra))
                {
                    tip = string.IsNullOrEmpty(tip) ? extra : tip + "\n\n" + extra;
                }
            }
            if (row.AutoDiscovered)
            {
                const string autoKey = "MLQ.ManyCatsAutoTooltip";
                if (autoKey.CanTranslate())
                {
                    string auto = autoKey.Translate(row.Member).ToString();
                    tip = string.IsNullOrEmpty(tip) ? auto : tip + "\n\n" + auto;
                }
            }
            manyCatsTooltipCache[row] = tip;
            return tip;
        }

        private static string ManyCatsText(string key, bool fallbackToKey)
        {
            if (string.IsNullOrEmpty(key))
            {
                return string.Empty;
            }
            if (key.CanTranslate())
            {
                return key.Translate().ToString();
            }
            return fallbackToKey ? key : string.Empty;
        }

    }
}
