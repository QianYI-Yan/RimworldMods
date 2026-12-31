using System.Collections.Generic;
using UnityEngine;

namespace MoonLightQoL.UiKit.Core
{
    /// <summary>流式布局条目：按列宽预先量好的高度，或占整行的条目。</summary>
    public struct UiFlowItem
    {
        public float Height;
        public bool FullWidth;

        public UiFlowItem(float height, bool fullWidth = false)
        {
            Height = height;
            FullWidth = fullWidth;
        }
    }

    /// <summary>换行流式条目（如 Policy chip）：自然宽度与固定高度。</summary>
    public struct UiWrapItem
    {
        public float Width;
        public float Height;

        public UiWrapItem(float width, float height)
        {
            Width = width;
            Height = height;
        }
    }

    /// <summary>
    /// 通用推容布局引擎（零业务依赖）：
    /// - 提供整行 / 等列 / 加权列 / 全宽流式网格与换行流式布局（整数像素对齐）；
    /// - 拓扑变化（列数、断点突变宽度）时用 UiAnim 平滑插值，普通连续宽度变化时即时贴合；
    /// - 过渡期返回 TargetRect（稳定最终宽度，供文本截断与内容排版）与 DrawRect（动画外框），
    ///   调用方用 NeedsClip / BeginClip / EndClip 把内容裁切到动画外框内，避免逐帧重排闪烁与亚像素抖动。
    /// </summary>
    public sealed class UiFlowLayout
    {
        public const float AbruptWidthThreshold = 64f;

        private readonly int morphAnimId;
        private readonly float morphSpeed;
        private readonly List<Rect> targetRects = new List<Rect>();
        private readonly List<Rect> drawRects = new List<Rect>();
        private readonly List<Rect> fromRects = new List<Rect>();
        private int lastTopology = int.MinValue;
        private int lastItemCount = -1;
        private float lastContentWidth = -1f;
        private bool transitioning;
        private float transitionT = 1f;

        public UiFlowLayout(int morphAnimId, float morphSpeed = 15f)
        {
            this.morphAnimId = morphAnimId;
            this.morphSpeed = Mathf.Max(1f, morphSpeed);
        }

        public int Count => targetRects.Count;
        public int Columns { get; private set; }
        public float TargetContentWidth { get; private set; }
        public float TargetTotalHeight { get; private set; }
        public float DrawTotalHeight { get; private set; }
        public float EffectiveHeight => Mathf.Max(TargetTotalHeight, DrawTotalHeight);
        public bool IsTransitioning => transitioning;
        public float TransitionT => transitionT;

        public Rect TargetRect(int index)
        {
            return index >= 0 && index < targetRects.Count ? targetRects[index] : Rect.zero;
        }

        public Rect DrawRect(int index)
        {
            return index >= 0 && index < drawRects.Count ? drawRects[index] : Rect.zero;
        }

        public void Reset()
        {
            targetRects.Clear();
            drawRects.Clear();
            fromRects.Clear();
            lastTopology = int.MinValue;
            lastItemCount = -1;
            lastContentWidth = -1f;
            transitioning = false;
            transitionT = 1f;
            Columns = 0;
            TargetContentWidth = 0f;
            TargetTotalHeight = 0f;
            DrawTotalHeight = 0f;
            UiAnim.ResetState(morphAnimId);
        }

        public void Update(float contentWidth, int columns, IList<UiFlowItem> items, float gap, float[] columnWeights = null)
        {
            ArrangeFlow(contentWidth, columns, gap, items, targetRects, out float totalHeight, columnWeights);
            ApplyTargets(columns, contentWidth, totalHeight, detectAbruptWidth: true);
        }

        public static int ComputeResponsiveColumns(float width, float minColumnWidth, float gap, int minColumns = 1, int maxColumns = 6)
        {
            float safeMin = Mathf.Max(60f, minColumnWidth);
            float safeGap = Mathf.Max(0f, gap);
            int cols = Mathf.FloorToInt((Mathf.Max(0f, width) + safeGap) / (safeMin + safeGap));
            return Mathf.Clamp(cols, Mathf.Max(1, minColumns), Mathf.Max(1, maxColumns));
        }

        public void UpdateTargets(int topologyKey, float contentWidth, IList<Rect> targets, float totalHeight)
        {
            targetRects.Clear();
            int count = targets?.Count ?? 0;
            float maxBottom = 0f;
            for (int i = 0; i < count; i++)
            {
                Rect snapped = UiDrawPrimitives.SnapRect(targets[i]);
                targetRects.Add(snapped);
                maxBottom = Mathf.Max(maxBottom, snapped.yMax);
            }
            ApplyTargets(topologyKey, contentWidth, Mathf.Max(totalHeight, maxBottom), detectAbruptWidth: true);
        }

