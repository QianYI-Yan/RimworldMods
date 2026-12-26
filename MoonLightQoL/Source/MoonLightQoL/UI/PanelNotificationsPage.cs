using System;
using System.Collections.Generic;
using MoonLightQoL.Notifications;
using MoonLightQoL.UiKit.Core;
using RimWorld;
using UnityEngine;
using Verse;

namespace MoonLightQoL.UI
{
    public partial class MoonLightQoLPanel
    {
        private const float NotificationsCardPadding = 16f;
        private const float NotificationsCardGap = 12f;
        private const float NotificationsTwoColumnBreakpoint = 860f;
        private const float NotificationsTitleHeight = 30f;
        private const float NotificationsRowPadX = 12f;
        private const float NotificationsRowPadY = 10f;
        private const float NotificationsRowMinHeight = 46f;
        private const float NotificationsRowGap = 8f;
        private const float NotificationsActionButtonHeight = 38f;
        private const float NotificationsStatusPadX = 10f;
        private const float NotificationsStatusPadY = 7f;
        private const float NotificationsContentBottomPad = 10f;
        private const int NotificationsAnimBase = 200000;
        private const int NotificationsSwitchBase = 200400;
        private const int NotificationsTestButtonAnim = 200800;
        private const int NotificationsResetButtonAnim = 200802;
        private const int NotificationsSliderId = 200700;
        private const int NotificationsScrollbarId = 5114;

        private const int NotificationCardGeneral = 0;
        private const int NotificationCardScope = 1;
        private const int NotificationCardMerge = 2;
        private const int NotificationCardLetter = 3;
        private const int NotificationCardMessage = 4;
        private const int NotificationCardActions = 5;

        private static readonly int[] NotificationMergeSeconds = { 0, 1, 2, 5 };
        private static readonly string[] NotificationMergeLabelKeys =
        {
            "MLQ.Notifications.MergeOff",
            "MLQ.Notifications.Merge1s",
            "MLQ.Notifications.Merge2s",
            "MLQ.Notifications.Merge5s"
        };
        private static readonly string[] NotificationGeneralLabelKeys =
        {
            "MLQ.Notifications.Enable",
            "MLQ.Notifications.OnlyWhenUnfocused",
            "MLQ.Notifications.MuteNonThreat",
            "MLQ.Notifications.ShortTimeDedup"
        };
        private static readonly string[] NotificationGeneralDescKeys =
        {
            "MLQ.Notifications.EnableDesc",
            "MLQ.Notifications.OnlyWhenUnfocusedDesc",
            "MLQ.Notifications.MuteNonThreatDesc",
            "MLQ.Notifications.ShortTimeDedupDesc"
        };
        private static readonly string[] NotificationScopeLabelKeys =
        {
            "MLQ.Notifications.EnableLetterPush",
            "MLQ.Notifications.EnableMessagePush"
        };
        private static readonly string[] NotificationScopeDescKeys =
        {
            "MLQ.Notifications.EnableLetterPushDesc",
            "MLQ.Notifications.EnableMessagePushDesc"
        };
        private static readonly string[] NotificationLetterLabelKeys =
        {
            "MLQ.Notifications.LetterThreat",
            "MLQ.Notifications.LetterQuest",
            "MLQ.Notifications.LetterGrowth",
            "MLQ.Notifications.LetterOther"
        };
        private static readonly string[] NotificationLetterDescKeys =
        {
            "MLQ.Notifications.LetterThreatDesc",
            "MLQ.Notifications.LetterQuestDesc",
            "MLQ.Notifications.LetterGrowthDesc",
            "MLQ.Notifications.LetterOtherDesc"
        };
        private static readonly string[] NotificationMessageLabelKeys =
        {
            "MLQ.Notifications.MessageThreat",
            "MLQ.Notifications.MessageNegative",
            "MLQ.Notifications.MessagePositive",
            "MLQ.Notifications.MessageNeutral"
        };
        private static readonly string[] NotificationMessageDescKeys =
        {
            "MLQ.Notifications.MessageThreatDesc",
            "MLQ.Notifications.MessageNegativeDesc",
            "MLQ.Notifications.MessagePositiveDesc",
            "MLQ.Notifications.MessageNeutralDesc"
        };

        private Vector2 notificationsScrollPosition;
        private string notificationsLastTestStatusKey = string.Empty;

