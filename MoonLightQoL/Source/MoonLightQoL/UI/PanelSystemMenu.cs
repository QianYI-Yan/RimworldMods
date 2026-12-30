using MoonLightQoL.UiKit.Core;
using UnityEngine;
using Verse;

namespace MoonLightQoL.UI
{
    internal enum SystemMenuAction
    {
        Restore,
        Move,
        Size,
        Minimize,
        Maximize,
        Close
    }

    /// <summary>Windows 经典系统菜单（顶层独立窗口）：点击菜单外、Esc 或条目自动关闭。</summary>
    internal sealed class SystemMenuWindow : Window
    {
        private const string CloseShortcut = "Ctrl+W";
        public const float ShadowInset = 4f;
        private static int nextOpenAnimId = 5000000;

        private readonly MoonLightQoLPanel owner;
        private readonly Rect targetScreenRect;
        private readonly Vector2 menuSize;
        private readonly int openAnimId;
        private readonly bool openedFromAppIcon;
        private readonly float openedRealtime;
        private bool closedByAction;
        private bool pendingClose;
        private bool pendingDoubleClickCloseOwner;

        public SystemMenuWindow(MoonLightQoLPanel owner, Rect targetScreenRect, bool openedFromAppIcon)
        {
            this.owner = owner;
            this.targetScreenRect = targetScreenRect;
            this.openedFromAppIcon = openedFromAppIcon;
            openedRealtime = Time.realtimeSinceStartup;
            menuSize = ComputeWindowSize();
            openAnimId = nextOpenAnimId;
            nextOpenAnimId += 2;
            if (nextOpenAnimId > 5008000)
            {
                nextOpenAnimId = 5000000;
            }
            UiAnim.SetFloat(openAnimId, 0f);
            layer = WindowLayer.GameUI;
            forcePause = false;
            absorbInputAroundWindow = true;
            preventCameraMotion = false;
            doWindowBackground = false;
            drawShadow = false;
            doCloseX = false;
            doCloseButton = false;
            // 由 Notify_ClickOutsideWindow 自行接管外部点击：避免 WindowStack 在第二次点击图标时
            // 先一步按 closeOnClickedOutside 移除菜单，导致系统级双击关窗永远收不到事件。
            closeOnClickedOutside = false;
            closeOnCancel = true;
            closeOnAccept = false;
            onlyOneOfTypeAllowed = true;
            draggable = false;
            resizeable = false;
            forceCatchAcceptAndCancelEventEvenIfUnfocused = true;
        }

        public static float ComputeMenuHeight()
        {
            UiThemeTokens tokens = UiTheme.Tokens;
            return tokens.MenuPaddingY * 2f + tokens.MenuItemHeight * 6f + tokens.MenuSeparatorHeight;
        }

        public static Vector2 ComputeWindowSize()
        {
            UiThemeTokens tokens = UiTheme.Tokens;
            return new Vector2(tokens.MenuWidth + ShadowInset * 2f, ComputeMenuHeight() + ShadowInset * 2f);
        }

        public override Vector2 InitialSize => menuSize;

        protected override float Margin => 0f;

        protected override void SetInitialSizeAndPosition()
        {
            windowRect = targetScreenRect;
        }

        private bool IsEnabled(SystemMenuAction action)
        {
            if (owner == null)
            {
                return false;
            }
            switch (action)
            {
                case SystemMenuAction.Restore:
                    return owner.SystemMenuCanRestore;
                case SystemMenuAction.Move:
                    return owner.SystemMenuCanMove;
                case SystemMenuAction.Size:
                    return owner.SystemMenuCanSize;
                case SystemMenuAction.Minimize:
                    return owner.SystemMenuCanMinimize;
                case SystemMenuAction.Maximize:
                    return owner.SystemMenuCanMaximize;
                case SystemMenuAction.Close:
                    return true;
                default:
                    return false;
            }
        }

        private void Activate(SystemMenuAction action)
        {
            if (closedByAction || !IsEnabled(action))
            {
                return;
            }
            closedByAction = true;
            MoonLightQoLPanel target = owner;
            Close();
            target?.ExecuteSystemMenuAction(action);
        }

        private void TryActivateByKey(KeyCode key)
        {
            if (closedByAction || !Input.GetKeyDown(key))
            {
                return;
            }
            SystemMenuAction action;
            switch (key)
            {
                case KeyCode.R:
                    action = SystemMenuAction.Restore;
                    break;
                case KeyCode.M:
                    action = SystemMenuAction.Move;
                    break;
                case KeyCode.S:
                    action = SystemMenuAction.Size;
                    break;
                case KeyCode.N:
                    action = SystemMenuAction.Minimize;
                    break;
                case KeyCode.X:
                    action = SystemMenuAction.Maximize;
                    break;
                case KeyCode.C:
                    action = SystemMenuAction.Close;
                    break;
                default:
                    return;
            }
            if (IsEnabled(action))
            {
                Activate(action);
            }
        }

        private bool ProcessPendingClose()
        {
            if (!pendingClose)
            {
                return false;
            }
            pendingClose = false;
            bool doDoubleClick = pendingDoubleClickCloseOwner;
            pendingDoubleClickCloseOwner = false;
            closedByAction = true;
            MoonLightQoLPanel target = owner;
            Close();
            if (doDoubleClick)
            {
                target?.HandleAppIconDoubleClick();
            }
            return true;
        }

