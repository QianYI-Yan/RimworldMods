using System.Collections.Generic;
using MoonLightQoL.ManyCats;
using MoonLightQoL.NeedOverflow;
using MoonLightQoL.Policies;
using MoonLightQoL.Storage;
using MoonLightQoL.UiKit.Core;
using MoonLightQoL.YaOpt;
using RimWorld;
using UnityEngine;
using Verse;

namespace MoonLightQoL.UI
{
    public partial class MoonLightQoLPanel
    {
        private enum PanelPage
        {
            Policies,
            Storage,
            Features,
            Notifications,
            NeedOverflow,
            YaOpt,
            ManyCats
        }

        private readonly List<PanelPage> navPagesScratch = new List<PanelPage>(7);
        private PanelPage lastRenderedPage = PanelPage.Policies;

        private const float ScrollbarReserve = 14f;
        private const float SidebarExpandedWidth = 216f;
        private const float SidebarCompactWidth = 76f;
        private const float SidebarExpandedBreakpoint = 960f;
        private const float TwoColumnBreakpoint = 760f;
        private const float StorageTwoColumnBreakpoint = 820f;
        private const float PageTitleHeight = 36f;
        private const float MetricCardHeight = 52f;
        private const float PolicyCardPadding = 16f;
        private const float PolicyCardHeaderHeight = 30f;
        private const float EntryChipHeight = 36f;
        private const float EntryChipPadLeft = 12f;
        private const float EntryChipPadRight = 12f;
        private const float EntryChipBoxSize = 18f;
        private const float EntryChipBoxGap = 10f;
        private const float EntryChipMinWidth = 150f;
        private const float EntryChipGapX = 8f;
        private const float EntryChipGapY = 8f;
        private const float EntryChipRadius = 8f;
        private const float EntrySourceGap = 24f;
        private const float GridGap = 12f;
        private const float BottomBarHeight = 68f;
        private const float StorageCardPadding = 16f;

        private readonly List<Rect> chipLayoutScratch = new List<Rect>();
        private readonly List<Rect> chipMeasureScratch = new List<Rect>();
        private readonly List<UiFlowItem> policyFlowItems = new List<UiFlowItem>();
        private readonly List<UiWrapItem> policyWrapItems = new List<UiWrapItem>();
        private readonly UiFlowLayout policyCardFlow = new UiFlowLayout(6800, 15f);
        private readonly UiFlowLayout storageFlow = new UiFlowLayout(6810, 15f);
        private readonly List<UiFlowItem> storageFlowItems = new List<UiFlowItem>();
        private readonly float[] storageSlotWidths = new float[2];
        private static readonly float[] StorageColumnWeights = { 0.54f, 0.46f };
        private readonly UiFlowLayout featuresFlow = new UiFlowLayout(6820, 15f);
        private readonly List<UiFlowItem> featuresFlowItems = new List<UiFlowItem>();
        private readonly float[] featuresSlotWidths = new float[4];
        private readonly UiFlowLayout notificationsFlow = new UiFlowLayout(6830, 15f);
        private readonly List<UiFlowItem> notificationsFlowItems = new List<UiFlowItem>(6);
        private readonly float[] notificationsSlotWidths = new float[3];
        private bool navScrubDragging;
        private readonly int[] lastMetricValues = new int[5];
        private bool metricValuesInitialized;
        private int lastActionSelectedCount = -1;
        private readonly Dictionary<string, float> labelWidthCache = new Dictionary<string, float>();
        private readonly Dictionary<string, float> sourceWidthCache = new Dictionary<string, float>();
        private PolicyScanResult scanResult;
        private PolicyInsertResult lastInsertResult;
        private Vector2 policyScrollPosition;
        private Vector2 storageScrollPosition;
        private PanelPage currentPage = PanelPage.Policies;
        private int pageSlideDirection = 1;
        private string policyStatusTextAnim = string.Empty;
        private string policySnapshotStatusText = string.Empty;
        private bool policySnapshotStatusError;

