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
            public ManyCatsRow Left;
            public ManyCatsRow Right;
            public int LeftIndex;
            public int RightIndex;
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
                    }
                }
            }
            y += tabRow.height + 10f;

            Rect scrollRect = new Rect(rect.x, y, rect.width, Mathf.Max(0f, rect.yMax - y));
            if (scrollRect.height > 12f)
            {
                DrawManyCatsContent(scrollRect);
            }
            FlushManyCatsPendingSavesIfReady();
        }

        private void DrawManyCatsContent(Rect viewRect)
        {
            List<ManyCatsRow> rows = GetManyCatsRows(manyCatsTabIndex);
            if (rows == null || rows.Count == 0)
            {
                return;
            }
            float contentWidth = Mathf.Max(160f, viewRect.width - ScrollbarReserve);
            bool twoColumns = contentWidth >= TwoColumnBreakpoint;
            float columnWidth = twoColumns ? Mathf.Max(120f, (contentWidth - ManyCatsRowGap) * 0.5f) : contentWidth;

            var layout = new List<ManyCatsLayoutEntry>();
            float y = 0f;
            for (int i = 0; i < rows.Count; i++)
            {
                ManyCatsRow row = rows[i];
                bool fullWidth = !twoColumns || ManyCatsRowIsFullWidth(row);
                var entry = new ManyCatsLayoutEntry
                {
                    Left = row,
                    LeftIndex = i,
                    Y = y,
                    FullWidth = fullWidth
                };
                if (fullWidth)
                {
                    entry.Height = MeasureManyCatsRowHeight(row, contentWidth);
                }
                else if (i + 1 < rows.Count && !ManyCatsRowIsFullWidth(rows[i + 1]))
                {
                    entry.Right = rows[i + 1];
                    entry.RightIndex = i + 1;
                    entry.Height = Mathf.Max(
                        MeasureManyCatsRowHeight(row, columnWidth),
                        MeasureManyCatsRowHeight(entry.Right, columnWidth));
                    i++;
                }
                else
                {
                    entry.Height = MeasureManyCatsRowHeight(row, columnWidth);
                }
                layout.Add(entry);
                y += entry.Height + ManyCatsRowGap;
            }
            float totalHeight = layout.Count > 0 ? Mathf.Max(0f, y - ManyCatsRowGap) : 0f;

            float maxScroll = Mathf.Max(0f, totalHeight - viewRect.height);
            manyCatsScrollPosition.x = 0f;
            manyCatsScrollPosition.y = Mathf.Clamp(manyCatsScrollPosition.y, 0f, maxScroll);

            Rect contentRect = new Rect(0f, 0f, contentWidth, totalHeight);
            MD3Widgets.MD3BeginScrollView(viewRect, ref manyCatsScrollPosition, contentRect);
            try
            {
                for (int i = 0; i < layout.Count; i++)
                {
                    manyCatsScrollPosition.y = Mathf.Clamp(manyCatsScrollPosition.y, 0f, Mathf.Max(0f, totalHeight - viewRect.height));
                    ManyCatsLayoutEntry entry = layout[i];
                    if (entry.FullWidth)
                    {
                        DrawManyCatsRow(new Rect(0f, entry.Y, contentWidth, entry.Height), entry.Left, entry.LeftIndex);
                    }
                    else
                    {
                        DrawManyCatsRow(new Rect(0f, entry.Y, columnWidth, entry.Height), entry.Left, entry.LeftIndex);
                        if (entry.Right != null)
                        {
                            DrawManyCatsRow(new Rect(columnWidth + ManyCatsRowGap, entry.Y, columnWidth, entry.Height), entry.Right, entry.RightIndex);
                        }
                    }
                }
            }
            finally
            {
                MD3Widgets.MD3EndScrollView(viewRect, ref manyCatsScrollPosition, totalHeight, 5112, 8f);
            }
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
            Find.WindowStack?.Add(Dialog_MessageBox.CreateConfirmation(text, () =>
            {
                ManyCatsBridge.FlushPendingSaves(force: true);
                ManyCatsBridge.InvokeEnableAllFeatures();
            }, false, title));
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

        private static string GetManyCatsLabel(ManyCatsRow row)
        {
            string text = ManyCatsText(row.LabelKey, false);
            if (!string.IsNullOrEmpty(text))
            {
                return text;
            }
            if (!string.IsNullOrEmpty(row.FallbackLabel))
            {
                return row.FallbackLabel;
            }
            return row.LabelKey ?? row.Member ?? string.Empty;
        }

        private static string GetManyCatsTooltip(ManyCatsRow row)
        {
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