        private void DrawNotificationsPage(Rect rect)
        {
            float y = rect.y;
            DrawPageTitleWithInfo(
                new Rect(rect.x, y, rect.width, PageTitleHeight),
                "MLQ.NotificationsTitle",
                "MLQ.NotificationsDetailTip");
            y += PageTitleHeight + 4f;
            y += UiText.DrawWrappedCaption(rect.x, y, rect.width, "MLQ.NotificationsDesc".Translate()) + 10f;

            Rect scrollRect = new Rect(rect.x, y, rect.width, Mathf.Max(0f, rect.yMax - y));
            if (scrollRect.height > 12f)
            {
                DrawNotificationsContent(scrollRect);
            }
        }

        private void DrawNotificationsContent(Rect viewRect)
        {
            float contentWidth = Mathf.Max(160f, viewRect.width - ScrollbarReserve);
            bool twoColumn = contentWidth >= NotificationsTwoColumnBreakpoint;
            int columns = twoColumn ? 2 : 1;
            UiFlowLayout.ComputeColumns(contentWidth, columns, NotificationsCardGap, null, null, notificationsSlotWidths);
            float cardWidth = notificationsSlotWidths[0];

            float[] heights =
            {
                MeasureNotificationToggleCard(cardWidth, NotificationGeneralLabelKeys, NotificationGeneralDescKeys),
                MeasureNotificationToggleCard(cardWidth, NotificationScopeLabelKeys, NotificationScopeDescKeys),
                MeasureNotificationMergeCard(cardWidth),
                MeasureNotificationToggleCard(cardWidth, NotificationLetterLabelKeys, NotificationLetterDescKeys),
                MeasureNotificationToggleCard(cardWidth, NotificationMessageLabelKeys, NotificationMessageDescKeys),
                MeasureNotificationActionsCard(cardWidth)
            };

            notificationsTargetRects.Clear();
            for (int i = 0; i < heights.Length; i++)
            {
                notificationsTargetRects.Add(Rect.zero);
            }
            float totalHeight;
            if (twoColumn)
            {
                // 左列：通用 / 推送范围 / 测试操作；右列：合并窗口 / 信件类型 / 消息类型。
                // 两列保持统一卡片间距，把较短列的余量加到最后一张卡片高度上，使左右末卡底边严格对齐。
                int[] leftIndices = { NotificationCardGeneral, NotificationCardScope, NotificationCardActions };
                int[] rightIndices = { NotificationCardMerge, NotificationCardLetter, NotificationCardMessage };
                float leftNatural = NotificationColumnHeight(leftIndices, heights);
                float rightNatural = NotificationColumnHeight(rightIndices, heights);
                float targetColumnHeight = Mathf.Max(leftNatural, rightNatural);
                PlaceNotificationColumn(notificationsTargetRects, leftIndices, heights, 0f, cardWidth, targetColumnHeight - leftNatural);
                PlaceNotificationColumn(notificationsTargetRects, rightIndices, heights, notificationsSlotWidths[0] + NotificationsCardGap, notificationsSlotWidths[1], targetColumnHeight - rightNatural);
                totalHeight = targetColumnHeight + NotificationsContentBottomPad;
            }
            else
            {
                float y = 0f;
                for (int i = 0; i < heights.Length; i++)
                {
                    notificationsTargetRects[i] = new Rect(0f, Mathf.Round(y), Mathf.Round(contentWidth), Mathf.Max(1f, Mathf.Round(heights[i])));
                    y += heights[i];
                    if (i < heights.Length - 1)
                    {
                        y += NotificationsCardGap;
                    }
                }
                totalHeight = y + NotificationsContentBottomPad;
            }
            notificationsFlow.UpdateTargets(columns, contentWidth, notificationsTargetRects, Mathf.Max(1f, totalHeight));
            totalHeight = Mathf.Max(1f, notificationsFlow.EffectiveHeight);

            float maxScroll = Mathf.Max(0f, totalHeight - viewRect.height);
            notificationsScrollPosition.x = 0f;
            notificationsScrollPosition.y = Mathf.Clamp(notificationsScrollPosition.y, 0f, maxScroll);

            Rect contentRect = new Rect(0f, 0f, contentWidth, totalHeight);
            UiWidgets.BeginScrollView(viewRect, ref notificationsScrollPosition, contentRect, NotificationsScrollbarId);
            try
            {
                for (int i = 0; i < 6; i++)
                {
                    DrawNotificationCard(i, notificationsFlow.DrawRect(i), notificationsFlow.TargetRect(i));
                }
            }
            finally
            {
                UiWidgets.EndScrollView(viewRect, ref notificationsScrollPosition, totalHeight, NotificationsScrollbarId, 8f);
            }
        }