        private void EnsureScanned()
        {
            if (scanResult == null)
            {
                RescanPolicies();
            }
        }

        private void RescanPolicies()
        {
            scanResult = PolicyRegenerator.ScanAll();
            lastInsertResult = null;
            policySnapshotStatusText = string.Empty;
            policySnapshotStatusError = false;
            labelWidthCache.Clear();
            sourceWidthCache.Clear();
            if (scanResult != null)
            {
                for (int i = 0; i < scanResult.Categories.Count; i++)
                {
                    PolicyCategoryPreview preview = scanResult.Categories[i];
                    if (preview != null)
                    {
                        UiAnim.SetFloat(6620 + PolicyCategorySlot(preview.Category), 0f);
                    }
                }
            }
        }

        private void DrawPanelContent(Rect contentRect)
        {
            if (scanResult == null)
            {
                RescanPolicies();
            }
            if (currentPage == PanelPage.ManyCats && !ManyCatsBridge.IsAvailable)
            {
                currentPage = PanelPage.Policies;
            }
            if (currentPage == PanelPage.NeedOverflow && !NeedOverflowBridge.IsAvailable)
            {
                currentPage = PanelPage.Policies;
            }
            if (currentPage == PanelPage.YaOpt && !YaOptBridge.IsAvailable)
            {
                currentPage = PanelPage.Policies;
            }

            bool expandedTarget = contentRect.width >= SidebarExpandedBreakpoint;
            float sidebarExpand = UiAnim.Float(900, expandedTarget ? 1f : 0f, 12f);

            float navT = UiAnim.SmoothStep(sidebarExpand);
            float navWidth = Mathf.Lerp(SidebarCompactWidth, SidebarExpandedWidth, navT);
            Rect navRect = new Rect(contentRect.x, contentRect.y, navWidth, contentRect.height);
            DrawNavigation(navRect, navT);
            if (lastRenderedPage != currentPage)
            {
                if (lastRenderedPage == PanelPage.NeedOverflow)
                {
                    NeedOverflowBridge.FlushPendingSaves(force: true);
                    FlushNboQolSettings();
                }
                lastRenderedPage = currentPage;
            }
            NeedOverflowBridge.FlushPendingSaves(force: false);
            float pageTransition = UiAnim.Float(901, 1f, 18f);

            float navGap = UiTheme.NavContentGap;
            Rect mainRect = new Rect(
                navRect.xMax + navGap,
                contentRect.y,
                Mathf.Max(0f, contentRect.xMax - navRect.xMax - navGap),
                contentRect.height);
            // 页面布局按侧边栏最终状态的宽度计算（不随 sidebarExpand 动画逐帧变化），
            // 使页面内文本截断 / 卡片推容保持稳定；过渡由裁切动画 + UiFlowLayout 统一完成。
            float targetNavWidth = expandedTarget ? SidebarExpandedWidth : SidebarCompactWidth;
            float targetMainWidth = Mathf.Max(0f, contentRect.xMax - (contentRect.x + targetNavWidth) - navGap);
            if (mainRect.width > 80f && mainRect.height > 40f && targetMainWidth > 80f)
            {
                float layerPad = UiTheme.MainContentPadding;
                // 风格渲染器负责主内容区容器（Win10 为纯平面 + 1px 分割线；MD3 直接铺 Surface）。
                UiWidgets.DrawMainContentBackdrop(mainRect);
                float eased = UiAnim.EaseOutCubic(pageTransition);
                float slide = pageTransition >= 0.999f ? 0f : pageSlideDirection * (1f - eased) * 18f;
                GUI.BeginGroup(mainRect);
                try
                {
                    float pageWidth = Mathf.Max(1f, targetMainWidth - layerPad * 2f);
                    float pageHeight = Mathf.Max(1f, mainRect.height - layerPad * 2f);
                    Rect pageRect = new Rect(slide + layerPad, layerPad, pageWidth, pageHeight);
                    switch (currentPage)
                    {
                        case PanelPage.Policies:
                            DrawPoliciesPage(pageRect);
                            break;
                        case PanelPage.Storage:
                            DrawStoragePage(pageRect);
                            break;
                        case PanelPage.Features:
                            DrawFeaturesPage(pageRect);
                            break;
                        case PanelPage.Notifications:
                            DrawNotificationsPage(pageRect);
                            break;
                        case PanelPage.NeedOverflow:
                            if (NeedOverflowBridge.IsAvailable)
                            {
                                DrawNeedOverflowPage(pageRect);
                            }
                            else
                            {
                                DrawPoliciesPage(pageRect);
                            }
                            break;
                        case PanelPage.YaOpt:
                            if (YaOptBridge.IsAvailable)
                            {
                                DrawYaOptPage(pageRect);
                            }
                            else
                            {
                                DrawPoliciesPage(pageRect);
                            }
                            break;
                        case PanelPage.ManyCats:
                            if (ManyCatsBridge.IsAvailable)
                            {
                                DrawManyCatsPage(pageRect);
                            }
                            else
                            {
                                DrawPoliciesPage(pageRect);
                            }
                            break;
                    }
                    if (pageTransition < 0.999f)
                    {
                        Color overlay = UiTheme.Surface;
                        overlay.a = (1f - eased) * 0.72f;
                        Widgets.DrawRectFast(new Rect(layerPad, layerPad, pageWidth, pageHeight), overlay);
                    }
                }
                finally
                {
                    GUI.EndGroup();
                }
                FlushManyCatsPendingSavesIfReady();
            }

            GUI.color = Color.white;
            Text.Font = GameFont.Small;
            Text.Anchor = TextAnchor.UpperLeft;
            Text.WordWrap = true;
        }

