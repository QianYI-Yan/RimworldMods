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
        private static int nextOpenAnimId = 940000;

        private readonly MoonLightQoLPanel owner;
        private readonly Rect targetScreenRect;
        private readonly Vector2 menuSize;
        private readonly bool openedFromAppIcon;
        private readonly float openedTime;
        private readonly int openedFrame;
        private readonly int openAnimId;
        private bool closedByAction;
        private bool waitForMouseRelease;

        public SystemMenuWindow(MoonLightQoLPanel owner, Rect targetScreenRect, bool openedFromAppIcon)
        {
            this.owner = owner;
            this.targetScreenRect = targetScreenRect;
            this.openedFromAppIcon = openedFromAppIcon;
            openedTime = Time.realtimeSinceStartup;
            openedFrame = Time.frameCount;
            waitForMouseRelease = openedFromAppIcon && Input.GetMouseButton(0);
            menuSize = ComputeWindowSize();
            openAnimId = nextOpenAnimId;
            nextOpenAnimId += 2;
            if (nextOpenAnimId > 949000)
            {
                nextOpenAnimId = 940000;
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
            closeOnClickedOutside = true;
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

        public override void WindowUpdate()
        {
            base.WindowUpdate();
            if (closedByAction)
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
            if (closedByAction) return;
            if (openedFromAppIcon && owner != null && Time.frameCount != openedFrame)
            {
                if (waitForMouseRelease)
                {
                    if (!Input.GetMouseButton(0))
                    {
                        waitForMouseRelease = false;
                    }
                }
                else if (Input.GetMouseButtonDown(0))
                {
                    Vector2 mouse = Verse.UI.MousePositionOnUIInverted;
                    if (!windowRect.Contains(mouse)
                        && owner.IsScreenPointOnAppIcon(mouse)
                        && Time.realtimeSinceStartup - openedTime <= 0.6f)
                    {
                        Close();
                        owner.HandleAppIconDoubleClick();
                    }
                }
            }
        }

        public override void DoWindowContents(Rect inRect)
        {
            if (closedByAction)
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
                Color shadow = T.MenuShadow;
                UiDrawPrimitives.DrawRoundedRect(
                    new Rect(panelRect.x, panelRect.y + 3f, panelRect.width, panelRect.height),
                    shadow,
                    T.MenuCornerRadius);
                if (T.MenuBorderThickness > 0.01f && T.MenuBorder.a > 0.004f)
                {
                    UiDrawPrimitives.DrawRoundedRectOutline(panelRect, T.MenuBorder, T.MenuCornerRadius, T.MenuBorderThickness, T.MenuBackground);
                }
                else
                {
                    UiDrawPrimitives.DrawRoundedRect(panelRect, T.MenuBackground, T.MenuCornerRadius);
                }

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

                float sepHeight = T.MenuSeparatorHeight;
                Rect separator = new Rect(
                    Mathf.Round(panelRect.x + 12f),
                    Mathf.Round(y + sepHeight * 0.5f),
                    Mathf.Max(1f, Mathf.Round(panelRect.width - 24f)),
                    1f);
                UiDrawPrimitives.DrawRoundedRect(separator, T.MenuSeparator, 0f);
                y += sepHeight;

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
            float hover = UiAnim.State(930000 + (int)action, hovered, 24f);
            float pressed = UiAnim.State(931000 + (int)action, hovered && Input.GetMouseButton(0), 32f);
            if (hover > 0.005f || pressed > 0.005f)
            {
                Color hoverFill = T.MenuHoverFill;
                if (pressed > 0.005f)
                {
                    hoverFill = Color.Lerp(hoverFill, Color.black, pressed * 0.18f);
                }
                hoverFill.a *= Mathf.Max(hover, pressed);
                float itemRadius = Mathf.Max(0f, T.MenuCornerRadius - 2f);
                UiDrawPrimitives.DrawRoundedRect(itemRect, hoverFill, itemRadius);
            }
            Color textColor = enabled ? Color.Lerp(T.MenuText, T.MenuHoverText, hover) : T.MenuDisabledText;
            if (glyph != null)
            {
                Rect iconRect = new Rect(
                    Mathf.Round(itemRect.x + 10f),
                    Mathf.Round(itemRect.center.y - 8f),
                    16f,
                    16f);
                UiDrawPrimitives.DrawGlyph(iconRect, glyph, textColor);
            }
            float shortcutReserve = string.IsNullOrEmpty(shortcut) ? 44f : 90f;
            UiText.DrawLabel(
                new Rect(itemRect.x + 36f, itemRect.y, Mathf.Max(20f, itemRect.width - shortcutReserve), itemRect.height),
                label,
                textColor,
                TextAnchor.MiddleLeft,
                GameFont.Small);
            if (!string.IsNullOrEmpty(shortcut))
            {
                UiText.DrawLabel(
                    new Rect(itemRect.xMax - 78f, itemRect.y, 68f, itemRect.height),
                    shortcut,
                    UiAnim.WithAlphaMul(textColor, 0.72f),
                    TextAnchor.MiddleRight,
                    GameFont.Small);
            }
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
