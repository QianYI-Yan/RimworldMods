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
        private enum ManyCatsRowKind
        {
            Header,
            Info,
            Bool,
            IntSlider,
            FloatSlider,
            KeyCycle,
            ScopeToggle,
            SkillCap,
            Button,
            ColorList,
            EnumCycle,
            AutoTextField
        }

        private sealed class ManyCatsRow
        {
            public ManyCatsRowKind Kind;
            public string Member;
            public string LabelKey;
            public string TooltipKey;
            public string ExtraTooltipKey;
            public string FallbackLabel;
            public bool Maintenance;
            public bool Indent;
            public bool AutoDiscovered;
            public Type FieldType;
            public object[] EnumValues;
            public int AutoFieldId;
            public float Min;
            public float Max;
            public float Step;
            public string[] OptionLabelKeys;
            public string ActionName;
            public string ValueSuffix;
            public bool HasResetButton;
            public string ResetLabelKey;
        }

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

        private float MeasureManyCatsDescriptionHeight(ManyCatsRow row, float width)
        {
            string tip = GetManyCatsTooltip(row);
            return string.IsNullOrEmpty(tip) ? 0f : CalcWrappedHeight(tip, width);
        }

        private float MeasureManyCatsRowHeight(ManyCatsRow row, float width)
        {
            float innerWidth = Mathf.Max(40f, width - ManyCatsRowPadX * 2f);
            float descriptionHeight = MeasureManyCatsDescriptionHeight(row, innerWidth);
            float descriptionExtra = descriptionHeight > 0f ? ManyCatsRowDescGap + descriptionHeight : 0f;
            switch (row.Kind)
            {
                case ManyCatsRowKind.Header:
                    return ManyCatsHeaderHeight;
                case ManyCatsRowKind.Info:
                    return CalcWrappedHeight(GetManyCatsLabel(row), innerWidth) + 8f;
                case ManyCatsRowKind.Button:
                    return ManyCatsRowPadY * 2f + ManyCatsButtonHeight + descriptionExtra;
                case ManyCatsRowKind.Bool:
                {
                    float labelWidth = Mathf.Max(40f, innerWidth - 46f - 14f - 12f);
                    float topHeight = Mathf.Max(ManyCatsControlHeight, CalcWrappedHeight(GetManyCatsLabel(row), labelWidth));
                    return ManyCatsRowPadY * 2f + topHeight + descriptionExtra;
                }
                case ManyCatsRowKind.KeyCycle:
                case ManyCatsRowKind.ScopeToggle:
                case ManyCatsRowKind.EnumCycle:
                {
                    float labelWidth = Mathf.Max(40f, innerWidth - 164f - 12f);
                    float topHeight = Mathf.Max(ManyCatsControlHeight, CalcWrappedHeight(GetManyCatsLabel(row), labelWidth));
                    return ManyCatsRowPadY * 2f + topHeight + descriptionExtra;
                }
                case ManyCatsRowKind.IntSlider:
                case ManyCatsRowKind.FloatSlider:
                {
                    float valueReserve = row.HasResetButton ? 190f : 96f;
                    float labelWidth = Mathf.Max(40f, innerWidth - valueReserve);
                    float topHeight = Mathf.Max(24f, CalcWrappedHeight(GetManyCatsLabel(row), labelWidth));
                    return ManyCatsRowPadY * 2f + topHeight + 4f + 24f + descriptionExtra;
                }
                case ManyCatsRowKind.SkillCap:
                {
                    float labelWidth = Mathf.Max(40f, innerWidth - 132f);
                    float height = ManyCatsRowPadY * 2f + Mathf.Max(ManyCatsControlHeight, CalcWrappedHeight(GetManyCatsLabel(row), labelWidth));
                    if (!TryParseSkillCapBuffer(out _))
                    {
                        height += 2f + CalcWrappedHeight(GetSkillCapInvalidText(), innerWidth);
                    }
                    return height + descriptionExtra;
                }
                case ManyCatsRowKind.AutoTextField:
                {
                    float labelWidth = Mathf.Max(40f, innerWidth - 152f);
                    float height = ManyCatsRowPadY * 2f + Mathf.Max(ManyCatsControlHeight, CalcWrappedHeight(GetManyCatsLabel(row), labelWidth));
                    if (IsAutoTextFieldInvalid(row))
                    {
                        height += 2f + CalcWrappedHeight(GetAutoFieldInvalidText(row), innerWidth);
                    }
                    return height + descriptionExtra;
                }
                case ManyCatsRowKind.ColorList:
                {
                    IList colors = ManyCatsBridge.GetRangeFinderColors();
                    int count = colors?.Count ?? 0;
                    return 26f + 6f + 32f + 8f + count * (ManyCatsColorRowHeight + 4f);
                }
                default:
                    return ManyCatsBoolRowMinHeight;
            }
        }

        private void DrawManyCatsRow(Rect rect, ManyCatsRow row, int index)
        {
            int animBase = 700000 + manyCatsTabIndex * 1000 + index * 4;
            switch (row.Kind)
            {
                case ManyCatsRowKind.Header:
                    DrawManyCatsHeader(rect, row);
                    break;
                case ManyCatsRowKind.Info:
                    DrawWrappedText(rect.x + 4f, rect.y + 4f, rect.width - 8f, GetManyCatsLabel(row), MD3Theme.OnSurfaceVariant, GameFont.Small);
                    break;
                case ManyCatsRowKind.Bool:
                    DrawManyCatsBoolRow(rect, row, animBase);
                    break;
                case ManyCatsRowKind.IntSlider:
                case ManyCatsRowKind.FloatSlider:
                    DrawManyCatsSliderRow(rect, row, animBase);
                    break;
                case ManyCatsRowKind.KeyCycle:
                    DrawManyCatsCycleRow(rect, row, animBase, true);
                    break;
                case ManyCatsRowKind.ScopeToggle:
                    DrawManyCatsCycleRow(rect, row, animBase, false);
                    break;
                case ManyCatsRowKind.SkillCap:
                    DrawManyCatsSkillCapRow(rect, row, animBase);
                    break;
                case ManyCatsRowKind.Button:
                    DrawManyCatsButtonRow(rect, row, animBase);
                    break;
                case ManyCatsRowKind.ColorList:
                    DrawManyCatsColorListRow(rect, row, animBase);
                    break;
                case ManyCatsRowKind.EnumCycle:
                    DrawManyCatsEnumCycleRow(rect, row, animBase);
                    break;
                case ManyCatsRowKind.AutoTextField:
                    DrawManyCatsAutoTextFieldRow(rect, row, animBase);
                    break;
            }
        }

        private void DrawManyCatsHeader(Rect rect, ManyCatsRow row)
        {
            string text = GetManyCatsLabel(row);
            if (!string.IsNullOrEmpty(text))
            {
                text = text.Trim('-', ' ', '─');
            }
            float y = rect.y + (rect.height - 22f) * 0.5f;
            DrawLabelVerticallyCentered(
                new Rect(rect.x + 4f, y, Mathf.Max(20f, rect.width - 8f), 22f),
                text,
                MD3Theme.Primary,
                TextAnchor.MiddleLeft,
                GameFont.Medium);
            Color lineColor = MD3Theme.Outline;
            lineColor.a = 0.35f;
            MD3Widgets.DrawRoundedRect(new Rect(rect.x + 4f, rect.yMax - 3f, Mathf.Max(0f, rect.width - 8f), 1f), lineColor, 0.5f);
        }

        private void DrawManyCatsBoolRow(Rect rect, ManyCatsRow row, int animBase)
        {
            bool value = row.Maintenance ? ManyCatsBridge.GetMaintenanceBool(row.Member) : ManyCatsBridge.GetMainBool(row.Member);
            MD3Widgets.DrawRoundedRect(rect, row.Indent ? MD3Theme.SurfaceContainerHigh : MD3Theme.SurfaceContainer, 8f);
            float innerX = rect.x + ManyCatsRowPadX;
            float innerWidth = Mathf.Max(40f, rect.width - ManyCatsRowPadX * 2f);
            float labelWidth = Mathf.Max(40f, innerWidth - 46f - 14f - 12f);
            string label = GetManyCatsLabel(row);
            float labelHeight = CalcWrappedHeight(label, labelWidth);
            float topY = rect.y + ManyCatsRowPadY;
            float topHeight = Mathf.Max(ManyCatsControlHeight, labelHeight);
            DrawWrappedText(innerX, topY + (topHeight - labelHeight) * 0.5f, labelWidth, label, MD3Theme.OnSurface, GameFont.Small);

            Rect toggleRect = new Rect(rect.xMax - ManyCatsRowPadX - 46f, topY + (topHeight - ManyCatsControlHeight) * 0.5f, 46f, ManyCatsControlHeight);
            bool newValue = MD3Widgets.MD3ToggleSwitch(toggleRect, value, animBase + 1);
            if (newValue != value)
            {
                if (row.Maintenance)
                {
                    ManyCatsBridge.SetMaintenanceBool(row.Member, newValue);
                }
                else
                {
                    ManyCatsBridge.SetMainBool(row.Member, newValue);
                }
            }

            string tip = GetManyCatsTooltip(row);
            if (!string.IsNullOrEmpty(tip))
            {
                DrawWrappedText(innerX, topY + topHeight + ManyCatsRowDescGap, innerWidth, tip, MD3Theme.OnSurfaceVariant, GameFont.Small);
            }
        }

        private void DrawManyCatsSliderRow(Rect rect, ManyCatsRow row, int animBase)
        {
            MD3Widgets.DrawRoundedRect(rect, MD3Theme.SurfaceContainer, 8f);
            float innerX = rect.x + ManyCatsRowPadX;
            float innerWidth = Mathf.Max(60f, rect.width - ManyCatsRowPadX * 2f);

            float valueReserve = row.HasResetButton ? 190f : 96f;
            float labelWidth = Mathf.Max(40f, innerWidth - valueReserve);
            string label = GetManyCatsLabel(row);
            float labelHeight = CalcWrappedHeight(label, labelWidth);
            float topY = rect.y + ManyCatsRowPadY;
            float topHeight = Mathf.Max(24f, labelHeight);
            DrawWrappedText(innerX, topY + (topHeight - labelHeight) * 0.5f, labelWidth, label, MD3Theme.OnSurface, GameFont.Small);

            float currentValue;
            if (row.Kind == ManyCatsRowKind.IntSlider)
            {
                currentValue = ManyCatsBridge.GetMainInt(row.Member);
            }
            else
            {
                currentValue = ManyCatsBridge.GetMainFloat(row.Member);
            }
            string valueText = row.Kind == ManyCatsRowKind.IntSlider
                ? Mathf.RoundToInt(currentValue) + row.ValueSuffix
                : currentValue.ToString("0.0") + row.ValueSuffix;

            float valueWidth = row.HasResetButton ? 86f : 90f;
            Rect valueRect = new Rect(rect.xMax - ManyCatsRowPadX - (row.HasResetButton ? 86f + 8f + 92f : valueWidth), topY, valueWidth, 24f);
            DrawLabelVerticallyCentered(valueRect, valueText, MD3Theme.OnSurfaceVariant, TextAnchor.MiddleRight, GameFont.Small);

            if (row.HasResetButton)
            {
                Rect resetRect = new Rect(rect.xMax - ManyCatsRowPadX - 90f, topY, 90f, 24f);
                if (MD3Widgets.MD3Button(resetRect, ManyCatsText(row.ResetLabelKey, true), false, animBase + 2))
                {
                    if (row.Kind == ManyCatsRowKind.IntSlider)
                    {
                        ManyCatsBridge.SetMainIntDeferred(row.Member, Mathf.RoundToInt(row.Min));
                    }
                    else
                    {
                        ManyCatsBridge.SetMainFloatDeferred(row.Member, 1f);
                    }
                }
            }

            Rect sliderRect = new Rect(innerX, topY + topHeight + 4f, innerWidth, 24f);
            float updated;
            if (row.Kind == ManyCatsRowKind.IntSlider)
            {
                updated = MD3Widgets.MD3Slider(sliderRect, currentValue, row.Min, row.Max, animBase + 3);
                int min = Mathf.RoundToInt(row.Min);
                int max = Mathf.RoundToInt(row.Max);
                int newValue = Mathf.Clamp(Mathf.RoundToInt(updated), min, max);
                if (newValue != Mathf.RoundToInt(currentValue))
                {
                    ManyCatsBridge.SetMainIntDeferred(row.Member, newValue);
                }
            }
            else
            {
                updated = MD3Widgets.MD3Slider(sliderRect, currentValue, row.Min, row.Max, animBase + 3);
                float step = Mathf.Max(0.0001f, row.Step);
                float newValue = Mathf.Clamp(Mathf.Round(updated / step) * step, row.Min, row.Max);
                if (Mathf.Abs(newValue - currentValue) > 0.0001f)
                {
                    ManyCatsBridge.SetMainFloatDeferred(row.Member, newValue);
                }
            }

            string tip = GetManyCatsTooltip(row);
            if (!string.IsNullOrEmpty(tip))
            {
                DrawWrappedText(innerX, sliderRect.yMax + ManyCatsRowDescGap, innerWidth, tip, MD3Theme.OnSurfaceVariant, GameFont.Small);
            }
        }

        private void DrawManyCatsCycleRow(Rect rect, ManyCatsRow row, int animBase, bool isKeyCycle)
        {
            MD3Widgets.DrawRoundedRect(rect, MD3Theme.SurfaceContainer, 8f);
            float innerX = rect.x + ManyCatsRowPadX;
            float innerWidth = Mathf.Max(60f, rect.width - ManyCatsRowPadX * 2f);
            float labelWidth = Mathf.Max(40f, innerWidth - 164f - 12f);
            string label = GetManyCatsLabel(row);
            float labelHeight = CalcWrappedHeight(label, labelWidth);
            float topY = rect.y + ManyCatsRowPadY;
            float topHeight = Mathf.Max(ManyCatsControlHeight, labelHeight);
            DrawWrappedText(innerX, topY + (topHeight - labelHeight) * 0.5f, labelWidth, label, MD3Theme.OnSurface, GameFont.Small);

            Rect buttonRect = new Rect(rect.xMax - ManyCatsRowPadX - 156f, topY + (topHeight - ManyCatsControlHeight) * 0.5f, 156f, ManyCatsControlHeight);
            string currentText;
            if (isKeyCycle)
            {
                int value = row.Maintenance ? ManyCatsBridge.GetMaintenanceInt(row.Member) : ManyCatsBridge.GetMainInt(row.Member);
                int count = row.OptionLabelKeys?.Length ?? 0;
                int clamped = count > 0 ? ((value % count) + count) % count : 0;
                currentText = count > 0 ? ManyCatsText(row.OptionLabelKeys[clamped], true) : value.ToString(CultureInfo.InvariantCulture);
                if (MD3Widgets.MD3Button(buttonRect, currentText, false, animBase + 1))
                {
                    int newValue = count > 0 ? (clamped + 1) % count : value + 1;
                    if (row.Maintenance)
                    {
                        ManyCatsBridge.SetMaintenanceInt(row.Member, newValue);
                    }
                    else
                    {
                        ManyCatsBridge.SetMainInt(row.Member, newValue);
                    }
                }
            }
            else
            {
                bool value = row.Maintenance ? ManyCatsBridge.GetMaintenanceBool(row.Member) : ManyCatsBridge.GetMainBool(row.Member);
                string[] keys = row.OptionLabelKeys;
                string optionKey = keys != null && keys.Length >= 2 ? keys[value ? 1 : 0] : null;
                currentText = string.IsNullOrEmpty(optionKey) ? value.ToString() : ManyCatsText(optionKey, true);
                if (MD3Widgets.MD3Button(buttonRect, currentText, false, animBase + 1))
                {
                    bool newValue = !value;
                    if (row.Maintenance)
                    {
                        ManyCatsBridge.SetMaintenanceBool(row.Member, newValue);
                    }
                    else
                    {
                        ManyCatsBridge.SetMainBool(row.Member, newValue);
                    }
                }
            }

            string tip = GetManyCatsTooltip(row);
            if (!string.IsNullOrEmpty(tip))
            {
                DrawWrappedText(innerX, topY + topHeight + ManyCatsRowDescGap, innerWidth, tip, MD3Theme.OnSurfaceVariant, GameFont.Small);
            }
        }

        private void DrawManyCatsSkillCapRow(Rect rect, ManyCatsRow row, int animBase)
        {
            MD3Widgets.DrawRoundedRect(rect, MD3Theme.SurfaceContainer, 8f);
            float innerX = rect.x + ManyCatsRowPadX;
            float innerWidth = Mathf.Max(60f, rect.width - ManyCatsRowPadX * 2f);
            float labelWidth = Mathf.Max(40f, innerWidth - 132f);
            string label = GetManyCatsLabel(row);
            float labelHeight = CalcWrappedHeight(label, labelWidth);
            float topY = rect.y + ManyCatsRowPadY;
            float topHeight = Mathf.Max(ManyCatsControlHeight, labelHeight);
            DrawWrappedText(innerX, topY + (topHeight - labelHeight) * 0.5f, labelWidth, label, MD3Theme.OnSurface, GameFont.Small);

            int currentValue = ManyCatsBridge.GetMainInt("customSkillLevelCap");
            int fieldId = 78120;
            string controlName = "MD3TextField" + fieldId;
            if (!manyCatsSkillCapBufferInitialized
                || (manyCatsSkillCapBufferValue != currentValue && GUI.GetNameOfFocusedControl() != controlName))
            {
                manyCatsSkillCapBuffer = currentValue.ToString(CultureInfo.InvariantCulture);
                manyCatsSkillCapBufferValue = currentValue;
                manyCatsSkillCapBufferInitialized = true;
            }

            bool valid = TryParseSkillCapBuffer(out int parsed);
            Rect fieldRect = new Rect(rect.xMax - ManyCatsRowPadX - 120f, topY, 120f, 32f);
            string newText = MD3Widgets.MD3TextField(fieldRect, manyCatsSkillCapBuffer ?? string.Empty, fieldId, valid);
            if (!string.Equals(newText, manyCatsSkillCapBuffer, StringComparison.Ordinal))
            {
                manyCatsSkillCapBuffer = newText;
                if (TryParseSkillCapBuffer(out parsed) && parsed != currentValue)
                {
                    ManyCatsBridge.SetMainIntDeferred("customSkillLevelCap", parsed);
                    manyCatsSkillCapBufferValue = parsed;
                }
            }

            float y = topY + topHeight;
            if (!valid)
            {
                string errorText = GetSkillCapInvalidText();
                y += 2f;
                DrawWrappedText(innerX, y, innerWidth, errorText, MD3Theme.Error, GameFont.Small);
                y += CalcWrappedHeight(errorText, innerWidth);
            }

            string tip = GetManyCatsTooltip(row);
            if (!string.IsNullOrEmpty(tip))
            {
                DrawWrappedText(innerX, y + ManyCatsRowDescGap, innerWidth, tip, MD3Theme.OnSurfaceVariant, GameFont.Small);
            }
        }

        private void DrawManyCatsButtonRow(Rect rect, ManyCatsRow row, int animBase)
        {
            MD3Widgets.DrawRoundedRect(rect, MD3Theme.SurfaceContainer, 8f);
            float innerX = rect.x + ManyCatsRowPadX;
            float innerWidth = Mathf.Max(40f, rect.width - ManyCatsRowPadX * 2f);
            float topY = rect.y + ManyCatsRowPadY;
            string label = GetManyCatsLabel(row);
            Rect buttonRect = new Rect(innerX, topY, innerWidth, ManyCatsButtonHeight);
            if (DrawButton(buttonRect, label, false, true, animBase + 1))
            {
                HandleManyCatsButton(row.ActionName);
            }
            string tip = GetManyCatsTooltip(row);
            if (!string.IsNullOrEmpty(tip))
            {
                DrawWrappedText(innerX, topY + ManyCatsButtonHeight + ManyCatsRowDescGap, innerWidth, tip, MD3Theme.OnSurfaceVariant, GameFont.Small);
            }
        }

        private void DrawManyCatsColorListRow(Rect rect, ManyCatsRow row, int animBase)
        {
            float innerX = rect.x + 4f;
            float innerWidth = Mathf.Max(60f, rect.width - 8f);
            float y = rect.y;
            DrawLabelVerticallyCentered(
                new Rect(innerX, y, innerWidth, 26f),
                GetManyCatsLabel(row),
                MD3Theme.OnSurface,
                TextAnchor.MiddleLeft,
                GameFont.Small);
            y += 26f + 6f;

            float halfWidth = Mathf.Max(70f, (innerWidth - 8f) * 0.5f);
            Rect addRect = new Rect(innerX, y, halfWidth, 32f);
            Rect resetRect = new Rect(innerX + halfWidth + 8f, y, halfWidth, 32f);
            if (MD3Widgets.MD3Button(addRect, ManyCatsText("MCT_RangeFinder_AddColor", true), false, animBase + 1))
            {
                IList colors = ManyCatsBridge.GetRangeFinderColors();
                if (colors != null)
                {
                    colors.Add(RangeFinderPalette[colors.Count % RangeFinderPalette.Length]);
                    ManyCatsBridge.MarkMainDirty();
                }
            }
            if (MD3Widgets.MD3Button(resetRect, ManyCatsText("MCT_RangeFinder_ResetColors", true), false, animBase + 2))
            {
                IList colors = ManyCatsBridge.GetRangeFinderColors();
                if (colors != null && colors.Count > 0)
                {
                    colors.Clear();
                    ManyCatsBridge.MarkMainDirty();
                }
            }
            y += 32f + 8f;

            IList colorList = ManyCatsBridge.GetRangeFinderColors();
            if (colorList == null)
            {
                return;
            }
            for (int i = 0; i < colorList.Count; i++)
            {
                Color color;
                try
                {
                    color = (Color)colorList[i];
                }
                catch (Exception)
                {
                    continue;
                }
                Rect colorRow = new Rect(innerX, y, innerWidth, ManyCatsColorRowHeight);
                MD3Widgets.DrawRoundedRect(colorRow, MD3Theme.SurfaceContainer, 8f);
                Rect swatchRect = new Rect(colorRow.x + 10f, colorRow.y + (colorRow.height - 32f) * 0.5f, 32f, 32f);
                MD3Widgets.DrawRoundedRect(swatchRect, color, 6f);
                Color outline = MD3Theme.Outline;
                outline.a = 0.8f;
                MD3Widgets.DrawRoundedRectOutline(swatchRect, outline, 6f, 1f, color);

                float removeWidth = 72f;
                float slidersX = swatchRect.xMax + 10f;
                float slidersWidth = Mathf.Max(60f, colorRow.xMax - 10f - removeWidth - 8f - slidersX);
                float eachWidth = Mathf.Max(20f, (slidersWidth - 12f) / 3f);
                float changed = 0f;
                for (int channel = 0; channel < 3; channel++)
                {
                    float channelValue = channel == 0 ? color.r : (channel == 1 ? color.g : color.b);
                    Rect channelRect = new Rect(slidersX + channel * (eachWidth + 6f), colorRow.y + 12f, eachWidth, 34f);
                    DrawLabelVerticallyCentered(
                        new Rect(channelRect.x, channelRect.y, channelRect.width, 12f),
                        (channel == 0 ? "R " : (channel == 1 ? "G " : "B ")) + channelValue.ToString("0.00"),
                        MD3Theme.OnSurfaceVariant,
                        TextAnchor.MiddleLeft,
                        GameFont.Tiny);
                    float newVal = MD3Widgets.MD3Slider(new Rect(channelRect.x, channelRect.y + 14f, channelRect.width, 20f), channelValue, 0f, 1f, animBase + 10 + i * 4 + channel);
                    if (Mathf.Abs(newVal - channelValue) > 0.0001f)
                    {
                        if (channel == 0) color.r = newVal;
                        else if (channel == 1) color.g = newVal;
                        else color.b = newVal;
                        changed = 1f;
                    }
                }
                if (changed > 0f)
                {
                    color.a = 1f;
                    colorList[i] = color;
                    ManyCatsBridge.MarkMainDirty();
                }

                Rect removeRect = new Rect(colorRow.xMax - 10f - removeWidth, colorRow.y + (colorRow.height - 28f) * 0.5f, removeWidth, 28f);
                if (MD3Widgets.MD3Button(removeRect, ManyCatsText("MCT_RangeFinder_RemoveColor", true), false, animBase + 50 + i))
                {
                    colorList.RemoveAt(i);
                    i--;
                    ManyCatsBridge.MarkMainDirty();
                }
                y += ManyCatsColorRowHeight + 4f;
            }
        }

        private void DrawManyCatsEnumCycleRow(Rect rect, ManyCatsRow row, int animBase)
        {
            MD3Widgets.DrawRoundedRect(rect, MD3Theme.SurfaceContainer, 8f);
            float innerX = rect.x + ManyCatsRowPadX;
            float innerWidth = Mathf.Max(60f, rect.width - ManyCatsRowPadX * 2f);
            float labelWidth = Mathf.Max(40f, innerWidth - 164f - 12f);
            string label = GetManyCatsLabel(row);
            float labelHeight = CalcWrappedHeight(label, labelWidth);
            float topY = rect.y + ManyCatsRowPadY;
            float topHeight = Mathf.Max(ManyCatsControlHeight, labelHeight);
            DrawWrappedText(innerX, topY + (topHeight - labelHeight) * 0.5f, labelWidth, label, MD3Theme.OnSurface, GameFont.Small);

            object currentValue = row.Maintenance
                ? ManyCatsBridge.GetMaintenanceValue(row.Member)
                : ManyCatsBridge.GetMainValue(row.Member);
            object[] values = row.EnumValues ?? Array.Empty<object>();
            int index = -1;
            for (int i = 0; i < values.Length; i++)
            {
                if (Equals(values[i], currentValue))
                {
                    index = i;
                    break;
                }
            }
            string currentText = index >= 0 && values[index] != null
                ? (Enum.GetName(row.FieldType, values[index]) ?? values[index].ToString())
                : (currentValue?.ToString() ?? "-");
            Rect buttonRect = new Rect(rect.xMax - ManyCatsRowPadX - 156f, topY + (topHeight - ManyCatsControlHeight) * 0.5f, 156f, ManyCatsControlHeight);
            if (MD3Widgets.MD3Button(buttonRect, currentText, false, animBase + 1) && values.Length > 0)
            {
                int nextIndex = (Mathf.Max(0, index) + 1) % values.Length;
                object newValue = values[nextIndex];
                if (row.Maintenance)
                {
                    ManyCatsBridge.SetMaintenanceValue(row.Member, newValue);
                }
                else
                {
                    ManyCatsBridge.SetMainValue(row.Member, newValue);
                }
            }
            string tip = GetManyCatsTooltip(row);
            if (!string.IsNullOrEmpty(tip))
            {
                DrawWrappedText(innerX, topY + topHeight + ManyCatsRowDescGap, innerWidth, tip, MD3Theme.OnSurfaceVariant, GameFont.Small);
            }
        }

        private void DrawManyCatsAutoTextFieldRow(Rect rect, ManyCatsRow row, int animBase)
        {
            MD3Widgets.DrawRoundedRect(rect, MD3Theme.SurfaceContainer, 8f);
            float innerX = rect.x + ManyCatsRowPadX;
            float innerWidth = Mathf.Max(60f, rect.width - ManyCatsRowPadX * 2f);
            float labelWidth = Mathf.Max(40f, innerWidth - 152f);
            string label = GetManyCatsLabel(row);
            float labelHeight = CalcWrappedHeight(label, labelWidth);
            float topY = rect.y + ManyCatsRowPadY;
            float topHeight = Mathf.Max(ManyCatsControlHeight, labelHeight);
            DrawWrappedText(innerX, topY + (topHeight - labelHeight) * 0.5f, labelWidth, label, MD3Theme.OnSurface, GameFont.Small);

            object currentValue = row.Maintenance
                ? ManyCatsBridge.GetMaintenanceValue(row.Member)
                : ManyCatsBridge.GetMainValue(row.Member);
            string currentText = FormatAutoValue(row, currentValue);
            string bufferKey = GetAutoBufferKey(row);
            int fieldId = 80000 + row.AutoFieldId;
            string controlName = "MD3TextField" + fieldId;
            if (!manyCatsAutoBuffers.TryGetValue(bufferKey, out string buffer)
                || (GUI.GetNameOfFocusedControl() != controlName && !AutoBufferMatchesValue(row, buffer, currentValue)))
            {
                buffer = currentText;
                manyCatsAutoBuffers[bufferKey] = buffer;
            }

            bool valid = TryParseAutoBuffer(row, buffer, out object parsed);
            Rect fieldRect = new Rect(rect.xMax - ManyCatsRowPadX - 144f, topY, 144f, 32f);
            string newText = MD3Widgets.MD3TextField(fieldRect, buffer ?? string.Empty, fieldId, valid);
            if (!string.Equals(newText, buffer, StringComparison.Ordinal))
            {
                buffer = newText;
                manyCatsAutoBuffers[bufferKey] = buffer;
                if (TryParseAutoBuffer(row, buffer, out parsed) && !Equals(parsed, currentValue))
                {
                    if (row.Maintenance)
                    {
                        ManyCatsBridge.SetMaintenanceValue(row.Member, parsed);
                    }
                    else
                    {
                        ManyCatsBridge.SetMainValue(row.Member, parsed);
                    }
                }
                valid = TryParseAutoBuffer(row, buffer, out _);
            }
            float y = topY + topHeight;
            if (!valid)
            {
                string errorText = GetAutoFieldInvalidText(row);
                y += 2f;
                DrawWrappedText(innerX, y, innerWidth, errorText, MD3Theme.Error, GameFont.Small);
                y += CalcWrappedHeight(errorText, innerWidth);
            }
            string tip = GetManyCatsTooltip(row);
            if (!string.IsNullOrEmpty(tip))
            {
                DrawWrappedText(innerX, y + ManyCatsRowDescGap, innerWidth, tip, MD3Theme.OnSurfaceVariant, GameFont.Small);
            }
        }

        private static string GetAutoBufferKey(ManyCatsRow row)
        {
            return (row.Maintenance ? "maint:" : "main:") + row.Member;
        }

        private static string FormatAutoValue(ManyCatsRow row, object value)
        {
            if (row.FieldType == typeof(string))
            {
                return value as string ?? string.Empty;
            }
            if (row.FieldType == typeof(int))
            {
                return value is int intValue ? intValue.ToString(CultureInfo.InvariantCulture) : "0";
            }
            if (row.FieldType == typeof(float))
            {
                return value is float floatValue ? floatValue.ToString(CultureInfo.InvariantCulture) : "0";
            }
            return value?.ToString() ?? string.Empty;
        }

        private bool TryParseAutoBuffer(ManyCatsRow row, string text, out object value)
        {
            value = null;
            if (row.FieldType == typeof(string))
            {
                value = text ?? string.Empty;
                return true;
            }
            if (row.FieldType == typeof(int))
            {
                if (int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int intValue))
                {
                    value = intValue;
                    return true;
                }
                return false;
            }
            if (row.FieldType == typeof(float))
            {
                if (float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out float floatValue)
                    && !float.IsNaN(floatValue) && !float.IsInfinity(floatValue))
                {
                    value = floatValue;
                    return true;
                }
                return false;
            }
            return false;
        }

        private bool AutoBufferMatchesValue(ManyCatsRow row, string buffer, object currentValue)
        {
            return TryParseAutoBuffer(row, buffer, out object parsed) && Equals(parsed, currentValue);
        }

        private bool IsAutoTextFieldInvalid(ManyCatsRow row)
        {
            string key = GetAutoBufferKey(row);
            if (!manyCatsAutoBuffers.TryGetValue(key, out string buffer))
            {
                return false;
            }
            return !TryParseAutoBuffer(row, buffer, out _);
        }

        private string GetAutoFieldInvalidText(ManyCatsRow row)
        {
            const string key = "MLQ.ManyCatsAutoInvalid";
            if (key.CanTranslate())
            {
                return key.Translate(GetManyCatsLabel(row)).ToString();
            }
            return "Invalid value: " + GetManyCatsLabel(row);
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

        private static string DefaultMainLabelKey(string member)
        {
            switch (member)
            {
                case "enableAutoDestroyGearOnLethalHarvestAndHumanButchery":
                    return "MCT_Settings_EnableAutoDestroyGearOnButcheryAndLethalHarvest";
                case "enableAutoRebuildUntilTargetQuality":
                    return "MCT_Settings_EnableAutoRebuildTargetQuality";
                case "enableEmergencyLockdown":
                    return "MCT_Emergency_SettingsLabel";
                case "enableBuildMaterialStatPreview":
                    return "MCTBL_Preview";
                case "showBuildingMaterialHitPoints":
                    return "MCTBL_PreviewHP";
                case "showFloorMaterialBeauty":
                    return "MCTBL_PreviewBeauty";
                case "enableExplosionProofBridges":
                    return "MCTBL_Bridges";
                case "enableAutomaticChunkHauling":
                    return "MCTBL_ChunkHaul";
                case "autoHaulNaturalChunks":
                    return "MCTBL_HaulNatural";
                case "autoHaulSteelSlag":
                    return "MCTBL_HaulSlag";
                default:
                    return "MCT_Settings_" + char.ToUpperInvariant(member[0]) + member.Substring(1);
            }
        }

        private static List<ManyCatsRow> GetManyCatsRows(int tab)
        {
            if (manyCatsRowsByTab == null)
            {
                manyCatsRowsByTab = new List<ManyCatsRow>[4];
                for (int i = 0; i < manyCatsRowsByTab.Length; i++)
                {
                    manyCatsRowsByTab[i] = BuildManyCatsRows(i);
                }
                AppendAutoDiscoveredRows(manyCatsRowsByTab);
            }
            return manyCatsRowsByTab[Mathf.Clamp(tab, 0, manyCatsRowsByTab.Length - 1)];
        }

        private static void AppendAutoDiscoveredRows(List<ManyCatsRow>[] tabs)
        {
            if (!ManyCatsBridge.IsAvailable)
            {
                return;
            }
            var curated = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < tabs.Length; i++)
            {
                List<ManyCatsRow> list = tabs[i];
                for (int j = 0; j < list.Count; j++)
                {
                    string member = list[j].Member;
                    if (!string.IsNullOrEmpty(member))
                    {
                        curated.Add(member);
                        if (char.IsUpper(member[0]))
                        {
                            curated.Add(char.ToLowerInvariant(member[0]) + member.Substring(1));
                        }
                    }
                }
            }
            curated.Add("boomAnimalExplosionMode");

            var autoByTab = new List<ManyCatsRow>[4];
            int nextAutoId = 0;
            AppendAutoFieldsFromOwner(false, curated, autoByTab, ref nextAutoId);
            AppendAutoFieldsFromOwner(true, curated, autoByTab, ref nextAutoId);
            for (int tab = 0; tab < autoByTab.Length; tab++)
            {
                List<ManyCatsRow> autoRows = autoByTab[tab];
                if (autoRows == null || autoRows.Count == 0)
                {
                    continue;
                }
                tabs[tab].Add(new ManyCatsRow
                {
                    Kind = ManyCatsRowKind.Header,
                    LabelKey = "MLQ.ManyCatsGroupAutoDiscovered"
                });
                tabs[tab].AddRange(autoRows);
            }
        }

        private static void AppendAutoFieldsFromOwner(bool maintenance, HashSet<string> curated, List<ManyCatsRow>[] autoByTab, ref int nextAutoId)
        {
            List<ManyCatsAutoField> fields = ManyCatsAutoDiscovery.DiscoverUnmappedFields(maintenance, curated);
            for (int i = 0; i < fields.Count; i++)
            {
                ManyCatsAutoField field = fields[i];
                if (field == null || field.FieldType == null)
                {
                    continue;
                }
                int tab = Mathf.Clamp(field.Tab, 0, autoByTab.Length - 1);
                if (autoByTab[tab] == null)
                {
                    autoByTab[tab] = new List<ManyCatsRow>();
                }
                ManyCatsAutoDiscovery.ResolveAutoKeys(field.Name, out string labelKey, out string tooltipKey);
                var row = new ManyCatsRow
                {
                    Member = field.Name,
                    LabelKey = labelKey,
                    TooltipKey = tooltipKey,
                    FallbackLabel = ManyCatsAutoDiscovery.HumanizeFieldName(field.Name),
                    Maintenance = field.Maintenance,
                    FieldType = field.FieldType,
                    AutoDiscovered = true,
                    AutoFieldId = nextAutoId++
                };
                if (field.FieldType == typeof(bool))
                {
                    row.Kind = ManyCatsRowKind.Bool;
                }
                else if (field.FieldType.IsEnum)
                {
                    row.Kind = ManyCatsRowKind.EnumCycle;
                    Array values = Enum.GetValues(field.FieldType);
                    row.EnumValues = new object[values.Length];
                    values.CopyTo(row.EnumValues, 0);
                }
                else if (field.FieldType == typeof(int) || field.FieldType == typeof(float) || field.FieldType == typeof(string))
                {
                    row.Kind = ManyCatsRowKind.AutoTextField;
                }
                else
                {
                    continue;
                }
                autoByTab[tab].Add(row);
            }
        }

        private static List<ManyCatsRow> BuildManyCatsRows(int tab)
        {
            var rows = new List<ManyCatsRow>();
            switch (tab)
            {
                case 0:
                    BuildManyCatsCombatRows(rows);
                    break;
                case 1:
                    BuildManyCatsQoLRows(rows);
                    break;
                case 2:
                    BuildManyCatsDlcRows(rows);
                    break;
                default:
                    BuildManyCatsExtraRows(rows);
                    break;
            }
            return rows;
        }

        private static void AddHeader(List<ManyCatsRow> rows, string labelKey)
        {
            rows.Add(new ManyCatsRow { Kind = ManyCatsRowKind.Header, LabelKey = labelKey });
        }

        private static void AddInfo(List<ManyCatsRow> rows, string labelKey)
        {
            rows.Add(new ManyCatsRow { Kind = ManyCatsRowKind.Info, LabelKey = labelKey });
        }

        private static void AddBool(
            List<ManyCatsRow> rows,
            string member,
            string labelKey = null,
            string tooltipKey = null,
            bool indent = false,
            bool maintenance = false,
            string extraTooltipKey = null)
        {
            if (labelKey == null)
            {
                labelKey = DefaultMainLabelKey(member);
            }
            if (tooltipKey == null)
            {
                tooltipKey = labelKey + "_Tooltip";
            }
            rows.Add(new ManyCatsRow
            {
                Kind = ManyCatsRowKind.Bool,
                Member = member,
                LabelKey = labelKey,
                TooltipKey = tooltipKey,
                ExtraTooltipKey = extraTooltipKey,
                Indent = indent,
                Maintenance = maintenance
            });
        }

        private static void AddIntSlider(List<ManyCatsRow> rows, string member, string labelKey, string tooltipKey, int min, int max, string suffix = "", bool indent = false)
        {
            rows.Add(new ManyCatsRow
            {
                Kind = ManyCatsRowKind.IntSlider,
                Member = member,
                LabelKey = labelKey,
                TooltipKey = tooltipKey,
                Min = min,
                Max = max,
                ValueSuffix = suffix ?? string.Empty,
                Indent = indent
            });
        }

        private static void AddFloatSlider(List<ManyCatsRow> rows, string member, string labelKey, string tooltipKey, float min, float max, float step, string suffix = "", bool hasResetButton = false, string resetLabelKey = null)
        {
            rows.Add(new ManyCatsRow
            {
                Kind = ManyCatsRowKind.FloatSlider,
                Member = member,
                LabelKey = labelKey,
                TooltipKey = tooltipKey,
                Min = min,
                Max = max,
                Step = step,
                ValueSuffix = suffix ?? string.Empty,
                HasResetButton = hasResetButton,
                ResetLabelKey = resetLabelKey
            });
        }

        private static void AddKeyCycle(List<ManyCatsRow> rows, string member, string labelKey, string tooltipKey, string[] optionLabelKeys, bool indent = false, bool maintenance = false)
        {
            rows.Add(new ManyCatsRow
            {
                Kind = ManyCatsRowKind.KeyCycle,
                Member = member,
                LabelKey = labelKey,
                TooltipKey = tooltipKey,
                OptionLabelKeys = optionLabelKeys,
                Indent = indent,
                Maintenance = maintenance
            });
        }

        private static void AddScopeToggle(List<ManyCatsRow> rows, string member, string labelKey, string tooltipKey, string offKey, string onKey, bool indent = false)
        {
            rows.Add(new ManyCatsRow
            {
                Kind = ManyCatsRowKind.ScopeToggle,
                Member = member,
                LabelKey = labelKey,
                TooltipKey = tooltipKey,
                OptionLabelKeys = new[] { offKey, onKey },
                Indent = indent
            });
        }

        private static void AddButton(List<ManyCatsRow> rows, string actionName, string labelKey, string tooltipKey = null)
        {
            rows.Add(new ManyCatsRow
            {
                Kind = ManyCatsRowKind.Button,
                ActionName = actionName,
                LabelKey = labelKey,
                TooltipKey = tooltipKey
            });
        }

        private static void BuildManyCatsCombatRows(List<ManyCatsRow> rows)
        {
            AddHeader(rows, "MCT_Settings_Section_Combat_Damage");
            AddBool(rows, "enableNoDownedColonistWeaponDrop");
            AddBool(rows, "enableNoFriendlyDamageToColonists");
            AddBool(rows, "enableNoFriendlyDamageToColonyMechs");
            AddBool(rows, "enableNoFriendlyDamageToColonyAnimals");
            AddBool(rows, "enableNoFriendlyDamageToColonyBuildings");
            AddBool(rows, "enableFriendlyFireImmunityNeutralAllies");
            AddBool(rows, "enableTurretManualForceAttack");
            AddBool(rows, "enableFloatingDamageText");
            AddBool(rows, "floatingDamageTextShowColonists", indent: true);
            AddBool(rows, "floatingDamageTextShowHostileHumanoids", indent: true);
            AddBool(rows, "floatingDamageTextShowAnimals", indent: true);
            AddBool(rows, "floatingDamageTextShowMechanoids", indent: true);
            AddBool(rows, "enableDefenseRally");
            AddBool(rows, "enableCombatNeedsFreeze");
            AddBool(rows, "enableHiddenTimerVisualization");
            AddBool(rows, "enableColonyMechFreeWeaponSwap");
            AddBool(rows, "enablePreventAnimalsHuntingHumanlikes");
            AddBool(rows, "enablePreventRaidersRetreating");
            AddBool(rows, "enableAutoCompleteMortarCooldown");
            AddBool(rows, "enableNonCombatAutoShelter");
            AddBool(rows, "enableRunAndGun");
            AddBool(rows, "enableEnemyRunAndGun", indent: true);
            AddIntSlider(rows, "runAndGunAccuracyPenaltyPercent", "MCT_Settings_RunAndGunAccuracyPenalty", "MCT_Settings_RunAndGunAccuracyPenalty_Tooltip", 0, 50, "%", true);
            AddBool(rows, "enablePointBlankShooting");
            AddBool(rows, "enableCorpseCombatDamageReduction");
            AddBool(rows, "enableRangeFinder");
            AddIntSlider(rows, "rangeFinderMaxRange", "MCT_RangeFinder_MaxRange", null, 1, 200, "", true);
            AddBool(rows, "rangeFinderUseColors", "MCT_RangeFinder_UseColors", null, true);
            AddKeyCycle(rows, "rangeFinderHoldKey", "MCT_RangeFinder_HoldKey", null, RangeFinderKeyLabelKeys, true);
            AddKeyCycle(rows, "rangeFinderMouseKey", "MCT_RangeFinder_MouseKey", null, RangeFinderKeyLabelKeys, true);
            AddColorList(rows, "MCT_RangeFinder_CustomColors");
            AddBool(rows, "enableAntiDoorJam");
            AddBool(rows, "enableEmergencyLockdown", "MCT_Emergency_SettingsLabel", "MCT_Emergency_SettingsTooltip");
            AddButton(rows, "EmergencyGroups", "MCT_Emergency_GroupsTitle", "MCT_Emergency_SettingsTooltip");
            AddButton(rows, "EmergencyProgress", "MCT_Emergency_ProgressTitle", "MCT_Emergency_SettingsTooltip");
            AddHeader(rows, "MLQ.ManyCatsGroupMaintenanceCombat");
            AddBool(rows, "__BoomSlaughterOnly", "MCT_Settings_BoomAnimalSlaughterOnly", "MCT_Settings_BoomAnimalSlaughterOnly_Tooltip", false, true);
            AddBool(rows, "__BoomSuppressAll", "MCT_Settings_BoomAnimalSuppressAll", "MCT_Settings_BoomAnimalSuppressAll_Tooltip", false, true);
            AddBool(rows, "ShowRaidPoints", "MCT_Settings_ShowRaidPoints", "MCT_Settings_ShowRaidPoints_Tooltip", false, true);
            AddHeader(rows, "MCT_Settings_RaidTypeFilterHeader");
            AddBool(rows, "blockRaidCenterDrop", "MCT_Settings_BlockRaidCenterDrop", "MCT_Settings_BlockRaidCenterDrop_Tooltip", false, true);
            AddBool(rows, "blockRaidEdgeDrop", "MCT_Settings_BlockRaidEdgeDrop", "MCT_Settings_BlockRaidEdgeDrop_Tooltip", false, true);
            AddBool(rows, "blockRaidRandomDrop", "MCT_Settings_BlockRaidRandomDrop", "MCT_Settings_BlockRaidRandomDrop_Tooltip", false, true);
            AddBool(rows, "blockRaidWaterArrival", "MCT_Settings_BlockRaidWaterArrival", "MCT_Settings_BlockRaidWaterArrival_Tooltip", false, true);
            AddBool(rows, "blockRaidSappers", "MCT_Settings_BlockRaidSappers", "MCT_Settings_BlockRaidSappers_Tooltip", false, true);
            AddBool(rows, "blockRaidBreaching", "MCT_Settings_BlockRaidBreaching", "MCT_Settings_BlockRaidBreaching_Tooltip", false, true);
            AddBool(rows, "blockRaidSiege", "MCT_Settings_BlockRaidSiege", "MCT_Settings_BlockRaidSiege_Tooltip", false, true);
            AddBool(rows, "blockRaidStageThenAttack", "MCT_Settings_BlockRaidStageThenAttack", "MCT_Settings_BlockRaidStageThenAttack_Tooltip", false, true);
            AddBool(rows, "blockRaidSmartAttack", "MCT_Settings_BlockRaidSmartAttack", "MCT_Settings_BlockRaidSmartAttack_Tooltip", false, true);
        }

        private static void BuildManyCatsQoLRows(List<ManyCatsRow> rows)
        {
            AddHeader(rows, "MLQ.ManyCatsGroupBuildLogistics");
            AddBool(rows, "enableBuildMaterialStatPreview", "MCTBL_Preview", "MCTBL_Preview_Tip");
            AddBool(rows, "showBuildingMaterialHitPoints", "MCTBL_PreviewHP", "MCTBL_PreviewHP_Tip", true);
            AddBool(rows, "showFloorMaterialBeauty", "MCTBL_PreviewBeauty", "MCTBL_PreviewBeauty_Tip", true);
            AddBool(rows, "enableExplosionProofBridges", "MCTBL_Bridges", "MCTBL_Bridges_Tip");
            AddBool(rows, "enableAutomaticChunkHauling", "MCTBL_ChunkHaul", "MCTBL_ChunkHaul_Tip");
            AddBool(rows, "autoHaulNaturalChunks", "MCTBL_HaulNatural", "MCTBL_HaulNatural_Tip", true);
            AddBool(rows, "autoHaulSteelSlag", "MCTBL_HaulSlag", "MCTBL_HaulSlag_Tip", true);
            AddScopeToggle(rows, "autoChunkHaulWholeMap", "MCTBL_HaulScope", "MCTBL_HaulScope_Tip", "MCTBL_HomeOnly", "MCTBL_WholeMap", true);
            AddFloatSlider(rows, "moisturePumpSpeedMultiplier", "MCTBL_MoistureSpeed", "MCTBL_MoistureSpeed_Tip", 0.5f, 20f, 0.1f, "x", true, "MCTBL_ResetSpeed");

            AddHeader(rows, "MCT_Settings_Section_QoL_General");
            AddBool(rows, "enableQuickOpenSettingsShortcut");
            AddBool(rows, "enableMarkMapCenterCross");
            AddBool(rows, "enableCraftAuthorRestrictionRemoval");
            AddBool(rows, "enableSuppressQualityNotifications");
            AddBool(rows, "enableFoodPoisoningBedRest");
            AddBool(rows, "enableGroundScannerUnderRoof");
            AddBool(rows, "enableMapWideOrbitalTradeBeacon");
            AddBool(rows, "enableChunkStacking75", extraTooltipKey: "MLQ.ManyCatsChunkEnhanceNote");
            AddBool(rows, "enableCloseSettlements");
            AddBool(rows, "disableInitialSettlementProximityGoodwill");
            AddBool(rows, "disablePeriodicSettlementProximityGoodwill");
            AddBool(rows, "disableGravshipProximityGoodwill");
            AddBool(rows, "enableAnyStoneChunkToSpecificBlocks");
            AddBool(rows, "enablePawnLabelSystem");
            AddBool(rows, "enableAutoDestroyGearOnLethalHarvestAndHumanButchery");
            AddBool(rows, "enableTransportPodTradeMode");
            AddBool(rows, "enableTransferableDragSelection");
            AddBool(rows, "enableFactionIdentityCustomizer");
            AddBool(rows, "enableTradeTechprintInsights");
            AddBool(rows, "enableSettlementRestockInspect");
            AddBool(rows, "enableEventQuestPawnInfo");
            AddBool(rows, "enableNoInfestationOnBuildings");
            AddBool(rows, "enablePutItBack");
            AddBool(rows, "enableSteamGeyserMinifiable");
            AddBool(rows, "enableFullDeconstructRefund", indent: true);
            AddBool(rows, "enableHayNeverRots", indent: true);
            AddBool(rows, "enableNoFloorOverlay");
            AddBool(rows, "enableGrassFloor");
            AddBool(rows, "enableFertileBlackSoil", indent: true);
            AddBool(rows, "enableRoofTreePlanting", indent: true);
            AddBool(rows, "enableGrassFloorBeautyBoost", indent: true);
            AddBool(rows, "enableDenseTreePlanting");
            AddBool(rows, "enableFlowerbedFloor");
            AddBool(rows, "enableAutoCutStumps");
            AddBool(rows, "enableCutPlantsBeforeBuilding");
            AddBool(rows, "enableExcludeFloorWealth");
            AddBool(rows, "enableDisableAutoRoofAreaGeneration");
            AddBool(rows, "enableNoVisitorTableEating");
            AddBool(rows, "enableCaravanTradeSpotDismiss");
            AddBool(rows, "enableAirdropLandingSpot");
            AddBool(rows, "enableRemoveAteWithoutTableMoodDebuff");
            AddBool(rows, "enableRemoveSleepDisturbedMoodDebuff");
            AddBool(rows, "enableRemoveSharedBedroomMoodDebuff");
            AddBool(rows, "enableDisablePsychicWhispers");
            AddBool(rows, "enableMapWidePowerPool");
            AddBool(rows, "enableHidePowerConnectionLinesToAppliances");
            AddBool(rows, "enableDisableShortCircuit");
            AddBool(rows, "enableDisableSolarFlare");
            AddBool(rows, "enableNonFlammableMetalsPowerInfrastructure");
            AddBool(rows, "enableSmartSleepTemperature");
            AddBool(rows, "enableZeroStandbyPowerConsumption");
            AddBool(rows, "enableInstantPowerSwitch");
            AddBool(rows, "enableInstantDoorHoldOpenToggle");
            AddBool(rows, "enableDedicatedMedicalBedAssignment");
            AddBool(rows, "enableShelfWholeMove");
            AddBool(rows, "enableStorageAutoStackMerge");
            AddBool(rows, "enablePinyinInitialsSearch");
            AddBool(rows, "enableBlueprintResourceStats");
            AddBool(rows, "enableAutoHomeAreaOptimization");
            AddBool(rows, "enablePlayerBuiltFloorsHome", indent: true);
            AddBool(rows, "enableThickRoofRemoval");
            AddBool(rows, "enablePreventRoofSupportCollapse");
            AddBool(rows, "enableAutoRebuildUntilTargetQuality");
            AddBool(rows, "enableHydroponicsUnrestrictedCrops");

            AddHeader(rows, "MCT_Settings_QoLDivider_Animals");
            AddBool(rows, "enableDisableAnimalTrainingDecay");
            AddBool(rows, "enableAnimalShieldBeltTraining");
            AddBool(rows, "enableMeleeWeaponsForHunting");

            AddHeader(rows, "MCT_Settings_QoLDivider_Skills");
            AddBool(rows, "enableDisableSkillDecay");
            AddBool(rows, "enableRemoveSkillLevelCap");
            AddSkillCap(rows, "MCT_Settings_CustomSkillLevelCap", "MCT_Settings_CustomSkillLevelCap_Tooltip");

            AddHeader(rows, "MCT_Settings_QoLDivider_Relationships");
            AddBool(rows, "enablePawnOpinionBeyond100");
            AddBool(rows, "enableFactionGoodwillBeyond100");
            AddBool(rows, "GlobalNoRandomRelations", "MCT_Settings_EnableNoRandomGlobalPawnRelations", "MCT_Settings_EnableNoRandomGlobalPawnRelations_Tooltip", false, true);
            AddBool(rows, "__RomanceBlockAll", "MLQ.ManyCatsRomanceBlockAll", "MLQ.ManyCatsRomanceBlockAll_Tooltip", false, true);
            AddKeyCycle(rows, "RandomRelationMode", "MCT_Relation_RandomMode", "MCT_Relation_RandomMode_Tooltip", RandomRelationModeLabelKeys, false, true);
            AddKeyCycle(rows, "RomanceGlobalMode", "MCT_Relation_RomanceMode", "MCT_Relation_RomanceMode_Tooltip", RomanceGlobalModeLabelKeys, false, true);
            AddBool(rows, "allowRomanceWithPrisoners", "MCT_Relation_AllowPrisoners", "MCT_Relation_AllowPrisoners_Tooltip", true, true);
            AddBool(rows, "allowRomanceWithSlaves", "MCT_Relation_AllowSlaves", "MCT_Relation_AllowSlaves_Tooltip", true, true);
            AddBool(rows, "allowRomanceWithTemporaryMembers", "MCT_Relation_AllowTemporary", "MCT_Relation_AllowTemporary_Tooltip", true, true);
            AddBool(rows, "allowRomanceWithOutsiders", "MCT_Relation_AllowOutsiders", "MCT_Relation_AllowOutsiders_Tooltip", true, true);
            AddBool(rows, "intimacyFollowsRomancePermissions", "MCT_Relation_IntimacyFollows", "MCT_Relation_IntimacyFollows_Tooltip", true, true);
            AddButton(rows, "RelationManager", "MCT_Relation_OpenManager", "MCT_Relation_Header_Tooltip");

            AddHeader(rows, "MCT_Settings_QoLDivider_Needs");
            AddBool(rows, "enableNeedOverflow");

            AddHeader(rows, "MCT_Settings_QoLDivider_Equipment");
            AddBool(rows, "enableDisableTatteredApparelThought");
            AddBool(rows, "enableDisableTaintedApparelThought");
            AddBool(rows, "enableEquippedItemsNoDurabilityLoss");

            AddHeader(rows, "MLQ.ManyCatsGroupMaintenanceQoL");
            AddBool(rows, "PreventRaidersStealingBuildings", "MCT_Settings_EnablePreventRaidersStealingBuildings", "MCT_Settings_EnablePreventRaidersStealingBuildings_Tooltip", false, true);
            AddBool(rows, "SafeFriendlyAirdrops", "MCT_Settings_SafeFriendlyAirdrops", "MCT_Settings_SafeFriendlyAirdrops_Tooltip", false, true);
            AddBool(rows, "AutoCutBlight", "MCT_Settings_AutoCutBlight", "MCT_Settings_AutoCutBlight_Tooltip", false, true);

            AddHeader(rows, "MLQ.ManyCatsGroupGroupShortcuts");
            AddBool(rows, "enableColonistGroupPortraitDoubleClick", "MCT_GroupShortcut_EnableDoubleClick", "MCT_GroupShortcut_Rules");
            AddInfo(rows, "MCT_GroupShortcut_PortraitModifiers");
            AddBool(rows, "colonistGroupPortraitRequireCtrl", "Ctrl", "MCT_GroupShortcut_PortraitModifiers", true);
            AddBool(rows, "colonistGroupPortraitRequireShift", "Shift", "MCT_GroupShortcut_PortraitModifiers", true);
            AddBool(rows, "colonistGroupPortraitRequireAlt", "Alt", "MCT_GroupShortcut_PortraitModifiers", true);
            AddButton(rows, "GroupShortcuts", "MCT_GroupShortcut_ConfigureTitle", "MCT_GroupShortcut_Rules");
            AddButton(rows, "ManageGroups", "MCT_GroupShortcut_ManageGroups", "MCT_Emergency_GroupRules");
        }

        private static void BuildManyCatsDlcRows(List<ManyCatsRow> rows)
        {
            AddHeader(rows, "MCT_Settings_DLCDivider_Biotech");
            AddBool(rows, "enableMechanitorControlRangeUnlimited");
            AddBool(rows, "enableMechanitorCrossMapControl");
            AddBool(rows, "enableMechanitorControlWhileDowned");
            AddBool(rows, "enableMechResurrectionRememberGroup");
            AddBool(rows, "enableRemoveNegativeMetabolismHungerPenalty");
            AddFloatSlider(rows, "pollutionPumpSpeedMultiplier", "MCTBL_PollutionSpeed", "MCTBL_PollutionSpeed_Tip", 0.5f, 20f, 0.1f, "x", true, "MCTBL_ResetSpeed");

            AddHeader(rows, "MCT_Settings_DLCDivider_Royalty");
            AddBool(rows, "enableDisableNobleBedroomRequirements");
            AddBool(rows, "enableQuestNoblesIgnoreBedroomRequirements");
            AddBool(rows, "enableThroneRoomsAllowOtherBuildings");
            AddBool(rows, "enableNearbyPoweredLightballForRitual");

            AddHeader(rows, "MCT_Settings_DLCDivider_SpecialTrees");
            AddBool(rows, "enableSpecialTreesTransplantable");
            AddBool(rows, "enableSpecialTreesIgnoreBuildingProximity");

            AddHeader(rows, "MCT_Settings_DLCDivider_Ideology");
            AddBool(rows, "enableSpecialistMemePrerequisiteRemoval");
            AddBool(rows, "enableSpecialistWorkDisableRemoval");

            AddHeader(rows, "MCT_Settings_DLCDivider_Anomaly");
            AddBool(rows, "enableDisableAnomalyEntityRandomEscape");

            AddHeader(rows, "MCT_Settings_DLCDivider_Odyssey");
            AddBool(rows, "enableDisablePassengerShuttleLaunchCooldown");
            AddBool(rows, "enableFishPopulationNoDepletion");
        }

        private static void BuildManyCatsExtraRows(List<ManyCatsRow> rows)
        {
            AddHeader(rows, "MCT_ExtraFeatures_Header");
            AddBool(rows, "EnableMapEditor", "MCT_ExtraFeatures_MapEditor", "MCT_ExtraFeatures_MapEditor_Tooltip", false, true);
            AddBool(rows, "EnableBlueprints", "MCT_ExtraFeatures_Blueprints", "MCT_ExtraFeatures_Blueprints_Tooltip", false, true);
            AddBool(rows, "EnableMapTextMarkers", "MCT_ExtraFeatures_MapTextMarkers", "MCT_ExtraFeatures_MapTextMarkers_Tooltip", false, true);
            AddInfo(rows, "MCT_ExtraFeatures_ArchitectHint");
        }

        private static void AddColorList(List<ManyCatsRow> rows, string labelKey)
        {
            rows.Add(new ManyCatsRow { Kind = ManyCatsRowKind.ColorList, LabelKey = labelKey, Member = "rangeFinderCustomColors" });
        }

        private static void AddSkillCap(List<ManyCatsRow> rows, string labelKey, string tooltipKey)
        {
            rows.Add(new ManyCatsRow
            {
                Kind = ManyCatsRowKind.SkillCap,
                Member = "customSkillLevelCap",
                LabelKey = labelKey,
                TooltipKey = tooltipKey
            });
        }
    }
}
