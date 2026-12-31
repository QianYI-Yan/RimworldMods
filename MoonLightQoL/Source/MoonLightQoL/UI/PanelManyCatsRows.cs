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
        private float MeasureManyCatsDescriptionHeight(ManyCatsRow row, float width)
        {
            string tip = GetManyCatsTooltip(row);
            if (string.IsNullOrEmpty(tip))
            {
                return 0f;
            }
            float maxHeight = Text.LineHeightOf(GameFont.Tiny) * 2f;
            return Mathf.Min(UiText.CalcWrappedHeight(tip, width, GameFont.Tiny), maxHeight);
        }

        private void DrawManyCatsDescription(Rect cardRect, float x, float y, float width, string tip)
        {
            if (string.IsNullOrEmpty(tip))
            {
                return;
            }
            // 整张设置卡片悬停可查看完整说明；常显最多 2 行（超长截断并追加 "..."）。
            UiTooltip.Register(cardRect, tip);
            float maxHeight = Text.LineHeightOf(GameFont.Tiny) * 2f;
            float height = Mathf.Min(UiText.CalcWrappedHeight(tip, width, GameFont.Tiny), maxHeight);
            UiText.DrawClampedCaption(new Rect(x, y, width, height), tip, 2);
        }

        private void DrawManyCatsRowSurface(Rect rect, Color surfaceColor, int animBase)
        {
            if (suppressManyCatsRowSurface)
            {
                return;
            }
            UiWidgets.DrawSurfaceTile(rect, surfaceColor);
            float hover = UiAnim.State(animBase + 4, Mouse.IsOver(rect), 22f);
            float pressed = UiAnim.State(animBase + 5, Mouse.IsOver(rect) && Input.GetMouseButton(0), 32f);
            UiWidgets.DrawInteractiveHover(rect, UiTheme.ControlCornerRadius, hover, pressed);
        }

        private void EnsureManyCatsSkillCapBufferInitialized()
        {
            if (manyCatsSkillCapBufferInitialized)
            {
                return;
            }
            int currentValue = ManyCatsBridge.GetMainInt("customSkillLevelCap");
            manyCatsSkillCapBuffer = currentValue.ToString(CultureInfo.InvariantCulture);
            manyCatsSkillCapBufferValue = currentValue;
            manyCatsSkillCapBufferInitialized = true;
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
                    return UiText.CalcCaptionHeight(GetManyCatsLabel(row), Mathf.Max(40f, width - 8f)) + 8f;
                case ManyCatsRowKind.Button:
                    return ManyCatsRowPadY * 2f + ManyCatsButtonHeight + descriptionExtra;
                case ManyCatsRowKind.Bool:
                {
                    float toggleWidth = ManyCatsToggleWidth(innerWidth);
                    float labelWidth = Mathf.Max(40f, innerWidth - toggleWidth - 12f);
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
                    float valueReserve = row.HasResetButton ? 190f : 0f;
                    float labelWidth = Mathf.Max(40f, innerWidth - valueReserve);
                    float topHeight = Mathf.Max(24f, CalcWrappedHeight(GetManyCatsLabel(row), labelWidth));
                    return ManyCatsRowPadY * 2f + topHeight + 4f + 28f + descriptionExtra;
                }
                case ManyCatsRowKind.SkillCap:
                {
                    EnsureManyCatsSkillCapBufferInitialized();
                    float labelWidth = Mathf.Max(40f, innerWidth - 132f);
                    float height = ManyCatsRowPadY * 2f + Mathf.Max(ManyCatsControlHeight, CalcWrappedHeight(GetManyCatsLabel(row), labelWidth));
                    if (!TryParseSkillCapBuffer(out _))
                    {
                        height += 2f + UiText.CalcCaptionHeight(GetSkillCapInvalidText(), innerWidth);
                    }
                    return height + descriptionExtra;
                }
                case ManyCatsRowKind.AutoTextField:
                {
                    float labelWidth = Mathf.Max(40f, innerWidth - 152f);
                    float height = ManyCatsRowPadY * 2f + Mathf.Max(ManyCatsControlHeight, CalcWrappedHeight(GetManyCatsLabel(row), labelWidth));
                    if (IsAutoTextFieldInvalid(row))
                    {
                        height += 2f + UiText.CalcCaptionHeight(GetAutoFieldInvalidText(row), innerWidth);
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

        private void DrawManyCatsRow(Rect rect, ManyCatsRow row, int index, int tabIndex)
        {
            int animBase = (IsManyCatsSearchActive ? 2500000 : 2000000 + tabIndex * 100000) + index * 8;
            switch (row.Kind)
            {
                case ManyCatsRowKind.Header:
                    DrawManyCatsHeader(rect, row);
                    break;
                case ManyCatsRowKind.Info:
                    UiText.DrawWrappedCaption(new Rect(rect.x + 4f, rect.y + 4f, rect.width - 8f, Mathf.Max(1f, rect.height - 8f)), GetManyCatsLabel(row));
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
            UiText.DrawSectionTitle(
                new Rect(rect.x + 4f, y, Mathf.Max(20f, rect.width - 8f), 22f),
                text,
                UiTheme.Primary);
            Color lineColor = UiTheme.Outline;
            lineColor.a = 0.35f;
            UiWidgets.DrawRoundedRect(new Rect(rect.x + 4f, rect.yMax - 3f, Mathf.Max(0f, rect.width - 8f), 1f), lineColor, 0.5f);
        }

        private void DrawManyCatsBoolRow(Rect rect, ManyCatsRow row, int animBase)
        {
            bool value = row.Maintenance ? ManyCatsBridge.GetMaintenanceBool(row.Member) : ManyCatsBridge.GetMainBool(row.Member);
            Color rowSurface = row.Indent ? UiTheme.SurfaceContainerHigh : UiTheme.SurfaceContainer;
            DrawManyCatsRowSurface(rect, rowSurface, animBase);
            float innerX = rect.x + ManyCatsRowPadX;
            float innerWidth = Mathf.Max(40f, rect.width - ManyCatsRowPadX * 2f);
            float toggleWidth = ManyCatsToggleWidth(innerWidth);
            float labelWidth = Mathf.Max(40f, innerWidth - toggleWidth - 12f);
            string label = GetManyCatsLabel(row);
            float labelHeight = CalcWrappedHeight(label, labelWidth);
            float topY = rect.y + ManyCatsRowPadY;
            float topHeight = Mathf.Max(ManyCatsControlHeight, labelHeight);
            DrawWrappedText(new Rect(innerX, topY + (topHeight - labelHeight) * 0.5f, labelWidth, labelHeight), label, UiTheme.OnSurface, GameFont.Small);

            Rect toggleRect = new Rect(rect.xMax - ManyCatsRowPadX - toggleWidth, topY + (topHeight - ManyCatsControlHeight) * 0.5f, toggleWidth, ManyCatsControlHeight);
            bool newValue = UiWidgets.ToggleSwitch(
                toggleRect,
                value,
                animBase + 1,
                rowSurface,
                "MLQ.ToggleOn".Translate(),
                "MLQ.ToggleOff".Translate());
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
                DrawManyCatsDescription(rect, innerX, topY + topHeight + ManyCatsRowDescGap, innerWidth, tip);
            }
        }

        private void DrawManyCatsSliderRow(Rect rect, ManyCatsRow row, int animBase)
        {
            DrawManyCatsRowSurface(rect, UiTheme.SurfaceContainer, animBase);
            float innerX = rect.x + ManyCatsRowPadX;
            float innerWidth = Mathf.Max(60f, rect.width - ManyCatsRowPadX * 2f);

            float valueReserve = row.HasResetButton ? 190f : 0f;
            float labelWidth = Mathf.Max(40f, innerWidth - valueReserve);
            string label = GetManyCatsLabel(row);
            float labelHeight = CalcWrappedHeight(label, labelWidth);
            float topY = rect.y + ManyCatsRowPadY;
            float topHeight = Mathf.Max(24f, labelHeight);
            DrawWrappedText(new Rect(innerX, topY + (topHeight - labelHeight) * 0.5f, labelWidth, labelHeight), label, UiTheme.OnSurface, GameFont.Small);

            float currentValue;
            if (row.Kind == ManyCatsRowKind.IntSlider)
            {
                currentValue = ManyCatsBridge.GetMainInt(row.Member);
            }
            else
            {
                currentValue = ManyCatsBridge.GetMainFloat(row.Member);
            }

            if (row.HasResetButton)
            {
                Rect resetRect = new Rect(rect.xMax - ManyCatsRowPadX - 90f, topY, 90f, 24f);
                if (UiWidgets.Button(resetRect, ManyCatsText(row.ResetLabelKey, true), false, animBase + 2))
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

            bool isIntSlider = row.Kind == ManyCatsRowKind.IntSlider;
            string suffix = row.ValueSuffix ?? string.Empty;
            Rect sliderRect = new Rect(innerX, topY + topHeight + 4f, innerWidth, 28f);
            float updated = UiWidgets.SliderWithInput(
                sliderRect,
                currentValue,
                row.Min,
                row.Max,
                animBase + 3,
                animBase + 6,
                value => FormatManyCatsSliderValue(value, isIntSlider, suffix),
                (text, fallback) => ParseManyCatsSliderValue(text, fallback, suffix));
            // 仅当本帧确实发生用户交互（拖拽 / 点击）导致滑块返回值变化时，才归一化并写回第三方配置；
            // 未交互时展示值与原始配置值完全解耦，避免浏览页面就改写非整步值或越界值。
            if (Mathf.Abs(updated - currentValue) > 0.0001f)
            {
                if (row.Kind == ManyCatsRowKind.IntSlider)
                {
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
                    float step = Mathf.Max(0.0001f, row.Step);
                    float newValue = Mathf.Clamp(Mathf.Round(updated / step) * step, row.Min, row.Max);
                    if (Mathf.Abs(newValue - currentValue) > 0.0001f)
                    {
                        ManyCatsBridge.SetMainFloatDeferred(row.Member, newValue);
                    }
                }
            }

            string tip = GetManyCatsTooltip(row);
            if (!string.IsNullOrEmpty(tip))
            {
                DrawManyCatsDescription(rect, innerX, sliderRect.yMax + ManyCatsRowDescGap, innerWidth, tip);
            }
        }

        private void DrawManyCatsCycleRow(Rect rect, ManyCatsRow row, int animBase, bool isKeyCycle)
        {
            DrawManyCatsRowSurface(rect, UiTheme.SurfaceContainer, animBase);
            float innerX = rect.x + ManyCatsRowPadX;
            float innerWidth = Mathf.Max(60f, rect.width - ManyCatsRowPadX * 2f);
            float labelWidth = Mathf.Max(40f, innerWidth - 164f - 12f);
            string label = GetManyCatsLabel(row);
            float labelHeight = CalcWrappedHeight(label, labelWidth);
            float topY = rect.y + ManyCatsRowPadY;
            float topHeight = Mathf.Max(ManyCatsControlHeight, labelHeight);
            DrawWrappedText(new Rect(innerX, topY + (topHeight - labelHeight) * 0.5f, labelWidth, labelHeight), label, UiTheme.OnSurface, GameFont.Small);

            Rect buttonRect = new Rect(rect.xMax - ManyCatsRowPadX - 156f, topY + (topHeight - ManyCatsControlHeight) * 0.5f, 156f, ManyCatsControlHeight);
            string currentText;
            if (isKeyCycle)
            {
                int value = row.Maintenance ? ManyCatsBridge.GetMaintenanceInt(row.Member) : ManyCatsBridge.GetMainInt(row.Member);
                int count = row.OptionLabelKeys?.Length ?? 0;
                int clamped = count > 0 ? ((value % count) + count) % count : 0;
                currentText = count > 0 ? ManyCatsText(row.OptionLabelKeys[clamped], true) : value.ToString(CultureInfo.InvariantCulture);
                if (UiWidgets.Button(buttonRect, currentText, false, animBase + 1))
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
                if (UiWidgets.Button(buttonRect, currentText, false, animBase + 1))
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
                DrawManyCatsDescription(rect, innerX, topY + topHeight + ManyCatsRowDescGap, innerWidth, tip);
            }
        }

        private void DrawManyCatsSkillCapRow(Rect rect, ManyCatsRow row, int animBase)
        {
            EnsureManyCatsSkillCapBufferInitialized();
            DrawManyCatsRowSurface(rect, UiTheme.SurfaceContainer, animBase);
            float innerX = rect.x + ManyCatsRowPadX;
            float innerWidth = Mathf.Max(60f, rect.width - ManyCatsRowPadX * 2f);
            float labelWidth = Mathf.Max(40f, innerWidth - 132f);
            string label = GetManyCatsLabel(row);
            float labelHeight = CalcWrappedHeight(label, labelWidth);
            float topY = rect.y + ManyCatsRowPadY;
            float topHeight = Mathf.Max(ManyCatsControlHeight, labelHeight);
            DrawWrappedText(new Rect(innerX, topY + (topHeight - labelHeight) * 0.5f, labelWidth, labelHeight), label, UiTheme.OnSurface, GameFont.Small);

            bool wasValid = TryParseSkillCapBuffer(out _);
            int currentValue = ManyCatsBridge.GetMainInt("customSkillLevelCap");
            int fieldId = 85000;
            string controlName = UiWidgets.TextFieldControlName(fieldId);
            if (!manyCatsSkillCapBufferInitialized
                || (manyCatsSkillCapBufferValue != currentValue && GUI.GetNameOfFocusedControl() != controlName))
            {
                string synced = currentValue.ToString(CultureInfo.InvariantCulture);
                if (!string.Equals(manyCatsSkillCapBuffer, synced, StringComparison.Ordinal))
                {
                    manyCatsSkillCapBuffer = synced;
                    if (wasValid != TryParseSkillCapBuffer(out _))
                    {
                        InvalidateManyCatsLayout();
                    }
                }
                manyCatsSkillCapBufferValue = currentValue;
                manyCatsSkillCapBufferInitialized = true;
            }

            bool valid = TryParseSkillCapBuffer(out int parsed);
            Rect fieldRect = new Rect(rect.xMax - ManyCatsRowPadX - 120f, topY, 120f, 32f);
            string newText = UiWidgets.TextField(fieldRect, manyCatsSkillCapBuffer ?? string.Empty, fieldId, valid);
            if (!string.Equals(newText, manyCatsSkillCapBuffer, StringComparison.Ordinal))
            {
                manyCatsSkillCapBuffer = newText;
                bool nowValid = TryParseSkillCapBuffer(out parsed);
                valid = nowValid;
                if (wasValid != nowValid)
                {
                    InvalidateManyCatsLayout();
                }
                if (nowValid && parsed != currentValue)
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
                float errorHeight = UiText.CalcCaptionHeight(errorText, innerWidth);
                UiText.DrawLabel(new Rect(innerX, y, innerWidth, errorHeight), errorText, UiTheme.Error, TextAnchor.UpperLeft, GameFont.Tiny, wrap: true);
                y += errorHeight;
            }

            string tip = GetManyCatsTooltip(row);
            if (!string.IsNullOrEmpty(tip))
            {
                DrawManyCatsDescription(rect, innerX, y + ManyCatsRowDescGap, innerWidth, tip);
            }
        }

        private void DrawManyCatsButtonRow(Rect rect, ManyCatsRow row, int animBase)
        {
            DrawManyCatsRowSurface(rect, UiTheme.SurfaceContainer, animBase);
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
                DrawManyCatsDescription(rect, innerX, topY + ManyCatsButtonHeight + ManyCatsRowDescGap, innerWidth, tip);
            }
        }

        private void DrawManyCatsColorListRow(Rect rect, ManyCatsRow row, int animBase)
        {
            float innerX = rect.x + ManyCatsRowPadX;
            float innerWidth = Mathf.Max(60f, rect.width - ManyCatsRowPadX * 2f);
            float y = rect.y;
            DrawLabelVerticallyCentered(
                new Rect(innerX, y, innerWidth, 26f),
                GetManyCatsLabel(row),
                UiTheme.OnSurface,
                TextAnchor.MiddleLeft,
                GameFont.Small);
            y += 26f + 6f;

            float halfWidth = Mathf.Max(70f, (innerWidth - 8f) * 0.5f);
            Rect addRect = new Rect(innerX, y, halfWidth, 32f);
            Rect resetRect = new Rect(innerX + halfWidth + 8f, y, halfWidth, 32f);
            if (UiWidgets.Button(addRect, ManyCatsText("MCT_RangeFinder_AddColor", true), false, animBase + 1))
            {
                IList colors = ManyCatsBridge.GetRangeFinderColors(createIfNull: true);
                if (colors != null && !colors.IsReadOnly && !colors.IsFixedSize && colors.Count < 64)
                {
                    colors.Add(RangeFinderPalette[colors.Count % RangeFinderPalette.Length]);
                    ManyCatsBridge.MarkMainDirty();
                    InvalidateManyCatsLayout();
                }
            }
            if (UiWidgets.Button(resetRect, ManyCatsText("MCT_RangeFinder_ResetColors", true), false, animBase + 2))
            {
                IList colors = ManyCatsBridge.GetRangeFinderColors();
                if (colors != null && !colors.IsReadOnly && !colors.IsFixedSize && colors.Count > 0)
                {
                    colors.Clear();
                    ManyCatsBridge.MarkMainDirty();
                    InvalidateManyCatsLayout();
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
                UiWidgets.DrawSurfaceTile(colorRow, UiTheme.SurfaceContainer);
                float colorHover = UiAnim.State(2800000 + i * 8 + 5, Mouse.IsOver(colorRow), 22f);
                UiWidgets.DrawInteractiveHover(colorRow, UiTheme.ControlCornerRadius, colorHover, 0f);
                Rect swatchRect = new Rect(colorRow.x + 16f, colorRow.y + (colorRow.height - 32f) * 0.5f, 32f, 32f);
                float swatchRadius = Mathf.Min(6f, UiTheme.CardCornerRadius);
                UiWidgets.DrawRoundedRect(swatchRect, color, swatchRadius);
                Color outline = UiTheme.Outline;
                outline.a = 0.8f;
                UiWidgets.DrawRoundedRectOutline(swatchRect, outline, swatchRadius, 1f, color);

                float removeWidth = Mathf.Min(72f, Mathf.Max(48f, colorRow.width * 0.16f));
                float slidersX = swatchRect.xMax + 10f;
                float slidersWidth = Mathf.Max(60f, colorRow.xMax - 12f - removeWidth - 8f - slidersX);
                float eachWidth = Mathf.Max(20f, (slidersWidth - 12f) / 3f);
                float changed = 0f;
                for (int channel = 0; channel < 3; channel++)
                {
                    float channelValue = channel == 0 ? color.r : (channel == 1 ? color.g : color.b);
                    Rect channelRect = new Rect(slidersX + channel * (eachWidth + 8f), colorRow.y + 6f, eachWidth, 40f);
                    DrawLabelVerticallyCentered(
                        new Rect(channelRect.x, channelRect.y, channelRect.width, 12f),
                        (channel == 0 ? "R " : (channel == 1 ? "G " : "B ")) + channelValue.ToString("0.00"),
                        UiTheme.OnSurfaceVariant,
                        TextAnchor.MiddleLeft,
                        GameFont.Tiny);
                    float newVal = UiWidgets.SliderWithInput(
                        new Rect(channelRect.x, channelRect.y + 14f, channelRect.width, 28f),
                        channelValue,
                        0f,
                        1f,
                        2800000 + i * 8 + channel,
                        86000 + i * 8 + channel,
                        FormatManyCatsColorChannel,
                        ParseManyCatsColorChannel);
                    if (Mathf.Abs(newVal - channelValue) > 0.0001f)
                    {
                        if (channel == 0) color.r = newVal;
                        else if (channel == 1) color.g = newVal;
                        else color.b = newVal;
                        changed = 1f;
                    }
                }
                if (changed > 0f && !colorList.IsReadOnly)
                {
                    color.a = 1f;
                    colorList[i] = color;
                    ManyCatsBridge.MarkMainDirty();
                }

                Rect removeRect = new Rect(colorRow.xMax - 12f - removeWidth, colorRow.y + (colorRow.height - 28f) * 0.5f, removeWidth, 28f);
                if (!colorList.IsReadOnly && !colorList.IsFixedSize && UiWidgets.Button(removeRect, ManyCatsText("MCT_RangeFinder_RemoveColor", true), false, 2800000 + i * 8 + 4))
                {
                    colorList.RemoveAt(i);
                    i--;
                    ManyCatsBridge.MarkMainDirty();
                    InvalidateManyCatsLayout();
                    continue;
                }
                y += ManyCatsColorRowHeight + 4f;
            }
        }

        private void DrawManyCatsEnumCycleRow(Rect rect, ManyCatsRow row, int animBase)
        {
            DrawManyCatsRowSurface(rect, UiTheme.SurfaceContainer, animBase);
            float innerX = rect.x + ManyCatsRowPadX;
            float innerWidth = Mathf.Max(60f, rect.width - ManyCatsRowPadX * 2f);
            float labelWidth = Mathf.Max(40f, innerWidth - 164f - 12f);
            string label = GetManyCatsLabel(row);
            float labelHeight = CalcWrappedHeight(label, labelWidth);
            float topY = rect.y + ManyCatsRowPadY;
            float topHeight = Mathf.Max(ManyCatsControlHeight, labelHeight);
            DrawWrappedText(new Rect(innerX, topY + (topHeight - labelHeight) * 0.5f, labelWidth, labelHeight), label, UiTheme.OnSurface, GameFont.Small);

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
            if (UiWidgets.Button(buttonRect, currentText, false, animBase + 1) && values.Length > 0)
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
                DrawManyCatsDescription(rect, innerX, topY + topHeight + ManyCatsRowDescGap, innerWidth, tip);
            }
        }

        private void DrawManyCatsAutoTextFieldRow(Rect rect, ManyCatsRow row, int animBase)
        {
            DrawManyCatsRowSurface(rect, UiTheme.SurfaceContainer, animBase);
            float innerX = rect.x + ManyCatsRowPadX;
            float innerWidth = Mathf.Max(60f, rect.width - ManyCatsRowPadX * 2f);
            float labelWidth = Mathf.Max(40f, innerWidth - 152f);
            string label = GetManyCatsLabel(row);
            float labelHeight = CalcWrappedHeight(label, labelWidth);
            float topY = rect.y + ManyCatsRowPadY;
            float topHeight = Mathf.Max(ManyCatsControlHeight, labelHeight);
            DrawWrappedText(new Rect(innerX, topY + (topHeight - labelHeight) * 0.5f, labelWidth, labelHeight), label, UiTheme.OnSurface, GameFont.Small);

            object currentValue = row.Maintenance
                ? ManyCatsBridge.GetMaintenanceValue(row.Member)
                : ManyCatsBridge.GetMainValue(row.Member);
            string currentText = FormatAutoValue(row, currentValue);
            string bufferKey = GetAutoBufferKey(row);
            int fieldId = 80000 + row.AutoFieldId;
            string controlName = UiWidgets.TextFieldControlName(fieldId);
            if (!manyCatsAutoBuffers.TryGetValue(bufferKey, out string buffer))
            {
                buffer = currentText;
                manyCatsAutoBuffers[bufferKey] = buffer;
                if (!TryParseAutoBuffer(row, buffer, out _))
                {
                    InvalidateManyCatsLayout();
                }
            }
            else if (GUI.GetNameOfFocusedControl() != controlName && !AutoBufferMatchesValue(row, buffer, currentValue))
            {
                bool wasInvalid = !TryParseAutoBuffer(row, buffer, out _);
                buffer = currentText;
                manyCatsAutoBuffers[bufferKey] = buffer;
                bool isInvalid = !TryParseAutoBuffer(row, buffer, out _);
                if (wasInvalid != isInvalid)
                {
                    InvalidateManyCatsLayout();
                }
            }

            bool valid = TryParseAutoBuffer(row, buffer, out object parsed);
            Rect fieldRect = new Rect(rect.xMax - ManyCatsRowPadX - 144f, topY, 144f, 32f);
            string newText = UiWidgets.TextField(fieldRect, buffer ?? string.Empty, fieldId, valid);
            if (!string.Equals(newText, buffer, StringComparison.Ordinal))
            {
                buffer = newText;
                manyCatsAutoBuffers[bufferKey] = buffer;
                bool nowValid = TryParseAutoBuffer(row, buffer, out parsed);
                if (valid != nowValid)
                {
                    InvalidateManyCatsLayout();
                }
                if (nowValid && !Equals(parsed, currentValue))
                {
                    if (row.Maintenance)
                    {
                        ManyCatsBridge.SetMaintenanceValueDeferred(row.Member, parsed);
                    }
                    else
                    {
                        ManyCatsBridge.SetMainValueDeferred(row.Member, parsed);
                    }
                }
                valid = nowValid;
            }
            float y = topY + topHeight;
            if (!valid)
            {
                string errorText = GetAutoFieldInvalidText(row);
                y += 2f;
                float errorHeight = UiText.CalcCaptionHeight(errorText, innerWidth);
                UiText.DrawLabel(new Rect(innerX, y, innerWidth, errorHeight), errorText, UiTheme.Error, TextAnchor.UpperLeft, GameFont.Tiny, wrap: true);
                y += errorHeight;
            }
            string tip = GetManyCatsTooltip(row);
            if (!string.IsNullOrEmpty(tip))
            {
                DrawManyCatsDescription(rect, innerX, y + ManyCatsRowDescGap, innerWidth, tip);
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

        private static string FormatManyCatsSliderValue(float value, bool isInt, string suffix)
        {
            string number = isInt
                ? Mathf.RoundToInt(value).ToString(CultureInfo.InvariantCulture)
                : value.ToString("0.0", CultureInfo.InvariantCulture);
            return number + (suffix ?? string.Empty);
        }

        private static float ParseManyCatsSliderValue(string text, float fallback, string suffix)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                return fallback;
            }
            string cleaned = text.Trim();
            if (!string.IsNullOrEmpty(suffix) && cleaned.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
            {
                cleaned = cleaned.Substring(0, cleaned.Length - suffix.Length).Trim();
            }
            if (float.TryParse(cleaned, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsed)
                || float.TryParse(cleaned, NumberStyles.Float, CultureInfo.CurrentCulture, out parsed))
            {
                return parsed;
            }
            return fallback;
        }

        private static string FormatManyCatsColorChannel(float value)
        {
            return value.ToString("0.00", CultureInfo.InvariantCulture);
        }

        private static float ParseManyCatsColorChannel(string text, float fallback)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                return fallback;
            }
            string cleaned = text.Trim();
            if (float.TryParse(cleaned, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsed)
                || float.TryParse(cleaned, NumberStyles.Float, CultureInfo.CurrentCulture, out parsed))
            {
                return parsed;
            }
            return fallback;
        }
    }
}