        private void ApplyTargets(int topologyKey, float contentWidth, float totalHeight, bool detectAbruptWidth)
        {
            int count = targetRects.Count;
            bool countChanged = count != lastItemCount;
            bool topologyChanged = topologyKey != lastTopology;
            bool abruptWidthJump = detectAbruptWidth
                && lastContentWidth >= 0f
                && Mathf.Abs(contentWidth - lastContentWidth) >= AbruptWidthThreshold;
            if (lastItemCount < 0 || countChanged || !UiAnim.Enabled)
            {
                CopyRects(targetRects, drawRects);
                transitioning = false;
                transitionT = 1f;
                UiAnim.ResetState(morphAnimId);
            }
            else if (topologyChanged || (abruptWidthJump && !transitioning))
            {
                fromRects.Clear();
                fromRects.AddRange(drawRects);
                transitioning = true;
                transitionT = 0f;
                UiAnim.SetFloat(morphAnimId, 0f);
            }

            if (transitioning)
            {
                transitionT = Mathf.Clamp01(UiAnim.Float(morphAnimId, 1f, morphSpeed));
                if (!UiAnim.Enabled || transitionT >= 0.999f)
                {
                    CopyRects(targetRects, drawRects);
                    transitioning = false;
                    transitionT = 1f;
                }
                else
                {
                    float eased = UiAnim.EaseOutCubic(transitionT);
                    for (int i = 0; i < count; i++)
                    {
                        Rect from = i < fromRects.Count ? fromRects[i] : targetRects[i];
                        drawRects[i] = UiDrawPrimitives.SnapRect(LerpRect(from, targetRects[i], eased));
                    }
                }
            }
            else
            {
                CopyRects(targetRects, drawRects);
            }

            lastTopology = topologyKey;
            lastItemCount = count;
            lastContentWidth = contentWidth;
            Columns = topologyKey;
            TargetContentWidth = Mathf.Round(contentWidth);
            TargetTotalHeight = totalHeight;
            float drawMax = 0f;
            for (int i = 0; i < drawRects.Count; i++)
            {
                drawMax = Mathf.Max(drawMax, drawRects[i].yMax);
            }
            DrawTotalHeight = drawMax;
        }

        private static void CopyRects(List<Rect> source, List<Rect> destination)
        {
            destination.Clear();
            for (int i = 0; i < source.Count; i++)
            {
                destination.Add(source[i]);
            }
        }

        private static Rect LerpRect(Rect from, Rect to, float t)
        {
            return new Rect(
                Mathf.Lerp(from.x, to.x, t),
                Mathf.Lerp(from.y, to.y, t),
                Mathf.Lerp(from.width, to.width, t),
                Mathf.Lerp(from.height, to.height, t));
        }

        /// <summary>按列权重计算每列像素对齐宽度与起点 X。</summary>
        public static void ComputeColumns(float contentWidth, int columns, float gap, float[] columnWeights, float[] outX, float[] outWidths)
        {
            columns = Mathf.Max(1, columns);
            float available = Mathf.Max(1f, contentWidth - gap * (columns - 1));
            float weightSum = 0f;
            for (int k = 0; k < columns; k++)
            {
                float weight = columnWeights != null && k < columnWeights.Length && columnWeights[k] > 0f
                    ? columnWeights[k]
                    : 1f;
                weightSum += weight;
            }
            if (weightSum <= 0.0001f)
            {
                weightSum = columns;
            }
            float cursor = 0f;
            for (int k = 0; k < columns; k++)
            {
                float weight = columnWeights != null && k < columnWeights.Length && columnWeights[k] > 0f
                    ? columnWeights[k]
                    : 1f;
                float width = available * (weight / weightSum);
                if (outX != null && k < outX.Length)
                {
                    outX[k] = Mathf.Round(cursor);
                }
                if (outWidths != null && k < outWidths.Length)
                {
                    outWidths[k] = Mathf.Max(1f, Mathf.Round(width));
                }
                cursor += width + gap;
            }
        }