        private void DrawNavigation(Rect rect, float t)
        {
            // 导航容器背景由风格渲染器绘制（MD3 为 SurfaceContainerLow 圆角容器；Win10 为全高纯平 #1F1F1F）。
            UiWidgets.DrawNavigationBackdrop(rect);

            float y = rect.y + Mathf.Lerp(18f, 14f, t);
            float headerX = rect.x + UiTheme.LeftInset - (1f - t) * 8f;
            float headerAlpha = Mathf.Clamp01(t);
            if (headerAlpha > 0.01f)
            {
                Color headerColor = UiAnim.WithAlphaMul(UiTheme.OnSurfaceVariant, headerAlpha);
                DrawLabelVerticallyCentered(
                    new Rect(headerX, y, Mathf.Max(0f, rect.width - UiTheme.LeftInset - 16f), 20f),
                    "MLQ.NavSections".Translate(),
                    headerColor,
                    TextAnchor.MiddleLeft,
                    GameFont.Small);
            }
            y += Mathf.Lerp(0f, 28f, t);

            navPagesScratch.Clear();
            navPagesScratch.Add(PanelPage.Policies);
            navPagesScratch.Add(PanelPage.Storage);
            navPagesScratch.Add(PanelPage.Features);
            navPagesScratch.Add(PanelPage.Notifications);
            if (NeedOverflowBridge.IsAvailable)
            {
                navPagesScratch.Add(PanelPage.NeedOverflow);
            }
            if (YaOptBridge.IsAvailable)
            {
                navPagesScratch.Add(PanelPage.YaOpt);
            }
            if (ManyCatsBridge.IsAvailable)
            {
                navPagesScratch.Add(PanelPage.ManyCats);
            }
            List<PanelPage> pages = navPagesScratch;
            int count = pages.Count;
            var itemRects = new Rect[count];
            float itemHeight = Mathf.Lerp(68f, 52f, t);
            float itemInset = UiTheme.NavItemHorizontalInset;
            float itemWidth = Mathf.Max(0f, rect.width - itemInset * 2f);
            float currentY = y;
            int selectedIndex = 0;
            bool selectedFound = false;
            for (int i = 0; i < count; i++)
            {
                itemRects[i] = new Rect(rect.x + itemInset, currentY, itemWidth, itemHeight);
                PanelPage page = pages[i];
                if (!selectedFound && page == currentPage)
                {
                    selectedIndex = i;
                    selectedFound = true;
                }
                currentY += itemHeight + 6f;
            }

            float targetIndicatorOffsetY = itemRects[selectedIndex].y - rect.y;
            float navIndicatorOffsetY = UiAnim.Float(902, targetIndicatorOffsetY, 18f);
            Rect indicatorItemRect = new Rect(rect.x + itemInset, rect.y + navIndicatorOffsetY, itemWidth, itemHeight);
            // 选中指示器由渲染器统一绘制（支持跨导航项垂直平滑滑动）。
            UiWidgets.DrawNavIndicator(rect, indicatorItemRect, t, 1f);

            string countBadge = scanResult != null ? scanResult.TotalCount.ToString() : null;
            for (int i = 0; i < count; i++)
            {
                PanelPage page = pages[i];
                Texture2D glyph;
                string expandedKey;
                string compactKey;
                string badge = null;
                switch (page)
                {
                    case PanelPage.Policies:
                        glyph = PanelGlyphs.Policy;
                        expandedKey = "MLQ.NavPolicies";
                        compactKey = "MLQ.NavPoliciesShort";
                        badge = countBadge;
                        break;
                    case PanelPage.Storage:
                        glyph = PanelGlyphs.Storage;
                        expandedKey = "MLQ.NavStorage";
                        compactKey = "MLQ.NavStorageShort";
                        break;
                    case PanelPage.Features:
                        glyph = PanelGlyphs.Features;
                        expandedKey = "MLQ.NavFeatures";
                        compactKey = "MLQ.NavFeaturesShort";
                        break;
                    case PanelPage.Notifications:
                        glyph = PanelGlyphs.Notifications;
                        expandedKey = "MLQ.NavNotifications";
                        compactKey = "MLQ.NavNotificationsShort";
                        break;
                    case PanelPage.NeedOverflow:
                        glyph = PanelGlyphs.NeedOverflow;
                        expandedKey = "MLQ.NavNeedOverflow";
                        compactKey = "MLQ.NavNeedOverflowShort";
                        break;
                    case PanelPage.YaOpt:
                        glyph = PanelGlyphs.YaOpt;
                        expandedKey = "MLQ.NavYaOpt";
                        compactKey = "MLQ.NavYaOptShort";
                        break;
                    case PanelPage.ManyCats:
                    default:
                        glyph = PanelGlyphs.ManyCats;
                        expandedKey = "MLQ.NavManyCats";
                        compactKey = "MLQ.NavManyCatsShort";
                        break;
                }
                DrawNavItem(itemRects[i], t, page, glyph, expandedKey, compactKey, badge);
            }
        }

