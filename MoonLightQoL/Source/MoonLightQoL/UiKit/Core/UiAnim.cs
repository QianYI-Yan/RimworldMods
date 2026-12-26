using System;
using System.Collections.Generic;
using UnityEngine;

namespace MoonLightQoL.UiKit.Core
{
    [Flags]
    internal enum ResizeEdges
    {
        None = 0,
        Left = 1,
        Right = 2,
        Top = 4,
        Bottom = 8
    }

    internal static class UiAnim
    {
        private static readonly Dictionary<int, float> stateCache = new Dictionary<int, float>();

        public static float Dt => Mathf.Min(Time.unscaledDeltaTime, 0.05f);

        public static bool IsRepaint => Event.current != null && Event.current.type == EventType.Repaint;

        public static float Toward(float current, float target, float speed, float dt)
        {
            if (Mathf.Abs(target - current) < 0.0005f)
            {
                return target;
            }
            float factor = 1f - Mathf.Exp(-Mathf.Max(0.01f, speed) * Mathf.Max(0f, dt));
            return Mathf.Lerp(current, target, factor);
        }

        public static float Toward01(float current, float target, float speed, float dt)
        {
            return Mathf.Clamp01(Toward(current, target, speed, dt));
        }

        /// <summary>按 id 维护 0~1 过渡状态（hover / 选中 / 展开等），仅在 Repaint 帧推进。</summary>
        public static float State(int id, bool on, float speed = 18f)
        {
            if (!stateCache.TryGetValue(id, out float value))
            {
                value = on ? 1f : 0f;
            }
            if (IsRepaint)
            {
                value = Toward01(value, on ? 1f : 0f, speed, Dt);
                stateCache[id] = value;
            }
            return value;
        }

        public static void ResetState(int id)
        {
            stateCache.Remove(id);
        }

        public static void ResetAll()
        {
            stateCache.Clear();
        }

        public static Color TowardColor(Color current, Color target, float speed, float dt)
        {
            if (Mathf.Abs(current.r - target.r) < 0.0005f
                && Mathf.Abs(current.g - target.g) < 0.0005f
                && Mathf.Abs(current.b - target.b) < 0.0005f
                && Mathf.Abs(current.a - target.a) < 0.0005f)
            {
                return target;
            }
            float factor = 1f - Mathf.Exp(-Mathf.Max(0.01f, speed) * Mathf.Max(0f, dt));
            return Color.Lerp(current, target, factor);
        }

        public static float EaseOutCubic(float t)
        {
            t = Mathf.Clamp01(t);
            float inv = 1f - t;
            return 1f - inv * inv * inv;
        }

        public static float SmoothStep(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * (3f - 2f * t);
        }

        public static Color WithAlphaMul(Color color, float alpha)
        {
            color.a *= Mathf.Clamp01(alpha);
            return color;
        }
    }
}
