using MoonLightQoL.UiKit.Core;
using Verse;
using Waylith.PlatformSpecific;
using Waylith.Windowing;

namespace MoonLightQoL.UI
{
    public static class PanelCursors
    {
        internal static void Apply(ResizeEdges edges)
        {
            if (edges == ResizeEdges.None)
            {
                RestoreDefault();
                return;
            }
            HardwareCursor.SetSystem(Map(edges));
        }

        internal static void RestoreDefault()
        {
            if (Prefs.CustomCursorEnabled)
            {
                // HardwareCursor.SetSystem 不会更新 UnityEngine.Cursor 的缓存，
                // 直接再次 Activate 会因纹理/hotspot 命中缓存被跳过，故先 Deactivate 清除缓存。
                CustomCursor.Deactivate();
                CustomCursor.Activate();
            }
            else
            {
                HardwareCursor.Reset();
            }
        }

        private static SystemCursor Map(ResizeEdges edges)
        {
            switch (edges)
            {
                case ResizeEdges.Left:
                case ResizeEdges.Right:
                    return SystemCursor.EwResize;
                case ResizeEdges.Top:
                case ResizeEdges.Bottom:
                    return SystemCursor.NsResize;
                case ResizeEdges.Left | ResizeEdges.Top:
                case ResizeEdges.Right | ResizeEdges.Bottom:
                    return SystemCursor.NwseResize;
                case ResizeEdges.Right | ResizeEdges.Top:
                case ResizeEdges.Left | ResizeEdges.Bottom:
                    return SystemCursor.NeswResize;
                default:
                    return SystemCursor.Default;
            }
        }
    }
}