        private static float NotificationColumnHeight(int[] indices, float[] heights)
        {
            float height = 0f;
            for (int i = 0; i < indices.Length; i++)
            {
                height += heights[indices[i]];
                if (i < indices.Length - 1)
                {
                    height += NotificationsCardGap;
                }
            }
            return height;
        }

        private static void PlaceNotificationColumn(List<Rect> cards, int[] indices, float[] heights, float x, float width, float extraHeight)
        {
            float y = 0f;
            for (int i = 0; i < indices.Length; i++)
            {
                int index = indices[i];
                float height = heights[index];
                if (i == indices.Length - 1)
                {
                    height += Mathf.Max(0f, extraHeight);
                }
                cards[index] = new Rect(Mathf.Round(x), Mathf.Round(y), Mathf.Max(1f, Mathf.Round(width)), Mathf.Max(1f, Mathf.Round(height)));
                y += heights[index];
                if (i < indices.Length - 1)
                {
                    y += NotificationsCardGap;
                }
            }
        }

        private static bool IsNotificationSubgroupEnabled(int cardIndex)
        {
            MoonLightQoLSettings settings = MoonLightQoLMod.Settings;
            if (cardIndex == NotificationCardGeneral || cardIndex == NotificationCardActions)
            {
                return true;
            }
            if (settings == null)
            {
                return true;
            }
            if (!settings.enableWindowsNotifications)
            {
                return false;
            }
            if (cardIndex == NotificationCardLetter)
            {
                return settings.enableLetterPush;
            }
            if (cardIndex == NotificationCardMessage)
            {
                return settings.enableMessagePush;
            }
            return true;
        }

        private void DrawNotificationCard(int cardIndex, Rect drawRect, Rect targetRect)
        {
            float enabledT = UiAnim.Bool(201200 + cardIndex * 2, IsNotificationSubgroupEnabled(cardIndex), 18f);
            UiWidgets.DrawCard(drawRect, UiTheme.SurfaceContainer, 12f);
            GUI.BeginGroup(drawRect);
            try
            {
                Rect card = UiFlowLayout.LocalContentRect(targetRect);
                switch (cardIndex)
                {
                    case NotificationCardGeneral:
                        DrawNotificationToggleCard(card, cardIndex, "MLQ.Notifications.GeneralCardTitle", NotificationGeneralLabelKeys, NotificationGeneralDescKeys);
                        break;
                    case NotificationCardScope:
                        DrawNotificationToggleCard(card, cardIndex, "MLQ.Notifications.PushScopeCardTitle", NotificationScopeLabelKeys, NotificationScopeDescKeys);
                        break;
                    case NotificationCardMerge:
                        DrawNotificationMergeCard(card);
                        break;
                    case NotificationCardLetter:
                        DrawNotificationToggleCard(card, cardIndex, "MLQ.Notifications.LetterTypesCardTitle", NotificationLetterLabelKeys, NotificationLetterDescKeys);
                        break;
                    case NotificationCardMessage:
                        DrawNotificationToggleCard(card, cardIndex, "MLQ.Notifications.MessageTypesCardTitle", NotificationMessageLabelKeys, NotificationMessageDescKeys);
                        break;
                    case NotificationCardActions:
                        DrawNotificationActionsCard(card);
                        break;
                }
                if (enabledT < 0.995f)
                {
                    Color dim = UiTheme.Surface;
                    dim.a = (1f - enabledT) * 0.58f;
                    UiWidgets.DrawSurfaceTile(new Rect(0f, 0f, drawRect.width, drawRect.height), dim, 12f);
                }
            }
            finally
            {
                GUI.EndGroup();
            }
        }

        private static float NotificationToggleWidth(float innerWidth)
        {
            return Mathf.Min(UiTheme.ToggleReserveWidth, Mathf.Max(52f, innerWidth - 120f));
        }

        private static float NotificationRowLabelWidth(float innerWidth)
        {
            return Mathf.Max(40f, innerWidth - NotificationToggleWidth(innerWidth) - NotificationsRowPadX * 2f - 8f);
        }

