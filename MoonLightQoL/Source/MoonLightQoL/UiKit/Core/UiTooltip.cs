using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace MoonLightQoL.UiKit.Core
{
    /// <summary>
    /// 主题化自绘 Tooltip：延迟顶层渲染，替代 RimWorld 原版黑灰提示框。
    /// 窗口内使用 BeginFrame(ownerId) → Register() → DrawOverlay(ownerId) / EndFrame(ownerId)；
    /// 每个窗口实例持有独立通道，多层窗口同时绘制时互不覆盖 hover 状态。
    /// 世界 HUD（Gizmo / ITab 等）使用独立的 BeginOverlayFrame() → RegisterOverlay() → EndOverlayFrame() 通道。
    /// </summary>
    public static class UiTooltip
    {
        private const float HoverDelay = 0.25f;

        private sealed class Channel
        {
            public readonly int FadeAnimId;
            public bool FrameHasHover;
            public float FrameArea;
            public string FrameText;
            public Rect FrameRect;
            public bool HasTarget;
            public string TargetText;
            public Rect TargetRect;
            public float HoverStartTime;
            public string DisplayText = string.Empty;
            public int LastTouchedFrame;

            public Channel(int fadeAnimId)
            {
                FadeAnimId = fadeAnimId;
            }
        }

        private static readonly Dictionary<int, Channel> WindowChannels = new Dictionary<int, Channel>();
        private static readonly Channel OverlayChannel = new Channel(950001);
        private static Channel currentWindowChannel;
        private static int nextChannelFadeAnimId = 900000000;
        private static int lastChannelPurgeFrame;
        private static int nextOwnerId = 1;
        private static readonly System.Collections.Generic.List<System.Func<bool>> OverlaySuppressors =
            new System.Collections.Generic.List<System.Func<bool>>();

        public static int AllocateOwnerId()
        {
            return System.Threading.Interlocked.Increment(ref nextOwnerId);
        }

        public static void RegisterOverlaySuppressor(System.Func<bool> suppressor)
        {
            if (suppressor != null && !OverlaySuppressors.Contains(suppressor))
            {
                OverlaySuppressors.Add(suppressor);
            }
        }

        public static bool IsOverlaySuppressed()
        {
            for (int i = 0; i < OverlaySuppressors.Count; i++)
            {
                try
                {
                    if (OverlaySuppressors[i] != null && OverlaySuppressors[i]())
                    {
                        return true;
                    }
                }
                catch
                {
                    // 回调异常时不阻塞 HUD 提示绘制
                }
            }
            return false;
        }

        private static Channel GetWindowChannel(int ownerId)
        {
            PurgeStaleChannels();
            if (!WindowChannels.TryGetValue(ownerId, out Channel channel) || channel == null)
            {
                channel = new Channel(nextChannelFadeAnimId++);
                WindowChannels[ownerId] = channel;
            }
            channel.LastTouchedFrame = Time.frameCount;
            return channel;
        }

        private static void PurgeStaleChannels()
        {
            int frame = Time.frameCount;
            if (WindowChannels.Count <= 16 && frame - lastChannelPurgeFrame < 600)
            {
                return;
            }
            lastChannelPurgeFrame = frame;
            List<int> stale = null;
            foreach (KeyValuePair<int, Channel> pair in WindowChannels)
            {
                if (frame - pair.Value.LastTouchedFrame > 3600)
                {
                    if (stale == null)
                    {
                        stale = new List<int>();
                    }
                    stale.Add(pair.Key);
                }
            }
            if (stale == null)
            {
                return;
            }
            for (int i = 0; i < stale.Count; i++)
            {
                if (WindowChannels.TryGetValue(stale[i], out Channel channel) && channel != null)
                {
                    UiAnim.ResetState(channel.FadeAnimId);
                }
                WindowChannels.Remove(stale[i]);
            }
        }

        public static void BeginFrame(int ownerId = 0)
        {
            currentWindowChannel = GetWindowChannel(ownerId);
            ResetFrame(currentWindowChannel);
        }

        public static void Register(Rect rect, string text)
        {
            Channel channel = currentWindowChannel ?? (currentWindowChannel = GetWindowChannel(0));
            RegisterInChannel(channel, rect, text);
        }

        public static void EndFrame(Rect bounds, int ownerId = 0)
        {
            Channel channel = GetWindowChannel(ownerId);
            DrawChannel(channel, bounds);
            if (ReferenceEquals(currentWindowChannel, channel))
            {
                currentWindowChannel = null;
            }
        }

        public static void DrawOverlay(Rect bounds, int ownerId = 0)
        {
            Channel channel = GetWindowChannel(ownerId);
            DrawChannel(channel, bounds);
        }

        public static void BeginOverlayFrame()
        {
            ResetFrame(OverlayChannel);
        }

        private const int OverlayImmediateWindowId = 950002;

        public static void RegisterOverlay(Rect rect, string text)
        {
            if (string.IsNullOrEmpty(text) || rect.width <= 0.5f || rect.height <= 0.5f)
            {
                return;
            }
            if (!Mouse.IsOver(rect))
            {
                return;
            }
            Vector2 screenPos = GUIUtility.GUIToScreenPoint(rect.position);
            Rect screenRect = new Rect(screenPos.x, screenPos.y, rect.width, rect.height);
            RegisterInChannel(OverlayChannel, screenRect, text, checkMouseOver: false);
        }

        public static void EndOverlayFrame(Rect bounds, bool suppressed = false)
        {
            if (suppressed)
            {
                ClearChannel(OverlayChannel);
                return;
            }
            DrawChannel(OverlayChannel, bounds, useImmediateOverlayWindow: true);
        }

        private static void ResetFrame(Channel channel)
        {
            channel.FrameHasHover = false;
            channel.FrameArea = float.PositiveInfinity;
            channel.FrameText = null;
            channel.FrameRect = default;
        }

        private static void ClearChannel(Channel channel)
        {
            ResetFrame(channel);
            channel.HasTarget = false;
            channel.TargetText = null;
            channel.TargetRect = default;
            channel.DisplayText = string.Empty;
            UiAnim.SetFloat(channel.FadeAnimId, 0f);
        }

        private static void RegisterInChannel(Channel channel, Rect rect, string text, bool checkMouseOver = true)
        {
            if (string.IsNullOrEmpty(text) || rect.width <= 0.5f || rect.height <= 0.5f)
            {
                return;
            }
            if (checkMouseOver && !Mouse.IsOver(rect))
            {
                return;
            }
            float area = rect.width * rect.height;
            if (channel.FrameHasHover && area > channel.FrameArea + 0.01f)
            {
                return;
            }
            // 最小面积 / 最内层优先：面积更小或相等的后注册控件替换外层卡片提示。
            channel.FrameHasHover = true;
            channel.FrameArea = area;
            channel.FrameText = text;
            channel.FrameRect = rect;
        }

        private static void DrawChannel(Channel channel, Rect bounds, bool useImmediateOverlayWindow = false)
        {
            if (Event.current == null)
            {
                return;
            }

            if (channel.FrameHasHover)
            {
                bool sameTarget = channel.HasTarget
                    && string.Equals(channel.TargetText, channel.FrameText, System.StringComparison.Ordinal)
                    && Mathf.Abs(channel.TargetRect.x - channel.FrameRect.x) < 0.5f
                    && Mathf.Abs(channel.TargetRect.y - channel.FrameRect.y) < 0.5f
                    && Mathf.Abs(channel.TargetRect.width - channel.FrameRect.width) < 0.5f
                    && Mathf.Abs(channel.TargetRect.height - channel.FrameRect.height) < 0.5f;
                if (!sameTarget)
                {
                    channel.TargetText = channel.FrameText;
                    channel.TargetRect = channel.FrameRect;
                    channel.HoverStartTime = Time.unscaledTime;
                }
                channel.HasTarget = true;
                channel.DisplayText = channel.FrameText;
            }
            else
            {
                channel.HasTarget = false;
            }

            bool ready = channel.HasTarget && (Time.unscaledTime - channel.HoverStartTime) >= HoverDelay;
            float shownAlpha = UiAnim.State(channel.FadeAnimId, ready, ready ? 16f : 26f);
            if (shownAlpha <= 0.005f)
            {
                if (!channel.HasTarget && shownAlpha <= 0.005f)
                {
                    channel.DisplayText = string.Empty;
                }
                return;
            }
            if (string.IsNullOrEmpty(channel.DisplayText) || !UiAnim.IsRepaint)
            {
                return;
            }

            UiThemeTokens T = UiTheme.Tokens;
            float padding = Mathf.Max(4f, T.TooltipPadding);
            float maxTextWidth = Mathf.Max(80f, T.TooltipMaxWidth - padding * 2f);
            float naturalWidth = MeasureNaturalWidth(channel.DisplayText, maxTextWidth, GameFont.Small);
            float textWidth = Mathf.Clamp(naturalWidth, 40f, maxTextWidth);
            float textHeight = UiText.CalcWrappedHeight(channel.DisplayText, textWidth, GameFont.Small);

            float tipWidth = textWidth + padding * 2f;
            float tipHeight = textHeight + padding * 2f;
            float maxAllowedWidth = Mathf.Max(80f, bounds.width - 8f);
            if (tipWidth > maxAllowedWidth)
            {
                tipWidth = maxAllowedWidth;
                textWidth = Mathf.Max(40f, tipWidth - padding * 2f);
                textHeight = UiText.CalcWrappedHeight(channel.DisplayText, textWidth, GameFont.Small);
                tipHeight = textHeight + padding * 2f;
            }
            string tipText = channel.DisplayText;
            float maxTipHeight = Mathf.Max(120f, Mathf.Min(bounds.height - 8f, Verse.UI.screenHeight - 24f));
            if (tipHeight > maxTipHeight)
            {
                tipHeight = maxTipHeight;
                textHeight = Mathf.Max(1f, tipHeight - padding * 2f);
                float lineHeight = Mathf.Max(1f, Text.LineHeightOf(GameFont.Small));
                int maxLines = Mathf.Max(1, Mathf.FloorToInt((textHeight + 0.01f) / lineHeight));
                tipText = UiText.ClampToLines(channel.DisplayText, textWidth, GameFont.Small, maxLines);
                textHeight = Mathf.Min(textHeight, UiText.CalcWrappedHeight(tipText, textWidth, GameFont.Small));
                tipHeight = textHeight + padding * 2f;
            }

            Vector2 mouse = useImmediateOverlayWindow ? Verse.UI.MousePositionOnUIInverted : Event.current.mousePosition;
            float x = mouse.x + 14f;
            float y = mouse.y + 18f;
            if (x + tipWidth > bounds.xMax - 4f)
            {
                x = mouse.x - 14f - tipWidth;
            }
            if (y + tipHeight > bounds.yMax - 4f)
            {
                y = mouse.y - 12f - tipHeight;
            }
            x = Mathf.Clamp(x, bounds.x + 4f, Mathf.Max(bounds.x + 4f, bounds.xMax - tipWidth - 4f));
            y = Mathf.Clamp(y, bounds.y + 4f, Mathf.Max(bounds.y + 4f, bounds.yMax - tipHeight - 4f));
            Rect tipRect = new Rect(Mathf.Round(x), Mathf.Round(y), tipWidth, tipHeight);

            if (useImmediateOverlayWindow && Find.WindowStack != null)
            {
                float alpha = shownAlpha;
                string drawText = tipText;
                float drawTextW = textWidth;
                float drawTextH = textHeight;
                float drawPad = padding;
                Find.WindowStack.ImmediateWindow(
                    OverlayImmediateWindowId,
                    tipRect,
                    WindowLayer.Super,
                    () => DrawTooltipVisuals(
                        new Rect(0f, 0f, tipRect.width, tipRect.height),
                        T,
                        alpha,
                        drawText,
                        drawTextW,
                        drawTextH,
                        drawPad),
                    doBackground: false,
                    absorbInputAroundWindow: false,
                    shadowAlpha: 0f);
                return;
            }
            DrawTooltipVisuals(tipRect, T, shownAlpha, tipText, textWidth, textHeight, padding);
        }

        private static void DrawTooltipVisuals(
            Rect tipRect,
            UiThemeTokens T,
            float shownAlpha,
            string tipText,
            float textWidth,
            float textHeight,
            float padding)
        {
            if (!UiAnim.IsRepaint)
            {
                return;
            }
            float cornerRadius = T.TooltipCornerRadius;
            Color shadow = T.TooltipShadow;
            shadow.a *= shownAlpha;
            if (shadow.a > 0.004f)
            {
                UiDrawPrimitives.DrawRoundedRect(
                    new Rect(tipRect.x, tipRect.y + 2f, tipRect.width, tipRect.height),
                    shadow,
                    cornerRadius);
            }

            Color background = T.TooltipBackground;
            background.a *= shownAlpha;
            if (T.TooltipBorderThickness > 0.01f && T.TooltipBorder.a > 0.004f)
            {
                Color border = T.TooltipBorder;
                border.a *= shownAlpha;
                UiDrawPrimitives.DrawRoundedRectOutline(tipRect, border, cornerRadius, T.TooltipBorderThickness, background);
            }
            else
            {
                UiDrawPrimitives.DrawRoundedRect(tipRect, background, cornerRadius);
            }

            Color textColor = T.TooltipText;
            textColor.a *= shownAlpha;
            UiText.DrawLabel(
                new Rect(tipRect.x + padding, tipRect.y + padding, textWidth, textHeight),
                tipText,
                textColor,
                TextAnchor.UpperLeft,
                GameFont.Small,
                wrap: true);
        }

        private static float MeasureNaturalWidth(string text, float maxWidth, GameFont font)
        {
            if (string.IsNullOrEmpty(text))
            {
                return 0f;
            }
            GameFont oldFont = Text.Font;
            try
            {
                Text.Font = font;
                float width = 0f;
                string[] lines = text.Split('\n');
                for (int i = 0; i < lines.Length; i++)
                {
                    string line = lines[i].TrimEnd('\r');
                    if (line.Length == 0)
                    {
                        continue;
                    }
                    width = Mathf.Max(width, Text.CalcSize(line).x);
                }
                return Mathf.Min(maxWidth, width);
            }
            finally
            {
                Text.Font = oldFont;
            }
        }
    }
}
