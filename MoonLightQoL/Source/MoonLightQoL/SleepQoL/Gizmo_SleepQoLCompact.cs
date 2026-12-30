using System;
using System.Collections.Generic;
using MoonLightQoL.UiKit.Core;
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
            float[] currentTargets = { maintain, direct, sleepTarget, smart ? 1f : 0f };
            bool[] active =
            {
                maintain > 0f,
                direct > 0f,
                sleepTarget > 0f,
                smart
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

            UiThemeTokens tokens = UiTheme.Tokens;
            float cellRadius = Mathf.Max(0f, tokens.ButtonCornerRadiusSmall);
            bool interacted = false;
            bool anyHover = false;
            int animBase = 3000000 + (Mathf.Abs(pawn.thingIDNumber) % 2000) * 16;
            for (int i = 0; i < cells.Length; i++)
            {
                Rect cell = cells[i];
                bool hovered = Mouse.IsOver(cell);
                anyHover |= hovered;
                float hover = UiAnim.State(animBase + i * 3, hovered, 22f);
                float activeT = UiAnim.State(animBase + i * 3 + 1, active[i], 18f);
                float pressed = UiAnim.State(animBase + i * 3 + 2, hovered && Input.GetMouseButton(0), 32f);
                Color fill = Color.Lerp(tokens.ControlFill, tokens.SecondaryContainer, activeT);
                Color border = Color.Lerp(tokens.OutlineVariant, tokens.Primary, activeT);
                UiWidgets.DrawRoundedRectOutline(cell, border, cellRadius, 1f, fill);
                float stateStrength = Mathf.Max(hover, pressed);
                if (stateStrength > 0.005f)
                {
                    Color stateFill = Color.Lerp(tokens.HoverStateLayer, tokens.PressedStateLayer, pressed);
                    stateFill.a *= stateStrength;
                    UiWidgets.DrawRoundedRect(cell.ContractedBy(1f), stateFill, Mathf.Max(0f, cellRadius - 1f));
                }
                Color textColor = Color.Lerp(tokens.OnSurfaceVariant, tokens.OnSecondaryContainer, activeT);
                Color valueColor = Color.Lerp(tokens.OnSurfaceVariant, tokens.Primary, activeT);
                UiText.DrawLabel(
                    new Rect(cell.x + 1f, cell.y + 2f, cell.width - 2f, 16f),
                    labels[i],
                    textColor,
                    TextAnchor.UpperCenter,
                    GameFont.Tiny);
                UiText.DrawLabel(
                    new Rect(cell.x + 1f, cell.yMax - 18f, cell.width - 2f, 16f),
                    values[i],
                    valueColor,
                    TextAnchor.LowerCenter,
                    GameFont.Tiny);
                UiTooltip.RegisterOverlay(cell, tips[i]);

                bool rightClicked = Event.current != null
                    && Event.current.type == EventType.MouseDown
                    && Event.current.button == 1
                    && hovered;
                if (rightClicked)
                {
                    if (i == 0)
                    {
                        SleepQoLManager.ClearMaintainTarget(pawn);
                    }
                    else if (i == 1)
                    {
                        SleepQoLManager.ClearDirectTarget(pawn);
                    }
                    else if (i == 2)
                    {
                        SleepQoLManager.ClearSleepTarget(pawn);
                    }
                    else
                    {
                        SleepQoLManager.ToggleSmartSchedule(pawn);
                    }
                    SoundDefOf.Tick_High.PlayOneShotOnCamera();
                    Event.current.Use();
                    interacted = true;
                    continue;
                }
                if (Widgets.ButtonInvisible(cell))
                {
                    if (i == 3)
                    {
                        SleepQoLManager.ToggleSmartSchedule(pawn);
                    }
                    else
                    {
                        OpenTargetMenu(i, currentTargets[i]);
                    }
                    SoundDefOf.Tick_High.PlayOneShotOnCamera();
                    interacted = true;
                }
            }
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

        private void OpenTargetMenu(int cellIndex, float current)
        {
            if (Find.WindowStack == null)
            {
                return;
            }
            List<float> options = SleepQoLManager.GetTargetOptions(pawn);
            List<UiMenuItem> menuItems = new List<UiMenuItem>(options.Count);
            for (int i = 0; i < options.Count; i++)
            {
                float option = options[i];
                menuItems.Add(new UiMenuItem
                {
                    Label = FormatMenuOption(option),
                    Selected = Mathf.Abs(option - current) < 0.001f,
                    OnSelected = () =>
                    {
                        if (cellIndex == 0)
                        {
                            SleepQoLManager.SetMaintainTarget(pawn, option);
                        }
                        else if (cellIndex == 1)
                        {
                            SleepQoLManager.SetDirectTarget(pawn, option);
                        }
                        else
                        {
                            SleepQoLManager.SetSleepTarget(pawn, option);
                        }
                    }
                });
            }
            Find.WindowStack.Add(new UiMenuWindow(menuItems, Verse.UI.MousePositionOnUIInverted, 184f));
        }

        private static string FormatTarget(float value)
        {
            if (float.IsPositiveInfinity(value))
            {
                return "∞";
            }
            if (float.IsNaN(value) || !float.IsFinite(value) || value <= 0.004f)
            {
                return "MLQ.ToggleOff".Translate();
            }
            double percent = value * 100.0;
            if (percent >= 999999.0)
            {
                return "∞";
            }
            return Mathf.RoundToInt((float)percent) + "%";
        }

        private static string FormatMenuOption(float value)
        {
            return FormatTarget(value);
        }
    }
}
