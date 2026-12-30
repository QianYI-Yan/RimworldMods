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

    /// <summary>
    /// 通用、零业务依赖的 UI 动画引擎：统一托管 float / color / rect 状态，
    /// 全部基于 Time.unscaledDeltaTime（游戏暂停时同样流畅），仅在 Repaint 帧推进。
    /// </summary>
    internal static class UiAnim
    {
        private const int PruneIntervalFrames = 600;
        private const int MaxIdleFrames = 3600;

        private struct FloatTrack
        {
            public float Value;
            public int LastFrame;
            public int LastAdvanceFrame;
        }

        private struct ColorTrack
        {
            public UnityEngine.Color Value;
            public int LastFrame;
            public int LastAdvanceFrame;
        }

        private struct RectTrack
        {
            public UnityEngine.Rect Value;
            public int LastFrame;
            public int LastAdvanceFrame;
        }

        private static readonly Dictionary<int, FloatTrack> floatTracks = new Dictionary<int, FloatTrack>();
        private static readonly Dictionary<int, ColorTrack> colorTracks = new Dictionary<int, ColorTrack>();
        private static readonly Dictionary<int, RectTrack> rectTracks = new Dictionary<int, RectTrack>();
        private static float speedScale = 1f;
        private static int lastPruneFrame;

        public static bool Enabled { get; set; } = true;

        public static float SpeedScale
        {
            get => speedScale;
            set => speedScale = Mathf.Clamp(value, 0.25f, 3f);
        }

        public static float Dt => Mathf.Min(Time.unscaledDeltaTime, 0.05f);

        public static bool IsRepaint => Event.current != null && Event.current.type == EventType.Repaint;

        private static bool ShouldAdvanceThisEvent =>
            Event.current != null && (Event.current.type == EventType.Layout || Event.current.type == EventType.Repaint);

        /// <summary>每帧调用一次：按 Time.frameCount 幂等清理长期未访问的动画状态（不依赖主面板打开）。</summary>
        public static void BeginFrame()
        {
            MaybePrune();
        }

        private static void MaybePrune()
        {
            int frame = Time.frameCount;
            if (frame - lastPruneFrame < PruneIntervalFrames)
            {
                return;
            }
            lastPruneFrame = frame;
            PruneStaleTracks(frame);
        }

        private static void PruneStaleTracks(int frame)
        {
            List<int> stale = null;
            foreach (KeyValuePair<int, FloatTrack> pair in floatTracks)
            {
                if (frame - pair.Value.LastFrame > MaxIdleFrames)
                {
                    if (stale == null)
                    {
                        stale = new List<int>();
                    }
                    stale.Add(pair.Key);
                }
            }
            if (stale != null)
            {
                for (int i = 0; i < stale.Count; i++)
                {
                    floatTracks.Remove(stale[i]);
                }
            }

            stale = null;
            foreach (KeyValuePair<int, ColorTrack> pair in colorTracks)
            {
                if (frame - pair.Value.LastFrame > MaxIdleFrames)
                {
                    if (stale == null)
                    {
                        stale = new List<int>();
                    }
                    stale.Add(pair.Key);
                }
            }
            if (stale != null)
            {
                for (int i = 0; i < stale.Count; i++)
                {
                    colorTracks.Remove(stale[i]);
                }
            }

            stale = null;
            foreach (KeyValuePair<int, RectTrack> pair in rectTracks)
            {
                if (frame - pair.Value.LastFrame > MaxIdleFrames)
                {
                    if (stale == null)
                    {
                        stale = new List<int>();
                    }
                    stale.Add(pair.Key);
                }
            }
            if (stale != null)
            {
                for (int i = 0; i < stale.Count; i++)
                {
                    rectTracks.Remove(stale[i]);
                }
            }
        }

        private static float EffectiveSpeed(float speed)
        {
            return Mathf.Max(0.01f, speed * speedScale);
        }

        public static float Toward(float current, float target, float speed, float dt)
        {
            if (!Enabled)
            {
                return target;
            }
            if (Mathf.Abs(target - current) < 0.0005f)
            {
                return target;
            }
            float factor = 1f - Mathf.Exp(-EffectiveSpeed(speed) * Mathf.Max(0f, dt));
            return Mathf.Lerp(current, target, factor);
        }

        public static float Toward01(float current, float target, float speed, float dt)
        {
            return Mathf.Clamp01(Toward(current, target, speed, dt));
        }

        public static UnityEngine.Color TowardColor(UnityEngine.Color current, UnityEngine.Color target, float speed, float dt)
        {
            if (!Enabled)
            {
                return target;
            }
            if (Approximately(current, target))
            {
                return target;
            }
            float factor = 1f - Mathf.Exp(-EffectiveSpeed(speed) * Mathf.Max(0f, dt));
            return UnityEngine.Color.Lerp(current, target, factor);
        }

        private static bool Approximately(UnityEngine.Color a, UnityEngine.Color b)
        {
            return Mathf.Abs(a.r - b.r) < 0.0005f
                && Mathf.Abs(a.g - b.g) < 0.0005f
                && Mathf.Abs(a.b - b.b) < 0.0005f
                && Mathf.Abs(a.a - b.a) < 0.0005f;
        }

        /// <summary>0~1 过渡状态（hover / 选中 / 展开等）。首次访问吸附目标，仅在 Repaint 帧推进。</summary>
        public static float State(int id, bool on, float speed = 18f)
        {
            return StepFloat(id, on ? 1f : 0f, speed, clamp01: true);
        }

        /// <summary>State 的布尔语义别名。</summary>
        public static float Bool(int id, bool on, float speed = 18f)
        {
            return State(id, on, speed);
        }

        public static float Float(int id, float target, float speed = 18f)
        {
            return StepFloat(id, target, speed, clamp01: false);
        }

        /// <summary>直接写入托管 float 状态（用于触发从指定值开始的过渡）。</summary>
        public static void SetFloat(int id, float value)
        {
            MaybePrune();
            int frame = Time.frameCount;
            floatTracks[id] = new FloatTrack
            {
                Value = value,
                LastFrame = frame,
                LastAdvanceFrame = frame
            };
        }

        /// <summary>直接写入托管 Rect 状态（布局吸附 / 过渡起点）。</summary>
        public static void SetRect(int id, UnityEngine.Rect value)
        {
            MaybePrune();
            int frame = Time.frameCount;
            rectTracks[id] = new RectTrack
            {
                Value = value,
                LastFrame = frame,
                LastAdvanceFrame = frame
            };
        }

        private static float StepFloat(int id, float target, float speed, bool clamp01)
        {
            MaybePrune();
            int frame = Time.frameCount;
            bool exists = floatTracks.TryGetValue(id, out FloatTrack track);
            if (!exists)
            {
                track = new FloatTrack
                {
                    Value = clamp01 ? Mathf.Clamp01(target) : target,
                    LastFrame = frame,
                    LastAdvanceFrame = frame
                };
            }
            if (!Enabled)
            {
                track.Value = clamp01 ? Mathf.Clamp01(target) : target;
            }
            else if (ShouldAdvanceThisEvent && track.LastAdvanceFrame != frame)
            {
                track.LastAdvanceFrame = frame;
                track.Value = Toward(track.Value, target, speed, Dt);
                if (clamp01)
                {
                    track.Value = Mathf.Clamp01(track.Value);
                }
                if (Mathf.Abs(track.Value - target) < 0.0005f)
                {
                    track.Value = target;
                }
            }
            track.LastFrame = frame;
            floatTracks[id] = track;
            return clamp01 ? Mathf.Clamp01(track.Value) : track.Value;
        }

        public static UnityEngine.Color Color(int id, UnityEngine.Color target, float speed = 18f)
        {
            MaybePrune();
            int frame = Time.frameCount;
            bool exists = colorTracks.TryGetValue(id, out ColorTrack track);
            if (!exists)
            {
                track = new ColorTrack
                {
                    Value = target,
                    LastFrame = frame,
                    LastAdvanceFrame = frame
                };
            }
            if (!Enabled)
            {
                track.Value = target;
            }
            else if (ShouldAdvanceThisEvent && track.LastAdvanceFrame != frame)
            {
                track.LastAdvanceFrame = frame;
                track.Value = TowardColor(track.Value, target, speed, Dt);
                if (Approximately(track.Value, target))
                {
                    track.Value = target;
                }
            }
            track.LastFrame = frame;
            colorTracks[id] = track;
            return track.Value;
        }

        public static UnityEngine.Rect Rect(int id, UnityEngine.Rect target, float speed = 14f)
        {
            MaybePrune();
            int frame = Time.frameCount;
            bool exists = rectTracks.TryGetValue(id, out RectTrack track);
            if (!exists)
            {
                track = new RectTrack
                {
                    Value = target,
                    LastFrame = frame,
                    LastAdvanceFrame = frame
                };
            }
            if (!Enabled)
            {
                track.Value = target;
            }
            else if (ShouldAdvanceThisEvent && track.LastAdvanceFrame != frame)
            {
                track.LastAdvanceFrame = frame;
                float dt = Dt;
                UnityEngine.Rect current = track.Value;
                track.Value = new UnityEngine.Rect(
                    Toward(current.x, target.x, speed, dt),
                    Toward(current.y, target.y, speed, dt),
                    Toward(current.width, target.width, speed, dt),
                    Toward(current.height, target.height, speed, dt));
                if (Mathf.Abs(track.Value.x - target.x) < 0.0005f
                    && Mathf.Abs(track.Value.y - target.y) < 0.0005f
                    && Mathf.Abs(track.Value.width - target.width) < 0.0005f
                    && Mathf.Abs(track.Value.height - target.height) < 0.0005f)
                {
                    track.Value = target;
                }
            }
            track.LastFrame = frame;
            rectTracks[id] = track;
            return track.Value;
        }

        /// <summary>淡入 / 淡出进度（0~1），供透明度与微位移过渡使用。</summary>
        public static float Reveal(int id, bool visible, float speedIn = 16f, float speedOut = 24f)
        {
            return StepFloat(id, visible ? 1f : 0f, visible ? speedIn : speedOut, clamp01: true);
        }

        /// <summary>平滑阻尼滚动位置：首次访问吸附目标；手动拖拽时由调用方重置状态实现零延迟直跟。</summary>
        public static float SmoothScroll(int id, float currentY, float targetY, float speed = 16f)
        {
            return StepFloat(id, targetY, speed, clamp01: false);
        }

        public static void ResetState(int id)
        {
            floatTracks.Remove(id);
            colorTracks.Remove(id);
            rectTracks.Remove(id);
        }

        public static void ResetAll()
        {
            floatTracks.Clear();
            colorTracks.Clear();
            rectTracks.Clear();
            lastPruneFrame = Time.frameCount;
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