        /// <summary>
        /// 计算流式网格目标矩形：普通条目从左到右填满 columns 列，行高取该行最高条目；
        /// FullWidth 条目独占整行并强制换行。所有坐标与尺寸取整对齐像素。
        /// </summary>
        public static void ArrangeFlow(
            float contentWidth,
            int columns,
            float gap,
            IList<UiFlowItem> items,
            List<Rect> result,
            out float totalHeight,
            float[] columnWeights = null)
        {
            result.Clear();
            columns = Mathf.Max(1, columns);
            contentWidth = Mathf.Max(1f, contentWidth);
            gap = Mathf.Max(0f, gap);
            if (items == null || items.Count == 0)
            {
                totalHeight = 0f;
                return;
            }

            float[] slotX = new float[columns];
            float[] slotWidths = new float[columns];
            ComputeColumns(contentWidth, columns, gap, columnWeights, slotX, slotWidths);
            float fullWidth = Mathf.Max(1f, Mathf.Round(contentWidth));

            float rowTop = 0f;
            float rowHeight = 0f;
            int rowStartIndex = -1;
            int slot = 0;

            void FlushRow()
            {
                if (rowStartIndex < 0)
                {
                    slot = 0;
                    rowHeight = 0f;
                    return;
                }
                for (int j = rowStartIndex; j < result.Count; j++)
                {
                    Rect r = result[j];
                    result[j] = new Rect(r.x, Mathf.Round(rowTop), r.width, Mathf.Max(1f, Mathf.Round(rowHeight)));
                }
                rowTop += Mathf.Max(1f, Mathf.Round(rowHeight)) + gap;
                rowStartIndex = -1;
                rowHeight = 0f;
                slot = 0;
            }

            for (int i = 0; i < items.Count; i++)
            {
                UiFlowItem item = items[i];
                float height = Mathf.Max(1f, Mathf.Round(item.Height));
                if (item.FullWidth)
                {
                    FlushRow();
                    result.Add(new Rect(0f, Mathf.Round(rowTop), fullWidth, height));
                    rowTop += height + gap;
                    continue;
                }
                if (slot == 0)
                {
                    rowStartIndex = result.Count;
                }
                result.Add(new Rect(slotX[slot], Mathf.Round(rowTop), slotWidths[slot], height));
                rowHeight = Mathf.Max(rowHeight, height);
                slot++;
                if (slot >= columns)
                {
                    FlushRow();
                }
            }
            FlushRow();
            totalHeight = result.Count > 0 ? Mathf.Max(0f, rowTop - gap) : 0f;
        }

        /// <summary>
        /// 按列高均衡的流式卡片排布：普通条目按“使最高列尽量矮”分配到各列（保留条目在列内原顺序），
        /// 全宽条目独占整行；配合 UpdateTargets 获得与网格相同的平滑推容动画。
        /// </summary>
        public void UpdateBalanced(float contentWidth, int columns, IList<UiFlowItem> items, float gap, float[] columnWeights = null)
        {
            ArrangeBalancedColumns(contentWidth, columns, gap, items, targetRects, out float totalHeight, columnWeights);
            ApplyTargets(Mathf.Max(1, columns), contentWidth, totalHeight, detectAbruptWidth: true);
        }