        private static float MeasureNotificationToggleRowHeight(float labelWidth, string labelKey, string descKey)
        {
            string label = labelKey.Translate();
            string desc = descKey.Translate();
            float labelHeight = UiText.CalcWrappedHeight(label, labelWidth, GameFont.Small);
            float descHeight = string.IsNullOrEmpty(desc) ? 0f : UiText.CalcCaptionHeight(desc, labelWidth);
            float contentHeight = labelHeight + (descHeight > 0f ? 2f + descHeight : 0f);
            return Mathf.Max(NotificationsRowMinHeight, contentHeight + NotificationsRowPadY * 2f);
        }

        private static float MeasureNotificationToggleCard(float cardWidth, string[] labelKeys, string[] descKeys)
        {
            float innerWidth = Mathf.Max(60f, cardWidth - NotificationsCardPadding * 2f);
            float labelWidth = NotificationRowLabelWidth(innerWidth);
            float y = NotificationsCardPadding + NotificationsTitleHeight + 8f;
            for (int i = 0; i < labelKeys.Length; i++)
            {
                y += MeasureNotificationToggleRowHeight(labelWidth, labelKeys[i], descKeys[i]);
                if (i < labelKeys.Length - 1)
                {
                    y += NotificationsRowGap;
                }
            }
            return y + NotificationsCardPadding;
        }

        private static float MeasureNotificationMergeCard(float cardWidth)
        {
            float innerWidth = Mathf.Max(60f, cardWidth - NotificationsCardPadding * 2f);
            float descHeight = UiText.CalcCaptionHeight("MLQ.Notifications.MergeCardDesc".Translate(), innerWidth);
            return NotificationsCardPadding
                + NotificationsTitleHeight
                + 4f
                + descHeight
                + 10f
                + 32f
                + 6f
                + 18f
                + NotificationsCardPadding;
        }

        private static float MeasureNotificationActionsCard(float cardWidth)
        {
            float statusHeight = NotificationStatusHeight();
            return NotificationsCardPadding
                + NotificationsTitleHeight
                + 8f
                + NotificationsActionButtonHeight
                + 8f
                + NotificationsActionButtonHeight
                + 10f
                + statusHeight
                + NotificationsCardPadding;
        }

        private static float NotificationStatusHeight()
        {
            return Mathf.Max(32f, Text.LineHeightOf(GameFont.Tiny) * 2f + NotificationsStatusPadY * 2f);
        }

