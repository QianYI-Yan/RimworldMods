using System;
using UnityEngine;
using Verse;

namespace MoonLightQoL.UI
{
    [StaticConstructorOnStartup]
    public static class PanelGlyphs
    {
        private const int TextureSize = 32;
        private const float CoordinateSize = 16f;

        public static readonly Texture2D Minimize;
        public static readonly Texture2D Maximize;
        public static readonly Texture2D Restore;
        public static readonly Texture2D Close;
        public static readonly Texture2D Check;
        public static readonly Texture2D Policy;
        public static readonly Texture2D Storage;
        public static readonly Texture2D Features;
        public static readonly Texture2D Notifications;
        public static readonly Texture2D ManyCats;
        public static readonly Texture2D NeedOverflow;
        public static readonly Texture2D YaOpt;

        static PanelGlyphs()
        {
            Minimize = CreateGlyph((x, y) => LineAlpha(x, y, 4f, 8f, 12f, 8f, 0.8f));
            Maximize = CreateGlyph((x, y) => SquareBorderAlpha(x, y, 8f, 8f, 4f, 0.8f));
            Restore = CreateGlyph((x, y) => Mathf.Max(
                SquareBorderAlpha(x, y, 9.5f, 6.5f, 3.2f, 0.75f),
                SquareBorderAlpha(x, y, 6.5f, 9.5f, 3.2f, 0.75f)));
            Close = CreateGlyph((x, y) => Mathf.Max(
                LineAlpha(x, y, 4f, 4f, 12f, 12f, 0.9f),
                LineAlpha(x, y, 12f, 4f, 4f, 12f, 0.9f)));
            Check = CreateGlyph((x, y) => Mathf.Max(
                LineAlpha(x, y, 3.5f, 8.5f, 6.5f, 11.5f, 0.95f),
                LineAlpha(x, y, 6.5f, 11.5f, 12.5f, 4.5f, 0.95f)));
            Policy = CreateGlyph((x, y) => Mathf.Max(
                Mathf.Max(CircleAlpha(x, y, 3.6f, 4.5f, 1.1f), LineAlpha(x, y, 6.2f, 4.5f, 13f, 4.5f, 0.8f)),
                Mathf.Max(
                    Mathf.Max(CircleAlpha(x, y, 3.6f, 8f, 1.1f), LineAlpha(x, y, 6.2f, 8f, 13f, 8f, 0.8f)),
                    Mathf.Max(CircleAlpha(x, y, 3.6f, 11.5f, 1.1f), LineAlpha(x, y, 6.2f, 11.5f, 13f, 11.5f, 0.8f)))));
            Storage = CreateGlyph((x, y) => Mathf.Max(
                SquareBorderAlpha(x, y, 8f, 8f, 5.2f, 0.85f),
                Mathf.Max(
                    LineAlpha(x, y, 5.2f, 6.2f, 10.8f, 6.2f, 0.55f),
                    LineAlpha(x, y, 5.2f, 9.8f, 10.8f, 9.8f, 0.55f))));
            Features = CreateGlyph((x, y) => Mathf.Max(
                Mathf.Max(LineAlpha(x, y, 3.5f, 4.5f, 12.5f, 4.5f, 0.6f), CircleAlpha(x, y, 6.2f, 4.5f, 1.4f)),
                Mathf.Max(
                    Mathf.Max(LineAlpha(x, y, 3.5f, 8f, 12.5f, 8f, 0.6f), CircleAlpha(x, y, 10.2f, 8f, 1.4f)),
                    Mathf.Max(LineAlpha(x, y, 3.5f, 11.5f, 12.5f, 11.5f, 0.6f), CircleAlpha(x, y, 7.2f, 11.5f, 1.4f)))));
            Notifications = CreateGlyph((x, y) => Mathf.Max(
                Mathf.Max(LineAlpha(x, y, 4.6f, 10.6f, 3.6f, 6.4f, 0.65f), LineAlpha(x, y, 3.6f, 6.4f, 8f, 3.4f, 0.65f)),
                Mathf.Max(
                    Mathf.Max(LineAlpha(x, y, 8f, 3.4f, 12.4f, 6.4f, 0.65f), LineAlpha(x, y, 12.4f, 6.4f, 11.4f, 10.6f, 0.65f)),
                    Mathf.Max(
                        LineAlpha(x, y, 4.6f, 10.6f, 11.4f, 10.6f, 0.65f),
                        Mathf.Max(CircleAlpha(x, y, 8f, 12.7f, 1.05f), LineAlpha(x, y, 8f, 2.4f, 8f, 3.6f, 0.55f))))));
            ManyCats = CreateGlyph((x, y) => Mathf.Max(
                Mathf.Max(SquareBorderAlpha(x, y, 5.2f, 4.8f, 2.2f, 0.7f), SquareBorderAlpha(x, y, 10.8f, 4.8f, 2.2f, 0.7f)),
                Mathf.Max(
                    Mathf.Max(SquareBorderAlpha(x, y, 5.2f, 11f, 2.2f, 0.7f), SquareBorderAlpha(x, y, 10.8f, 11f, 2.2f, 0.7f)),
                    CircleAlpha(x, y, 8f, 8f, 1.5f))));
            NeedOverflow = CreateGlyph((x, y) => Mathf.Max(
                Mathf.Max(SquareBorderAlpha(x, y, 8f, 8f, 5.2f, 0.55f), LineAlpha(x, y, 4.2f, 11.2f, 11.8f, 11.2f, 0.9f)),
                Mathf.Max(
                    LineAlpha(x, y, 4.2f, 8.2f, 9.2f, 8.2f, 0.9f),
                    LineAlpha(x, y, 4.2f, 5.2f, 7f, 5.2f, 0.9f))));
            YaOpt = CreateGlyph((x, y) => Mathf.Max(
                LineAlpha(x, y, 8.8f, 2.4f, 4.2f, 8.4f, 0.9f),
                Mathf.Max(
                    LineAlpha(x, y, 4.2f, 8.4f, 8.2f, 8.4f, 0.9f),
                    Mathf.Max(
                        LineAlpha(x, y, 8.8f, 2.4f, 11.8f, 8.4f, 0.9f),
                        LineAlpha(x, y, 6.2f, 10.2f, 9.8f, 13.4f, 0.8f)))));
        }

