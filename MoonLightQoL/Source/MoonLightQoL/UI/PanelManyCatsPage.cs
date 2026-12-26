using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using MoonLightQoL.ManyCats;
using MoonLightQoL.Theme;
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

        private const float ManyCatsRowPadX = 14f;
        private const float ManyCatsRowPadY = 8f;
        private const float ManyCatsRowGap = 6f;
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
        private bool manyCatsLayoutValid;
        private List<ManyCatsRow> manyCatsLayoutRows;
        private int manyCatsLayoutRowCount = -1;
        private int manyCatsLayoutTabIndex = -1;
        private float manyCatsLayoutContentWidth = -1f;
        private float manyCatsLayoutTotalHeight;
        private object manyCatsLayoutLanguage;
        private int manyCatsLayoutColorCount = -1;
        private string manyCatsSearchQuery = string.Empty;
        private List<ManyCatsRow> manyCatsSearchRows;
        private string manyCatsSearchCachedQuery;
        private object manyCatsSearchLanguage;
        private int manyCatsSearchMatchCount;

        private bool IsManyCatsSearchActive => !string.IsNullOrWhiteSpace(manyCatsSearchQuery);

        private void DrawManyCatsPage(Rect rect)
        {
            if (!ManyCatsBridge.IsAvailable)
            {
                return;
            }
            float y = rect.y;
            Rect enableAllRect = new Rect(rect.xMax - 280f, y + 2f, 280f, Mathf.Max(28f, PageTitleHeight - 4f));
            DrawPageTitle(new Rect(rect.x, y, Mathf.Max(120f, rect.width - 296f), PageTitleHeight), ManyCatsText("MLQ.ManyCatsTitle", true));
            if (DrawButton(enableAllRect, ManyCatsText("MCT_Settings_EnableAllFeatures", true), false, true, 77001))
            {
                ConfirmEnableAllFeatures();
            }
            string enableAllTip = ManyCatsText("MCT_Settings_EnableAllFeatures_Tooltip", false);
            if (!string.IsNullOrEmpty(enableAllTip))
            {
                TooltipHandler.TipRegion(enableAllRect, enableAllTip);
            }
            y += PageTitleHeight + 6f;
            y += DrawWrappedText(rect.x, y, rect.width, ManyCatsText("MLQ.ManyCatsDesc", true), MD3Theme.OnSurfaceVariant, GameFont.Small) + 8f;

            y += DrawManyCatsSearchRow(rect.x, y, rect.width) + 8f;

            bool fluentTabs = MD3Theme.IsFluent;
            float tabGap = fluentTabs ? 4f : 0f;
            float tabWidth = Mathf.Max(60f, (rect.width - tabGap * 3f) / 4f);
            Rect tabRow = new Rect(rect.x, y, rect.width, 34f);
            if (fluentTabs)
            {
                // WinUI 3 Pivot / Segmented Tabs：浅层容器底槽（比 Layer 1 更深一档），选中项在其上抬起。
                MD3Widgets.DrawRoundedRect(tabRow, MD3Theme.Surface, 6f);
            }
            else
            {
                // MD3 Primary Tabs：底部全宽 1px OutlineVariant 分割线。
                MD3Widgets.DrawRoundedRect(new Rect(tabRow.x, tabRow.yMax - 1f, tabRow.width, 1f), MD3Theme.OutlineVariant, 0f);
            }
            for (int i = 0; i < ManyCatsTabKeys.Length; i++)
            {
                Rect tabRect = new Rect(tabRow.x + i * (tabWidth + tabGap), tabRow.y, tabWidth, tabRow.height);
                if (DrawManyCatsTab(tabRect, ManyCatsText(ManyCatsTabKeys[i], true), i == manyCatsTabIndex, 77100 + i))
                {
                    if (manyCatsTabIndex != i)
                    {
                        manyCatsTabIndex = i;
                        manyCatsScrollPosition = Vector2.zero;
                        InvalidateManyCatsLayout();
                    }
                }
            }
            y += tabRow.height + 10f;

            Rect scrollRect = new Rect(rect.x, y, rect.width, Mathf.Max(0f, rect.yMax - y));
            if (scrollRect.height > 12f)
            {
                DrawManyCatsContent(scrollRect);
            }
        }

        private static float MeasureManyCatsTabLabelWidth(string label, GameFont font)
        {
            GameFont oldFont = Text.Font;
            Text.Font = font;
            float width = Text.CalcSize(label).x;
            Text.Font = oldFont;
            return width;
        }

        private static bool DrawManyCatsTab(Rect rect, string label, bool selected, int animId)
        {
            float active = UiAnim.State(animId, selected, 18f);
            bool hovered = Mouse.IsOver(rect);
            float hover = UiAnim.State(animId + 500, hovered && !selected, 22f);
            float labelWidth = MeasureManyCatsTabLabelWidth(label, GameFont.Small);
            if (MD3Theme.IsFluent)
            {
                // WinUI 3 Pivot / Segmented Tabs：底槽之上选中项抬起为 ControlFill
                //（4px 圆角 + 1px 玻璃细描边 + 顶部 1px 微亮高光）+ 底部居中 2px 短 Accent 指示条。
                const float radius = 4f;
                Rect itemRect = new Rect(rect.x + 1f, rect.y + 3f, Mathf.Max(4f, rect.width - 2f), Mathf.Max(4f, rect.height - 6f));
                if (hover > 0.005f && active < 0.995f)
                {
                    MD3Widgets.DrawRoundedRect(itemRect, UiAnim.WithAlphaMul(MD3Theme.SubtleFill, hover * (1f - active)), radius);
                }
                if (active > 0.005f)
                {
                    Color fill = MD3Theme.WithAlpha(MD3Theme.ControlFill, active);
                    Color border = MD3Theme.WithAlpha(MD3Theme.OutlineVariant, MD3Theme.OutlineVariant.a * active);
                    MD3Widgets.DrawRoundedRectOutline(itemRect, border, radius, 1f, fill);
                    if (active > 0.5f)
                    {
                        MD3Widgets.DrawFluentTopHighlight(itemRect, radius);
                    }
                    float barWidth = Mathf.Min(itemRect.width * 0.55f, Mathf.Max(20f, labelWidth + 12f));
                    const float barHeight = 2f;
                    Rect bar = new Rect(itemRect.center.x - barWidth * 0.5f, itemRect.yMax - barHeight - 1f, barWidth, barHeight);
                    MD3Widgets.DrawRoundedRect(bar, MD3Theme.WithAlpha(MD3Theme.Primary, active), 1f);
                }
                Color fluentTextColor = Color.Lerp(MD3Theme.OnSurfaceVariant, MD3Theme.OnSurface, active);
                MD3Text.DrawLabel(itemRect, label, fluentTextColor, TextAnchor.MiddleCenter, GameFont.Small);
            }
            else
            {
                // MD3 Primary Tabs：底色透明（底部分割线由调用方绘制）；选中文字 Primary +
                // 紧贴分割线上方 3px 高、顶部圆角的 Primary 激活指示条；未选中文字 OnSurfaceVariant。
                const float radius = 8f;
                if (hover > 0.005f && active < 0.995f)
                {
                    Rect hoverRect = new Rect(rect.x + 2f, rect.y + 2f, Mathf.Max(1f, rect.width - 4f), Mathf.Max(1f, rect.height - 6f));
                    MD3Widgets.DrawRoundedRect(hoverRect, UiAnim.WithAlphaMul(MD3Theme.HoverStateLayer, hover * (1f - active)), radius);
                }
                Color textColor = Color.Lerp(MD3Theme.OnSurfaceVariant, MD3Theme.Primary, active);
                MD3Text.DrawLabel(rect, label, textColor, TextAnchor.MiddleCenter, GameFont.Small);
                if (active > 0.005f)
                {
                    float barWidth = Mathf.Clamp(labelWidth + 12f, 28f, Mathf.Max(28f, rect.width - 8f));
                    const float barHeight = 3f;
                    Rect bar = new Rect(rect.center.x - barWidth * 0.5f, rect.yMax - barHeight - 1f, barWidth, barHeight);
                    MD3Widgets.DrawRoundedRect(bar, MD3Theme.WithAlpha(MD3Theme.Primary, active), 1.5f);
                }
            }
            return Widgets.ButtonInvisible(rect);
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
            string newQuery = MD3Widgets.MD3TextField(fieldRect, manyCatsSearchQuery ?? string.Empty, 77900, true, hint);
            if (!string.Equals(newQuery, manyCatsSearchQuery, StringComparison.Ordinal))
            {
                manyCatsSearchQuery = newQuery ?? string.Empty;
                OnManyCatsSearchChanged();
            }

            if (IsManyCatsSearchActive)
            {
                EnsureManyCatsSearchResults();
                DrawLabelVerticallyCentered(
                    countRect,
                    "MLQ.ManyCatsSearchMatches".Translate(manyCatsSearchMatchCount),
                    MD3Theme.OnSurfaceVariant,
                    TextAnchor.MiddleRight,
                    GameFont.Small);
            }
            bool canClear = IsManyCatsSearchActive;
            if (DrawMiniButton(clearRect, "MLQ.ManyCatsSearchClear".Translate(), canClear, 77901))
            {
                manyCatsSearchQuery = string.Empty;
                OnManyCatsSearchChanged();
            }
            TooltipHandler.TipRegion(clearRect, "MLQ.ManyCatsSearchClearTip".Translate());
            return rowHeight;
        }

        private void OnManyCatsSearchChanged()
        {
            manyCatsSearchRows = null;
            manyCatsSearchCachedQuery = null;
            manyCatsSearchLanguage = null;
            manyCatsSearchMatchCount = 0;
            manyCatsScrollPosition.y = 0f;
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
                        result.Add(new ManyCatsRow
                        {
                            Kind = ManyCatsRowKind.Header,
                            FallbackLabel = ManyCatsText(ManyCatsTabKeys[tab], true)
                        });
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
            if (rows == null || rows.Count == 0)
            {
                if (searching)
                {
                    MD3Text.DrawLabel(
                        new Rect(viewRect.x + 8f, viewRect.y + Mathf.Max(16f, viewRect.height * 0.28f), Mathf.Max(20f, viewRect.width - 16f), 28f),
                        "MLQ.ManyCatsSearchEmpty".Translate(),
                        MD3Theme.OnSurfaceVariant,
                        TextAnchor.MiddleCenter,
                        GameFont.Small);
                }
                return;
            }
            float contentWidth = Mathf.Max(160f, viewRect.width - ScrollbarReserve);
            int columns = ManyCatsColumnsForWidth(contentWidth);
            float columnWidth = columns > 1
                ? Mathf.Max(120f, (contentWidth - ManyCatsRowGap * (columns - 1)) / columns)
                : contentWidth;
            EnsureManyCatsLayout(rows, contentWidth, columns, columnWidth);

            float totalHeight = manyCatsLayoutTotalHeight;
            float maxScroll = Mathf.Max(0f, totalHeight - viewRect.height);
            manyCatsScrollPosition.x = 0f;
            manyCatsScrollPosition.y = Mathf.Clamp(manyCatsScrollPosition.y, 0f, maxScroll);

            Rect contentRect = new Rect(0f, 0f, contentWidth, totalHeight);
            MD3Widgets.MD3BeginScrollView(viewRect, ref manyCatsScrollPosition, contentRect);
            try
            {
                manyCatsScrollPosition.y = Mathf.Clamp(manyCatsScrollPosition.y, 0f, maxScroll);
                float viewTop = manyCatsScrollPosition.y;
                float viewBottom = viewTop + viewRect.height;
                List<ManyCatsLayoutEntry> layout = manyCatsLayoutEntries;
                for (int i = 0; i < layout.Count; i++)
                {
                    ManyCatsLayoutEntry entry = layout[i];
                    if (entry.Y + entry.Height < viewTop - 1f || entry.Y > viewBottom + 1f)
                    {
                        continue;
                    }
                    if (entry.FullWidth)
                    {
                        DrawManyCatsRow(new Rect(0f, entry.Y, contentWidth, entry.Height), entry.Rows[0], entry.Indices[0]);
                    }
                    else
                    {
                        for (int k = 0; k < entry.Rows.Length; k++)
                        {
                            Rect rowRect = new Rect(k * (columnWidth + ManyCatsRowGap), entry.Y, columnWidth, entry.Height);
                            DrawManyCatsRow(rowRect, entry.Rows[k], entry.Indices[k]);
                        }
                    }
                }
            }
            finally
            {
                MD3Widgets.MD3EndScrollView(viewRect, ref manyCatsScrollPosition, totalHeight, 5112, 8f);
            }
        }

        private void EnsureManyCatsLayout(List<ManyCatsRow> rows, float contentWidth, int columns, float columnWidth)
        {
            object activeLanguage = LanguageDatabase.activeLanguage;
            bool languageChanged = !ReferenceEquals(manyCatsLayoutLanguage, activeLanguage);
            int colorCount = ManyCatsRangeFinderColorCount();
            if (!manyCatsLayoutValid
                || languageChanged
                || !ReferenceEquals(manyCatsLayoutRows, rows)
                || manyCatsLayoutRowCount != rows.Count
                || manyCatsLayoutTabIndex != manyCatsTabIndex
                || manyCatsLayoutColorCount != colorCount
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
                y += rowHeight + ManyCatsRowGap;
                i += count - 1;
            }
            manyCatsLayoutTotalHeight = manyCatsLayoutEntries.Count > 0 ? Mathf.Max(0f, y - ManyCatsRowGap) : 0f;
            manyCatsLayoutRows = rows;
            manyCatsLayoutRowCount = rows.Count;
            manyCatsLayoutTabIndex = manyCatsTabIndex;
            manyCatsLayoutColorCount = ManyCatsRangeFinderColorCount();
            manyCatsLayoutContentWidth = contentWidth;
            manyCatsLayoutValid = true;
        }

        private static int ManyCatsRangeFinderColorCount()
        {
            IList colors = ManyCatsBridge.GetRangeFinderColors();
            return colors?.Count ?? -1;
        }

        private void InvalidateManyCatsLayout()
        {
            manyCatsLayoutValid = false;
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
            Find.WindowStack?.Add(new Dialog_MD3Confirm(title, text, confirmLabel, cancelLabel, () =>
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