        private void DrawNotificationToggleCard(Rect card, int cardIndex, string titleKey, string[] labelKeys, string[] descKeys)
        {
            float innerX = card.x + NotificationsCardPadding;
            float innerWidth = Mathf.Max(60f, card.width - NotificationsCardPadding * 2f);
            float y = card.y + NotificationsCardPadding;
            UiText.DrawSectionTitle(
                new Rect(innerX, y, innerWidth, NotificationsTitleHeight),
                titleKey.Translate());
            y += NotificationsTitleHeight + 8f;

            bool[] values = GetNotificationToggleValues(cardIndex, labelKeys.Length);
            float labelWidth = NotificationRowLabelWidth(innerWidth);
            float toggleWidth = NotificationToggleWidth(innerWidth);
            for (int i = 0; i < labelKeys.Length; i++)
            {
                string label = labelKeys[i].Translate();
                string desc = descKeys[i].Translate();
                float labelHeight = UiText.CalcWrappedHeight(label, labelWidth, GameFont.Small);
                float descHeight = string.IsNullOrEmpty(desc) ? 0f : UiText.CalcCaptionHeight(desc, labelWidth);
                float contentHeight = labelHeight + (descHeight > 0f ? 2f + descHeight : 0f);
                float rowHeight = Mathf.Max(NotificationsRowMinHeight, contentHeight + NotificationsRowPadY * 2f);
                Rect row = new Rect(innerX, y, innerWidth, rowHeight);
                UiWidgets.DrawSurfaceTile(row, UiTheme.SurfaceContainerHigh, 10f);

                int hoverId = NotificationsAnimBase + cardIndex * 50 + i * 4;
                float hover = UiAnim.State(hoverId, Mouse.IsOver(row), 22f);
                float pressed = UiAnim.State(hoverId + 1, Mouse.IsOver(row) && Input.GetMouseButton(0), 32f);
                UiWidgets.DrawInteractiveHover(row, 10f, hover, pressed);

                Rect labelRect = new Rect(
                    row.x + NotificationsRowPadX,
                    row.y + Mathf.Max(NotificationsRowPadY, (row.height - contentHeight) * 0.5f),
                    labelWidth,
                    contentHeight);
                UiText.DrawLabel(
                    new Rect(labelRect.x, labelRect.y, labelWidth, labelHeight),
                    label,
                    UiTheme.OnSurface,
                    TextAnchor.UpperLeft,
                    GameFont.Small,
                    wrap: true);
                if (descHeight > 0f)
                {
                    UiText.DrawLabel(
                        new Rect(labelRect.x, labelRect.y + labelHeight + 2f, labelWidth, descHeight),
                        desc,
                        UiTheme.OnSurfaceVariant,
                        TextAnchor.UpperLeft,
                        GameFont.Tiny,
                        wrap: true);
                }
                if (!string.IsNullOrEmpty(desc))
                {
                    UiTooltip.Register(labelRect, desc);
                }

                Rect toggleRect = new Rect(
                    row.xMax - NotificationsRowPadX - toggleWidth,
                    row.y + (row.height - 32f) * 0.5f,
                    toggleWidth,
                    32f);
                int switchId = NotificationsSwitchBase + cardIndex * 50 + i * 4;
                bool newValue = UiWidgets.ToggleSwitch(
                    toggleRect,
                    values[i],
                    switchId,
                    UiTheme.SurfaceContainerHigh,
                    "MLQ.ToggleOn".Translate(),
                    "MLQ.ToggleOff".Translate());
                if (newValue != values[i])
                {
                    SetNotificationToggleValue(cardIndex, i, newValue);
                }

                // 通用卡第 0 行为总开关，其余子行随总开关关闭平滑淡暗（其他卡片整体淡暗）。
                if (cardIndex == NotificationCardGeneral && i > 0)
                {
                    bool masterOn = labelKeys.Length > 0 && values[0];
                    float rowEnabledT = UiAnim.Bool(201240 + i * 2, masterOn, 18f);
                    if (rowEnabledT < 0.995f)
                    {
                        Color rowDim = UiTheme.Surface;
                        rowDim.a = (1f - rowEnabledT) * 0.58f;
                        UiWidgets.DrawSurfaceTile(row, rowDim, 10f);
                    }
                }

                y += rowHeight;
                if (i < labelKeys.Length - 1)
                {
                    y += NotificationsRowGap;
                }
            }
        }

        private void DrawNotificationMergeCard(Rect card)
        {
            float innerX = card.x + NotificationsCardPadding;
            float innerWidth = Mathf.Max(60f, card.width - NotificationsCardPadding * 2f);
            float y = card.y + NotificationsCardPadding;
            UiText.DrawSectionTitle(
                new Rect(innerX, y, innerWidth, NotificationsTitleHeight),
                "MLQ.Notifications.MergeCardTitle".Translate());
            y += NotificationsTitleHeight + 4f;

            string desc = "MLQ.Notifications.MergeCardDesc".Translate();
            float descHeight = UiText.CalcCaptionHeight(desc, innerWidth);
            UiText.DrawWrappedCaption(new Rect(innerX, y, innerWidth, descHeight), desc);
            y += descHeight + 10f;

            MoonLightQoLSettings settings = MoonLightQoLMod.Settings;
            int currentSeconds = settings != null ? settings.NotificationMergeWindowSeconds : 2;
            int index = Array.IndexOf(NotificationMergeSeconds, currentSeconds);
            if (index < 0)
            {
                index = 2;
            }

            Rect sliderRect = new Rect(innerX, y, innerWidth, 32f);
            int newIndex = UiWidgets.SegmentSlider(sliderRect, index, NotificationMergeSeconds.Length, NotificationsSliderId);
            if (newIndex != index && settings != null)
            {
                settings.notificationMergeWindowOption = NotificationMergeSeconds[Mathf.Clamp(newIndex, 0, NotificationMergeSeconds.Length - 1)];
                SaveNotificationSettings();
                index = newIndex;
            }
            y += 32f + 6f;

            const float padX = 10f;
            float trackX = innerX + padX;
            float trackWidth = Mathf.Max(1f, innerWidth - padX * 2f);
            float step = trackWidth / (NotificationMergeSeconds.Length - 1);
            float labelHeight = 18f;
            for (int i = 0; i < NotificationMergeLabelKeys.Length; i++)
            {
                string label = NotificationMergeLabelKeys[i].Translate();
                float centerX = trackX + step * i;
                Rect labelRect;
                TextAnchor anchor;
                if (i == 0)
                {
                    labelRect = new Rect(trackX, y, 64f, labelHeight);
                    anchor = TextAnchor.MiddleLeft;
                }
                else if (i == NotificationMergeLabelKeys.Length - 1)
                {
                    labelRect = new Rect(trackX + trackWidth - 64f, y, 64f, labelHeight);
                    anchor = TextAnchor.MiddleRight;
                }
                else
                {
                    labelRect = new Rect(centerX - 32f, y, 64f, labelHeight);
                    anchor = TextAnchor.MiddleCenter;
                }
                UiText.DrawLabel(
                    labelRect,
                    label,
                    i == index ? UiTheme.Primary : UiTheme.OnSurfaceVariant,
                    anchor,
                    GameFont.Tiny);
            }
        }

