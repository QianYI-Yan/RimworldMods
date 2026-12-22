using System;
using UnityEngine;
using Verse;

namespace MoonLightQoL.UI
{
    [StaticConstructorOnStartup]
    public static class PanelCursors
    {
        private const int Size = 32;
        private const float Hotspot = Size * 0.5f;

        private static readonly Texture2D Horizontal = CreateCursor(0);
        private static readonly Texture2D Vertical = CreateCursor(1);
        private static readonly Texture2D DiagonalNwse = CreateCursor(2);
        private static readonly Texture2D DiagonalNesw = CreateCursor(3);

        internal static void Apply(ResizeEdges edges)
        {
            if (edges == ResizeEdges.None)
            {
                RestoreDefault();
                return;
            }
            Texture2D texture = null;
            switch (edges)
            {
                case ResizeEdges.Left:
                case ResizeEdges.Right:
                    texture = Horizontal;
                    break;
                case ResizeEdges.Top:
                case ResizeEdges.Bottom:
                    texture = Vertical;
                    break;
                case ResizeEdges.Left | ResizeEdges.Top:
                case ResizeEdges.Right | ResizeEdges.Bottom:
                    texture = DiagonalNwse;
                    break;
                case ResizeEdges.Right | ResizeEdges.Top:
                case ResizeEdges.Left | ResizeEdges.Bottom:
                    texture = DiagonalNesw;
                    break;
            }
            if (texture != null)
            {
                UnityEngine.Cursor.SetCursor(texture, new Vector2(Hotspot, Hotspot), CursorMode.Auto);
            }
        }

        internal static void RestoreDefault()
        {
            if (Prefs.CustomCursorEnabled)
            {
                CustomCursor.Activate();
            }
            else
            {
                UnityEngine.Cursor.SetCursor(null, Vector2.zero, CursorMode.Auto);
            }
        }

        private static Texture2D CreateCursor(int kind)
        {
            Texture2D texture = new Texture2D(Size, Size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave
            };
            Color[] pixels = new Color[Size * Size];
            for (int py = 0; py < Size; py++)
            {
                float y = py + 0.5f;
                for (int px = 0; px < Size; px++)
                {
                    float x = px + 0.5f;
                    float signedDistance = ShapeDistance(x, y, kind);
                    float coreAlpha = Mathf.Clamp01(0.5f - signedDistance);
                    float outlineAlpha = Mathf.Clamp01(0.5f - (signedDistance - 1.15f));
                    float alpha = coreAlpha + outlineAlpha * (1f - coreAlpha);
                    if (alpha <= 0.001f)
                    {
                        pixels[py * Size + px] = new Color(0f, 0f, 0f, 0f);
                        continue;
                    }
                    float value = Mathf.Lerp(0.05f, 1f, coreAlpha / alpha);
                    pixels[py * Size + px] = new Color(value, value, value, alpha);
                }
            }
            texture.SetPixels(pixels);
            texture.Apply();
            return texture;
        }

        private static float ShapeDistance(float x, float y, int kind)
        {
            switch (kind)
            {
                case 0:
                    return Mathf.Min(
                        Mathf.Min(Line(x, y, 4f, 16f, 28f, 16f), Line(x, y, 5f, 16f, 10f, 10.5f)),
                        Mathf.Min(
                            Mathf.Min(Line(x, y, 5f, 16f, 10f, 21.5f), Line(x, y, 27f, 16f, 22f, 10.5f)),
                            Line(x, y, 27f, 16f, 22f, 21.5f)));
                case 1:
                    return Mathf.Min(
                        Mathf.Min(Line(x, y, 16f, 4f, 16f, 28f), Line(x, y, 16f, 5f, 10.5f, 10f)),
                        Mathf.Min(
                            Mathf.Min(Line(x, y, 16f, 5f, 21.5f, 10f), Line(x, y, 16f, 27f, 10.5f, 22f)),
                            Line(x, y, 16f, 27f, 21.5f, 22f)));
                case 2:
                    // NW-SE "\"：坐标底行为 y=0，左上为 (7,25)、右下为 (25,7)
                    return Mathf.Min(
                        Mathf.Min(Line(x, y, 7f, 25f, 25f, 7f), Line(x, y, 7f, 25f, 7f, 19f)),
                        Mathf.Min(
                            Mathf.Min(Line(x, y, 7f, 25f, 13f, 25f), Line(x, y, 25f, 7f, 25f, 13f)),
                            Line(x, y, 25f, 7f, 19f, 7f)));
                default:
                    // NE-SW "/"：右上为 (25,25)、左下为 (7,7)
                    return Mathf.Min(
                        Mathf.Min(Line(x, y, 25f, 25f, 7f, 7f), Line(x, y, 25f, 25f, 25f, 19f)),
                        Mathf.Min(
                            Mathf.Min(Line(x, y, 25f, 25f, 19f, 25f), Line(x, y, 7f, 7f, 7f, 13f)),
                            Line(x, y, 7f, 7f, 13f, 7f)));
            }
        }

        private static float Line(float x, float y, float x1, float y1, float x2, float y2)
        {
            float dx = x2 - x1;
            float dy = y2 - y1;
            float lengthSq = dx * dx + dy * dy;
            float t = lengthSq > 0.0001f
                ? Mathf.Clamp01(((x - x1) * dx + (y - y1) * dy) / lengthSq)
                : 0f;
            float nx = x1 + dx * t;
            float ny = y1 + dy * t;
            float distance = Mathf.Sqrt((x - nx) * (x - nx) + (y - ny) * (y - ny));
            return distance - 0.85f;
        }
    }
}