        private static Texture2D CreateGlyph(Func<float, float, float> alphaFunc)
        {
            Texture2D texture = new Texture2D(TextureSize, TextureSize, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            Color[] pixels = new Color[TextureSize * TextureSize];
            for (int py = 0; py < TextureSize; py++)
            {
                float y = CoordinateSize - (py + 0.5f) * CoordinateSize / TextureSize;
                for (int px = 0; px < TextureSize; px++)
                {
                    float x = (px + 0.5f) * CoordinateSize / TextureSize;
                    float alpha = Mathf.Clamp01(alphaFunc(x, y));
                    pixels[py * TextureSize + px] = new Color(1f, 1f, 1f, alpha);
                }
            }
            texture.SetPixels(pixels);
            texture.Apply();
            return texture;
        }

        private static float LineAlpha(float x, float y, float x1, float y1, float x2, float y2, float halfWidth)
        {
            float dx = x2 - x1;
            float dy = y2 - y1;
            float lengthSq = dx * dx + dy * dy;
            float t = lengthSq > 0.0001f ? Mathf.Clamp01(((x - x1) * dx + (y - y1) * dy) / lengthSq) : 0f;
            float nearestX = x1 + dx * t;
            float nearestY = y1 + dy * t;
            float distance = Mathf.Sqrt((x - nearestX) * (x - nearestX) + (y - nearestY) * (y - nearestY));
            return Mathf.Clamp01((halfWidth - distance) * 2f + 0.5f);
        }

        private static float SquareBorderAlpha(float x, float y, float cx, float cy, float halfSize, float halfWidth)
        {
            float maxAxis = Mathf.Max(Mathf.Abs(x - cx), Mathf.Abs(y - cy));
            float distance = Mathf.Abs(maxAxis - halfSize);
            return Mathf.Clamp01((halfWidth - distance) * 2f + 0.5f);
        }

        private static float CircleAlpha(float x, float y, float cx, float cy, float radius)
        {
            float dx = x - cx;
            float dy = y - cy;
            float distance = Mathf.Sqrt(dx * dx + dy * dy);
            return Mathf.Clamp01((radius - distance) * 2f + 0.5f);
        }
    }
}