        private void DrawNotificationActionsCard(Rect card)
        {
            float innerX = card.x + NotificationsCardPadding;
            float innerWidth = Mathf.Max(60f, card.width - NotificationsCardPadding * 2f);
            float y = card.y + NotificationsCardPadding;
            UiText.DrawSectionTitle(
                new Rect(innerX, y, innerWidth, NotificationsTitleHeight),
                "MLQ.Notifications.ActionsCardTitle".Translate());
            y += NotificationsTitleHeight + 8f;

            NotificationCenter.GetTestStatus(out NotificationTestState testState, out string statusText);
            bool sending = testState == NotificationTestState.Sending;
            Rect testRect = new Rect(innerX, y, innerWidth, NotificationsActionButtonHeight);
            if (UiWidgets.Button(testRect, "MLQ.Notifications.TestButton".Translate(), true, NotificationsTestButtonAnim, !sending))
            {
                NotificationCenter.BeginTestNotification();
            }
            y += NotificationsActionButtonHeight + 8f;

            Rect resetRect = new Rect(innerX, y, innerWidth, NotificationsActionButtonHeight);
            if (UiWidgets.Button(resetRect, "MLQ.Notifications.ResetButton".Translate(), false, NotificationsResetButtonAnim))
            {
                OpenNotificationResetConfirm();
            }
            y += NotificationsActionButtonHeight + 10f;

            string display = statusText;
            Color statusColor = UiTheme.OnSurfaceVariant;
            if (testState == NotificationTestState.Idle || string.IsNullOrEmpty(display))
            {
                display = "MLQ.Notifications.TestHint".Translate();
            }
            else if (testState == NotificationTestState.Sending || testState == NotificationTestState.Success)
            {
                statusColor = UiTheme.Primary;
            }
            else if (testState == NotificationTestState.Failed)
            {
                statusColor = UiTheme.Error;
            }

            float statusHeight = NotificationStatusHeight();
            // 状态横幅贴卡片底部，卡片因双栏配平被拉伸时多余空间留在按钮与状态条之间。
            float statusY = Mathf.Max(y, card.yMax - NotificationsCardPadding - statusHeight);
            Rect statusRect = new Rect(innerX, statusY, innerWidth, statusHeight);
            string statusKey = ((int)testState).ToString() + "|" + (statusText ?? string.Empty);
            if (statusKey != notificationsLastTestStatusKey)
            {
                notificationsLastTestStatusKey = statusKey;
                UiAnim.SetFloat(201300, 0f);
            }
            float reveal = UiAnim.Reveal(201300, true, 16f, 24f);
            Color animatedStatusColor = UiAnim.Color(201301, statusColor, 18f);
            if (reveal > 0.005f)
            {
                float eased = UiAnim.EaseOutCubic(reveal);
                Color stripColor = UiTheme.SurfaceContainerHigh;
                stripColor.a *= eased;
                UiWidgets.DrawSurfaceTile(statusRect, stripColor, 8f);
                float slide = (1f - eased) * 4f;
                Rect textRect = new Rect(
                    statusRect.x + NotificationsStatusPadX,
                    statusRect.y + NotificationsStatusPadY + slide,
                    Mathf.Max(10f, statusRect.width - NotificationsStatusPadX * 2f),
                    statusRect.height - NotificationsStatusPadY * 2f);
                string clamped = UiText.ClampToLines(display, textRect.width, GameFont.Tiny, 2);
                UiText.DrawLabel(
                    textRect,
                    clamped,
                    UiAnim.WithAlphaMul(animatedStatusColor, eased),
                    TextAnchor.MiddleLeft,
                    GameFont.Tiny,
                    wrap: true);
                if (!string.Equals(clamped, display, StringComparison.Ordinal))
                {
                    UiTooltip.Register(statusRect, display);
                }
            }
        }

