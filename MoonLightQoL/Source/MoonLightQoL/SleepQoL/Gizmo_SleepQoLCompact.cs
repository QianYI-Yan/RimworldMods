using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace MoonLightQoL.SleepQoL
{
    public sealed class Gizmo_SleepQoLCompact : Gizmo
    {
        private const float TotalSize = 75f;
        private const float CellSize = 36f;
        private const float Gap = 3f;

        private readonly Pawn pawn;

        public Gizmo_SleepQoLCompact(Pawn pawn)
        {
            this.pawn = pawn;
            Order = 180f;
        }

        public override float GetWidth(float maxWidth)
        {
            return TotalSize;
        }

        public override GizmoResult GizmoOnGUI(Vector2 topLeft, float maxWidth, GizmoRenderParms parms)
        {
            SleepQoLManager.GetGizmoState(pawn, out float maintain, out float direct, out float sleepTarget, out bool smart, out float maxRest);
            Rect total = new Rect(topLeft.x, topLeft.y, TotalSize, TotalSize);
            Rect[] cells =
            {
                new Rect(total.x, total.y, CellSize, CellSize),
                new Rect(total.x + CellSize + Gap, total.y, CellSize, CellSize),
                new Rect(total.x, total.y + CellSize + Gap, CellSize, CellSize),
                new Rect(total.x + CellSize + Gap, total.y + CellSize + Gap, CellSize, CellSize)
            };

            string[] labels =
            {
                "MLQ.SleepGizmoMaintainShort".Translate(),
                "MLQ.SleepGizmoDirectShort".Translate(),
                "MLQ.SleepGizmoSleepTargetShort".Translate(),
                "MLQ.SleepGizmoSmartShort".Translate()
            };
            string[] values =
            {
                FormatTarget(maintain),
                FormatTarget(direct),
                FormatTarget(sleepTarget),
                smart ? "MLQ.ToggleOn".Translate() : "MLQ.ToggleOff".Translate()
            };
            string[] tips =
            {
                "MLQ.SleepGizmoMaintainTip".Translate(FormatTarget(maintain), FormatTarget(maxRest)),
                "MLQ.SleepGizmoDirectTip".Translate(FormatTarget(direct), FormatTarget(maxRest)),
                "MLQ.SleepGizmoSleepTargetTip".Translate(FormatTarget(sleepTarget), FormatTarget(maxRest)),
                "MLQ.SleepGizmoSmartTip".Translate(smart ? "MLQ.ToggleOn".Translate() : "MLQ.ToggleOff".Translate())
            };
            bool[] active =
            {
                maintain > 0f,
                direct > 0f,
                sleepTarget > 0f,
                smart
            };

            bool interacted = false;
            bool anyHover = false;
            Text.Font = GameFont.Tiny;
            for (int i = 0; i < cells.Length; i++)
            {
                Rect cell = cells[i];
                bool hovered = Mouse.IsOver(cell);
                anyHover |= hovered;
                if (hovered)
                {
                    Widgets.DrawHighlight(cell);
                }
                Color oldColor = GUI.color;
                GUI.color = active[i] ? new Color(0.74f, 0.9f, 1f, 1f) : Color.white;
                GUI.DrawTexture(cell, Command.BGTex, ScaleMode.StretchToFill);
                GUI.color = oldColor;
                if (active[i])
                {
                    Widgets.DrawBoxSolid(cell, new Color(0.12f, 0.45f, 0.8f, 0.22f));
                }
                Text.Anchor = TextAnchor.UpperCenter;
                Widgets.Label(new Rect(cell.x + 1f, cell.y + 2f, cell.width - 2f, 16f), labels[i]);
                Text.Anchor = TextAnchor.LowerCenter;
                Widgets.Label(new Rect(cell.x + 1f, cell.yMax - 18f, cell.width - 2f, 16f), values[i]);
                Text.Anchor = TextAnchor.UpperLeft;
                TooltipHandler.TipRegion(cell, tips[i]);
                if (Widgets.ButtonInvisible(cell))
                {
                    if (i == 0)
                    {
                        SleepQoLManager.CycleMaintainTarget(pawn);
                    }
                    else if (i == 1)
                    {
                        SleepQoLManager.CycleDirectTarget(pawn);
                    }
                    else if (i == 2)
                    {
                        SleepQoLManager.CycleSleepTarget(pawn);
                    }
                    else
                    {
                        SleepQoLManager.ToggleSmartSchedule(pawn);
                    }
                    SoundDefOf.Tick_High.PlayOneShotOnCamera();
                    interacted = true;
                }
            }
            Text.Font = GameFont.Small;
            Text.Anchor = TextAnchor.UpperLeft;
            if (interacted)
            {
                return new GizmoResult(GizmoState.Interacted, Event.current);
            }
            if (anyHover)
            {
                return new GizmoResult(GizmoState.Mouseover, null);
            }
            return new GizmoResult(GizmoState.Clear, null);
        }

        private static string FormatTarget(float value)
        {
            if (value <= 0.004f)
            {
                return "MLQ.ToggleOff".Translate();
            }
            return Mathf.RoundToInt(value * 100f) + "%";
        }
    }
}