        public static void ArrangeBalancedColumns(
            float contentWidth,
            int columns,
            float gap,
            IList<UiFlowItem> items,
            List<Rect> result,
            out float totalHeight,
            float[] columnWeights = null)
        {
            result.Clear();
            columns = Mathf.Max(1, columns);
            contentWidth = Mathf.Max(1f, contentWidth);
            gap = Mathf.Max(0f, gap);
            if (items == null || items.Count == 0)
            {
                totalHeight = 0f;
                return;
            }
            if (columns == 1)
            {
                float y = 0f;
                for (int i = 0; i < items.Count; i++)
                {
                    float height = Mathf.Max(1f, Mathf.Round(items[i].Height));
                    result.Add(new Rect(0f, Mathf.Round(y), Mathf.Round(contentWidth), height));
                    y += height + gap;
                }
                totalHeight = Mathf.Max(0f, y - gap);
                return;
            }

            bool hasFullWidth = false;
            for (int i = 0; i < items.Count; i++)
            {
                if (items[i].FullWidth)
                {
                    hasFullWidth = true;
                    break;
                }
            }
            if (hasFullWidth)
            {
                ArrangeFlow(contentWidth, columns, gap, items, result, out totalHeight, columnWeights);
                return;
            }

            float[] slotX = new float[columns];
            float[] slotWidths = new float[columns];
            ComputeColumns(contentWidth, columns, gap, columnWeights, slotX, slotWidths);
            int count = items.Count;
            int[] assignment = new int[count];
            float[] heights = new float[count];
            for (int i = 0; i < count; i++)
            {
                heights[i] = Mathf.Max(1f, Mathf.Round(items[i].Height));
            }

            if (columns == 2 && count <= 12)
            {
                float bestMax = float.MaxValue;
                float bestBalance = float.MaxValue;
                int bestMask = -1;
                int limit = 1 << count;
                for (int mask = 1; mask < limit - 1; mask++)
                {
                    float left = 0f;
                    float right = 0f;
                    int leftCount = 0;
                    int rightCount = 0;
                    for (int i = 0; i < count; i++)
                    {
                        if ((mask & (1 << i)) != 0)
                        {
                            right += heights[i] + (rightCount > 0 ? gap : 0f);
                            rightCount++;
                        }
                        else
                        {
                            left += heights[i] + (leftCount > 0 ? gap : 0f);
                            leftCount++;
                        }
                    }
                    float max = Mathf.Max(left, right);
                    float balance = Mathf.Abs(left - right);
                    if (max < bestMax - 0.01f || (Mathf.Abs(max - bestMax) <= 0.01f && balance < bestBalance))
                    {
                        bestMax = max;
                        bestBalance = balance;
                        bestMask = mask;
                    }
                }
                if (bestMask < 0)
                {
                    bestMask = 0;
                }
                for (int i = 0; i < count; i++)
                {
                    assignment[i] = (bestMask & (1 << i)) != 0 ? 1 : 0;
                }
            }
            else
            {
                float[] colHeights = new float[columns];
                int[] colCounts = new int[columns];
                for (int i = 0; i < count; i++)
                {
                    int bestCol = 0;
                    float bestHeight = colHeights[0] + (colCounts[0] > 0 ? gap : 0f) + heights[i];
                    for (int c = 1; c < columns; c++)
                    {
                        float candidate = colHeights[c] + (colCounts[c] > 0 ? gap : 0f) + heights[i];
                        if (candidate < bestHeight - 0.01f)
                        {
                            bestHeight = candidate;
                            bestCol = c;
                        }
                    }
                    assignment[i] = bestCol;
                    colHeights[bestCol] = bestHeight;
                    colCounts[bestCol]++;
                }
            }

            float[] nextY = new float[columns];
            result.Capacity = Mathf.Max(result.Capacity, count);
            for (int i = 0; i < count; i++)
            {
                result.Add(Rect.zero);
            }
            for (int i = 0; i < count; i++)
            {
                int col = Mathf.Clamp(assignment[i], 0, columns - 1);
                float height = heights[i];
                result[i] = new Rect(
                    Mathf.Round(slotX[col]),
                    Mathf.Round(nextY[col]),
                    Mathf.Max(1f, slotWidths[col]),
                    height);
                nextY[col] += height + gap;
            }
            float maxHeight = 0f;
            for (int c = 0; c < columns; c++)
            {
                float colBottom = nextY[c] > 0f ? nextY[c] - gap : 0f;
                maxHeight = Mathf.Max(maxHeight, colBottom);
            }
            totalHeight = maxHeight;
        }

        /// <summary>换行流式布局（宽度不足自动换行）：用于标签芯片等宽度不一的小块。</summary>
        public static void ArrangeWrap(
            float maxWidth,
            float gapX,
            float gapY,
            IList<UiWrapItem> items,
            List<Rect> result,
            out float totalHeight)
        {
            result.Clear();
            maxWidth = Mathf.Max(1f, Mathf.Round(maxWidth));
            if (items == null || items.Count == 0)
            {
                totalHeight = 0f;
                return;
            }
            float x = 0f;
            float y = 0f;
            float rowHeight = 0f;
            for (int i = 0; i < items.Count; i++)
            {
                UiWrapItem item = items[i];
                float width = Mathf.Clamp(Mathf.Round(item.Width), 1f, maxWidth);
                float height = Mathf.Max(1f, Mathf.Round(item.Height));
                if (x > 0.5f && x + width > maxWidth + 0.01f)
                {
                    x = 0f;
                    y += rowHeight + gapY;
                    rowHeight = 0f;
                }
                result.Add(new Rect(Mathf.Round(x), Mathf.Round(y), width, height));
                x += width + gapX;
                rowHeight = Mathf.Max(rowHeight, height);
            }
            totalHeight = result.Count > 0 ? y + rowHeight : 0f;
        }

        /// <summary>动画外框与目标内容尺寸不一致时，需要按外框裁切内容。</summary>
        public static bool NeedsClip(Rect drawRect, Rect targetRect)
        {
            return Mathf.Abs(drawRect.x - targetRect.x) > 0.5f
                || Mathf.Abs(drawRect.y - targetRect.y) > 0.5f
                || Mathf.Abs(drawRect.width - targetRect.width) > 0.5f
                || Mathf.Abs(drawRect.height - targetRect.height) > 0.5f;
        }

        public static Rect LocalContentRect(Rect targetRect)
        {
            return new Rect(0f, 0f, Mathf.Max(1f, targetRect.width), Mathf.Max(1f, targetRect.height));
        }
    }
}