        private void OpenNotificationResetConfirm()
        {
            if (Find.WindowStack == null)
            {
                return;
            }
            string title = "MLQ.Notifications.ResetConfirmTitle".Translate();
            string text = "MLQ.Notifications.ResetConfirmText".Translate();
            string confirm = "MLQ.Notifications.ResetConfirm".Translate();
            string cancel = "MLQ.DialogCancel".Translate();
            Find.WindowStack.Add(new Dialog_UiConfirm(title, text, confirm, cancel, () =>
            {
                if (MoonLightQoLMod.Settings != null)
                {
                    MoonLightQoLMod.Settings.ResetNotificationDefaults();
                    SaveNotificationSettings();
                }
                if (MoonLightQoLMod.Settings == null || !MoonLightQoLMod.Settings.enableWindowsNotifications)
                {
                    NotificationCenter.CancelPending();
                }
                NotificationCenter.ResetTestStatus();
            }));
        }

        private static bool[] GetNotificationToggleValues(int cardIndex, int count)
        {
            bool[] values = new bool[count];
            MoonLightQoLSettings settings = MoonLightQoLMod.Settings;
            if (settings == null)
            {
                return values;
            }
            switch (cardIndex)
            {
                case NotificationCardGeneral:
                    values[0] = settings.enableWindowsNotifications;
                    values[1] = settings.notifyOnlyWhenUnfocused;
                    values[2] = settings.notificationMuteNonThreat;
                    values[3] = settings.notificationShortTimeDedup;
                    break;
                case NotificationCardScope:
                    values[0] = settings.enableLetterPush;
                    values[1] = settings.enableMessagePush;
                    break;
                case NotificationCardLetter:
                    values[0] = settings.letterPushThreat;
                    values[1] = settings.letterPushQuest;
                    values[2] = settings.letterPushGrowth;
                    values[3] = settings.letterPushOther;
                    break;
                case NotificationCardMessage:
                    values[0] = settings.messagePushThreat;
                    values[1] = settings.messagePushNegative;
                    values[2] = settings.messagePushPositive;
                    values[3] = settings.messagePushNeutral;
                    break;
            }
            return values;
        }

        private static void SetNotificationToggleValue(int cardIndex, int rowIndex, bool value)
        {
            MoonLightQoLSettings settings = MoonLightQoLMod.Settings;
            if (settings == null)
            {
                return;
            }
            switch (cardIndex)
            {
                case NotificationCardGeneral:
                    if (rowIndex == 0)
                    {
                        settings.enableWindowsNotifications = value;
                        if (!value)
                        {
                            NotificationCenter.CancelPending();
                        }
                    }
                    else if (rowIndex == 1) settings.notifyOnlyWhenUnfocused = value;
                    else if (rowIndex == 2) settings.notificationMuteNonThreat = value;
                    else if (rowIndex == 3) settings.notificationShortTimeDedup = value;
                    break;
                case NotificationCardScope:
                    if (rowIndex == 0) settings.enableLetterPush = value;
                    else if (rowIndex == 1) settings.enableMessagePush = value;
                    break;
                case NotificationCardLetter:
                    if (rowIndex == 0) settings.letterPushThreat = value;
                    else if (rowIndex == 1) settings.letterPushQuest = value;
                    else if (rowIndex == 2) settings.letterPushGrowth = value;
                    else if (rowIndex == 3) settings.letterPushOther = value;
                    break;
                case NotificationCardMessage:
                    if (rowIndex == 0) settings.messagePushThreat = value;
                    else if (rowIndex == 1) settings.messagePushNegative = value;
                    else if (rowIndex == 2) settings.messagePushPositive = value;
                    else if (rowIndex == 3) settings.messagePushNeutral = value;
                    break;
            }
            SaveNotificationSettings();
        }

        private static void SaveNotificationSettings()
        {
            MoonLightQoLMod.Instance?.MarkSettingsDirty();
            MoonLightQoLMod.Instance?.SaveSettings();
        }
    }
}