        public override void WindowUpdate()
        {
            base.WindowUpdate();
            if (ProcessPendingClose() || closedByAction)
            {
                return;
            }
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                Close();
                return;
            }
            if (Input.GetKeyDown(KeyCode.W) && (Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl)))
            {
                Activate(SystemMenuAction.Close);
                return;
            }
            TryActivateByKey(KeyCode.R);
            if (closedByAction) return;
            TryActivateByKey(KeyCode.M);
            if (closedByAction) return;
            TryActivateByKey(KeyCode.S);
            if (closedByAction) return;
            TryActivateByKey(KeyCode.N);
            if (closedByAction) return;
            TryActivateByKey(KeyCode.X);
            if (closedByAction) return;
            TryActivateByKey(KeyCode.C);
        }

        public override void Notify_ClickOutsideWindow()
        {
            base.Notify_ClickOutsideWindow();
            if (closedByAction || pendingClose)
            {
                return;
            }
            Event current = Event.current;
            int clickCount = current != null ? current.clickCount : 1;
            bool leftClick = current == null || current.button == 0;
            Vector2 mouse = Verse.UI.MousePositionOnUIInverted;
            bool onAppIcon = leftClick && owner != null && owner.IsScreenPointOnAppIcon(mouse);
            bool doubleClickOnIcon = onAppIcon
                && (clickCount >= 2 || (openedFromAppIcon && Time.realtimeSinceStartup - openedRealtime <= 0.45f));
            // 不可在 WindowStack.NotifyOutsideClicks 的 foreach 内同步 Close()，延迟至 WindowUpdate / DoWindowContents 处理。
            current?.Use();
            pendingClose = true;
            pendingDoubleClickCloseOwner = doubleClickOnIcon;
        }

        public override void DoWindowContents(Rect inRect)
        {
            if (ProcessPendingClose() || closedByAction)
            {
                return;
            }
            float openT = UiAnim.Float(openAnimId, 1f, 22f);
            float eased = UiAnim.EaseOutCubic(openT);
            bool interactive = openT > 0.80f;
            UiThemeTokens T = UiTheme.Tokens;
            float offsetY = (1f - eased) * -4f;
            Rect panelRect = new Rect(
                inRect.x + ShadowInset,
                inRect.y + offsetY + ShadowInset,
                Mathf.Max(1f, inRect.width - ShadowInset * 2f),
                Mathf.Max(1f, inRect.height - ShadowInset * 2f));

            float previousGlobalAlpha = UiTheme.GlobalAlpha;
            UiTheme.GlobalAlpha = previousGlobalAlpha * eased;
            try
            {
                UiMenuVisuals.DrawPanelSurface(panelRect);
                float y = panelRect.y + T.MenuPaddingY;
                if (DrawMenuItem(
                    panelRect,
                    ref y,
                    SystemMenuAction.Restore,
                    "MLQ.SysMenuRestore".Translate(),
                    PanelGlyphs.Restore,
                    null,
                    interactive))
                {
                    return;
                }
                if (DrawMenuItem(
                    panelRect,
                    ref y,
                    SystemMenuAction.Move,
                    "MLQ.SysMenuMove".Translate(),
                    null,
                    null,
                    interactive))
                {
                    return;
                }
                if (DrawMenuItem(
                    panelRect,
                    ref y,
                    SystemMenuAction.Size,
                    "MLQ.SysMenuSize".Translate(),
                    null,
                    null,
                    interactive))
                {
                    return;
                }
                if (DrawMenuItem(
                    panelRect,
                    ref y,
                    SystemMenuAction.Minimize,
                    "MLQ.SysMenuMinimize".Translate(),
                    PanelGlyphs.Minimize,
                    null,
                    interactive))
                {
                    return;
                }
                if (DrawMenuItem(
                    panelRect,
                    ref y,
                    SystemMenuAction.Maximize,
                    "MLQ.SysMenuMaximize".Translate(),
                    PanelGlyphs.Maximize,
                    null,
                    interactive))
                {
                    return;
                }

                UiMenuVisuals.DrawSeparator(panelRect, ref y);

                if (DrawMenuItem(
                    panelRect,
                    ref y,
                    SystemMenuAction.Close,
                    "MLQ.SysMenuClose".Translate(),
                    PanelGlyphs.Close,
                    CloseShortcut,
                    interactive))
                {
                    return;
                }
            }
            finally
            {
                UiTheme.GlobalAlpha = previousGlobalAlpha;
            }
        }

        private bool DrawMenuItem(
            Rect panelRect,
            ref float y,
            SystemMenuAction action,
            string label,
            Texture2D glyph,
            string shortcut,
            bool interactive)
        {
            UiThemeTokens T = UiTheme.Tokens;
            float itemHeight = T.MenuItemHeight;
            Rect itemRect = new Rect(panelRect.x + 2f, y, Mathf.Max(4f, panelRect.width - 4f), itemHeight);
            bool enabled = IsEnabled(action);
            bool hovered = enabled && interactive && Mouse.IsOver(itemRect);
            float hover = UiAnim.State(5010000 + (int)action, hovered, 24f);
            float pressed = UiAnim.State(5020000 + (int)action, hovered && Input.GetMouseButton(0), 32f);
            UiMenuItem item = new UiMenuItem
            {
                Label = label,
                Icon = glyph,
                Enabled = enabled,
                ReserveIconSpace = true,
                RightText = shortcut,
                RightFont = GameFont.Small,
                RightReserve = 90f,
                RightTextWidth = 68f
            };
            UiMenuVisuals.DrawMenuItem(itemRect, item, hover, pressed);
            y += itemHeight;
            if (enabled && interactive && Widgets.ButtonInvisible(itemRect))
            {
                Activate(action);
                return true;
            }
            return false;
        }

        public override void OnCancelKeyPressed()
        {
            Close();
            Event.current?.Use();
        }

        public override void Notify_ResolutionChanged()
        {
            Close();
        }
    }
}