        private void DrawNavItem(
            Rect itemRect,
            float t,
            PanelPage page,
            Texture2D glyph,
            string expandedLabelKey,
            string compactLabelKey,
            string badge)
        {
            int pageIndex = (int)page;
            bool isCurrent = currentPage == page;
            bool isOver = Mouse.IsOver(itemRect);
            float active = UiAnim.State(1000 + pageIndex, isCurrent, 18f);
            float hover = UiAnim.State(1010 + pageIndex, isOver, 22f);

            // 导航项视觉完全由风格渲染器绘制（MD3 胶囊指示器 / Win10 贴边 Accent 竖条）。
            UiWidgets.DrawNavItem(
                itemRect,
                t,
                active,
                hover,
                glyph,
                expandedLabelKey.Translate(),
                compactLabelKey.Translate(),
                badge);

            UiTooltip.Register(itemRect, expandedLabelKey.Translate());

            Event ev = Event.current;
            if (ev != null)
            {
                if (ev.type == EventType.MouseDown && ev.button == 0 && isOver)
                {
                    navScrubDragging = true;
                    SwitchPanelPage(page, pageIndex);
                    ev.Use();
                    return;
                }
                if (navScrubDragging)
                {
                    if (!Input.GetMouseButton(0) || ev.type == EventType.MouseUp)
                    {
                        navScrubDragging = false;
                    }
                    else if (isOver && currentPage != page)
                    {
                        SwitchPanelPage(page, pageIndex);
                    }
                }
            }
            if (Widgets.ButtonInvisible(itemRect) && currentPage != page)
            {
                SwitchPanelPage(page, pageIndex);
            }
        }

