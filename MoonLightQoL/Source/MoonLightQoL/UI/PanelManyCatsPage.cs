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

            float tabGap = 8f;
            float tabWidth = Mathf.Max(60f, (rect.width - tabGap * 3f) / 4f);
            Rect tabRow = new Rect(rect.x, y, rect.width, 34f);
            for (int i = 0; i < ManyCatsTabKeys.Length; i++)
            {
                Rect tabRect = new Rect(tabRow.x + i * (tabWidth + tabGap), tabRow.y, tabWidth, tabRow.height);
                if (DrawButton(tabRect, ManyCatsText(ManyCatsTabKeys[i], true), i == manyCatsTabIndex, true, 77100 + i))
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

        private void DrawManyCatsContent(Rect viewRect)
        {
            List<ManyCatsRow> rows = GetManyCatsRows(manyCatsTabIndex);
            if (rows == null || rows.Count == 0)
            {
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
            if (!manyCatsLayoutValid
                || languageChanged
                || !ReferenceEquals(manyCatsLayoutRows, rows)
                || manyCatsLayoutRowCount != rows.Count
                || manyCatsLayoutTabIndex != manyCatsTabIndex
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
            manyCatsLayoutContentWidth = contentWidth;
            manyCatsLayoutValid = true;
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