        private void SwitchPanelPage(PanelPage page, int pageIndex)
        {
            if (currentPage == page)
            {
                return;
            }
            if (currentPage == PanelPage.NeedOverflow)
            {
                FlushNboQolSettings();
            }
            pageSlideDirection = pageIndex > (int)currentPage ? 1 : -1;
            UiAnim.SetFloat(901, 0.05f);
            currentPage = page;
        }

        private void DrawPageTitleWithInfo(Rect titleRect, string titleKey, string detailTipKey)
        {
            string title = titleKey.Translate();
            DrawPageTitle(new Rect(titleRect.x, titleRect.y, titleRect.width, titleRect.height), title);
            float titleWidth = UiText.MeasureTextWidth(title, GameFont.Medium);
            const float badgeSize = 20f;
            float badgeX = Mathf.Round(Mathf.Min(titleRect.x + titleWidth + 8f, titleRect.x + titleRect.width - badgeSize));
            Vector2 titleSize = UiText.CalcSize(title, GameFont.Medium);
            float textCenterY = titleRect.y + (titleRect.height - titleSize.y) * 0.5f + titleSize.y * 0.5f;
            float badgeY = Mathf.Round(textCenterY - badgeSize * 0.5f);
            Rect badgeRect = new Rect(badgeX, badgeY, badgeSize, badgeSize);
            DrawInfoBadge(badgeRect, detailTipKey.Translate());
        }

        private void DrawInfoBadge(Rect rect, string tooltip)
        {
            bool hovered = Mouse.IsOver(rect);
            float hover = UiAnim.State(6950, hovered, 22f);
            float radius = UiTheme.Tokens.InfoBadgeCornerRadius;
            UiWidgets.DrawRoundedRectOutline(rect, UiTheme.ControlStroke, radius, 1f, UiTheme.ControlFill);
            if (hover > 0.005f)
            {
                UiWidgets.DrawRoundedRect(rect.ContractedBy(1f), UiAnim.WithAlphaMul(UiTheme.HoverStateLayer, hover), Mathf.Max(0f, radius - 1f));
            }
            UiText.DrawLabel(rect, "?", UiTheme.Primary, TextAnchor.MiddleCenter, GameFont.Small);
            if (!string.IsNullOrEmpty(tooltip))
            {
                UiTooltip.Register(rect, tooltip);
            }
        }

        private bool DrawButton(Rect rect, string label, bool emphasized, bool enabled, int animationId)
        {
            return UiText.DrawButton(rect, label, emphasized, enabled, animationId);
        }

        private bool DrawMiniButton(Rect rect, string label, bool enabled, int animationId)
        {
            return UiText.DrawMiniButton(rect, label, enabled, animationId);
        }

        private void DrawPageTitle(Rect rect, string text)
        {
            UiText.DrawPageTitle(rect, text);
        }

        private void DrawLabelVerticallyCentered(Rect rect, string text, Color color, TextAnchor anchor, GameFont font)
        {
            UiText.DrawLabelVerticallyCentered(rect, text, color, anchor, font);
        }

        private float DrawWrappedText(float x, float y, float width, string text, Color color, GameFont font)
        {
            return UiText.DrawWrappedText(x, y, width, text, color, font);
        }

        private void DrawWrappedText(Rect rect, string text, Color color, GameFont font)
        {
            UiText.DrawWrappedText(rect, text, color, font);
        }

        private float CalcWrappedHeight(string text, float width)
        {
            return UiText.CalcWrappedHeight(text, width);
        }

        private float CalcWrappedHeight(string text, float width, GameFont font)
        {
            return UiText.CalcWrappedHeight(text, width, font);
        }
    }
}
