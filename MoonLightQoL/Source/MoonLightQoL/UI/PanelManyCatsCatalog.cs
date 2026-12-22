using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using MoonLightQoL.ManyCats;
using MoonLightQoL.Theme;
using RimWorld;
using UnityEngine;
using Verse;

namespace MoonLightQoL.UI
{
    public partial class MoonLightQoLPanel
    {
        private enum ManyCatsRowKind
        {
            Header,
            Info,
            Bool,
            IntSlider,
            FloatSlider,
            KeyCycle,
            ScopeToggle,
            SkillCap,
            Button,
            ColorList,
            EnumCycle,
            AutoTextField
        }

        private sealed class ManyCatsRow
        {
            public ManyCatsRowKind Kind;
            public string Member;
            public string LabelKey;
            public string TooltipKey;
            public string ExtraTooltipKey;
            public string FallbackLabel;
            public bool Maintenance;
            public bool Indent;
            public bool AutoDiscovered;
            public Type FieldType;
            public object[] EnumValues;
            public int AutoFieldId;
            public float Min;
            public float Max;
            public float Step;
            public string[] OptionLabelKeys;
            public string ActionName;
            public string ValueSuffix;
            public bool HasResetButton;
            public string ResetLabelKey;
        }


        private static string DefaultMainLabelKey(string member)
        {
            switch (member)
            {
                case "enableAutoDestroyGearOnLethalHarvestAndHumanButchery":
                    return "MCT_Settings_EnableAutoDestroyGearOnButcheryAndLethalHarvest";
                case "enableAutoRebuildUntilTargetQuality":
                    return "MCT_Settings_EnableAutoRebuildTargetQuality";
                case "enableEmergencyLockdown":
                    return "MCT_Emergency_SettingsLabel";
                case "enableBuildMaterialStatPreview":
                    return "MCTBL_Preview";
                case "showBuildingMaterialHitPoints":
                    return "MCTBL_PreviewHP";
                case "showFloorMaterialBeauty":
                    return "MCTBL_PreviewBeauty";
                case "enableExplosionProofBridges":
                    return "MCTBL_Bridges";
                case "enableAutomaticChunkHauling":
                    return "MCTBL_ChunkHaul";
                case "autoHaulNaturalChunks":
                    return "MCTBL_HaulNatural";
                case "autoHaulSteelSlag":
                    return "MCTBL_HaulSlag";
                default:
                    return "MCT_Settings_" + char.ToUpperInvariant(member[0]) + member.Substring(1);
            }
        }

        private static List<ManyCatsRow> GetManyCatsRows(int tab)
        {
            if (manyCatsRowsByTab == null)
            {
                manyCatsRowsByTab = new List<ManyCatsRow>[4];
                for (int i = 0; i < manyCatsRowsByTab.Length; i++)
                {
                    manyCatsRowsByTab[i] = BuildManyCatsRows(i);
                }
                AppendAutoDiscoveredRows(manyCatsRowsByTab);
            }
            return manyCatsRowsByTab[Mathf.Clamp(tab, 0, manyCatsRowsByTab.Length - 1)];
        }

        private static void AppendAutoDiscoveredRows(List<ManyCatsRow>[] tabs)
        {
            if (!ManyCatsBridge.IsAvailable)
            {
                return;
            }
            var curated = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < tabs.Length; i++)
            {
                List<ManyCatsRow> list = tabs[i];
                for (int j = 0; j < list.Count; j++)
                {
                    string member = list[j].Member;
                    if (!string.IsNullOrEmpty(member))
                    {
                        curated.Add(member);
                        if (char.IsUpper(member[0]))
                        {
                            curated.Add(char.ToLowerInvariant(member[0]) + member.Substring(1));
                        }
                    }
                }
            }
            curated.Add("boomAnimalExplosionMode");

            var autoByTab = new List<ManyCatsRow>[4];
            int nextAutoId = 0;
            AppendAutoFieldsFromOwner(false, curated, autoByTab, ref nextAutoId);
            AppendAutoFieldsFromOwner(true, curated, autoByTab, ref nextAutoId);
            for (int tab = 0; tab < autoByTab.Length; tab++)
            {
                List<ManyCatsRow> autoRows = autoByTab[tab];
                if (autoRows == null || autoRows.Count == 0)
                {
                    continue;
                }
                tabs[tab].Add(new ManyCatsRow
                {
                    Kind = ManyCatsRowKind.Header,
                    LabelKey = "MLQ.ManyCatsGroupAutoDiscovered"
                });
                tabs[tab].AddRange(autoRows);
            }
        }

        private static void AppendAutoFieldsFromOwner(bool maintenance, HashSet<string> curated, List<ManyCatsRow>[] autoByTab, ref int nextAutoId)
        {
            List<ManyCatsAutoField> fields = ManyCatsAutoDiscovery.DiscoverUnmappedFields(maintenance, curated);
            for (int i = 0; i < fields.Count; i++)
            {
                ManyCatsAutoField field = fields[i];
                if (field == null || field.FieldType == null)
                {
                    continue;
                }
                int tab = Mathf.Clamp(field.Tab, 0, autoByTab.Length - 1);
                if (autoByTab[tab] == null)
                {
                    autoByTab[tab] = new List<ManyCatsRow>();
                }
                ManyCatsAutoDiscovery.ResolveAutoKeys(field.Name, out string labelKey, out string tooltipKey);
                var row = new ManyCatsRow
                {
                    Member = field.Name,
                    LabelKey = labelKey,
                    TooltipKey = tooltipKey,
                    FallbackLabel = ManyCatsAutoDiscovery.HumanizeFieldName(field.Name),
                    Maintenance = field.Maintenance,
                    FieldType = field.FieldType,
                    AutoDiscovered = true,
                    AutoFieldId = nextAutoId++
                };
                if (field.FieldType == typeof(bool))
                {
                    row.Kind = ManyCatsRowKind.Bool;
                }
                else if (field.FieldType.IsEnum)
                {
                    row.Kind = ManyCatsRowKind.EnumCycle;
                    Array values = Enum.GetValues(field.FieldType);
                    row.EnumValues = new object[values.Length];
                    values.CopyTo(row.EnumValues, 0);
                }
                else if (field.FieldType == typeof(int) || field.FieldType == typeof(float) || field.FieldType == typeof(string))
                {
                    row.Kind = ManyCatsRowKind.AutoTextField;
                }
                else
                {
                    continue;
                }
                autoByTab[tab].Add(row);
            }
        }

        private static List<ManyCatsRow> BuildManyCatsRows(int tab)
        {
            var rows = new List<ManyCatsRow>();
            switch (tab)
            {
                case 0:
                    BuildManyCatsCombatRows(rows);
                    break;
                case 1:
                    BuildManyCatsQoLRows(rows);
                    break;
                case 2:
                    BuildManyCatsDlcRows(rows);
                    break;
                default:
                    BuildManyCatsExtraRows(rows);
                    break;
            }
            return rows;
        }

        private static void AddHeader(List<ManyCatsRow> rows, string labelKey)
        {
            rows.Add(new ManyCatsRow { Kind = ManyCatsRowKind.Header, LabelKey = labelKey });
        }

        private static void AddInfo(List<ManyCatsRow> rows, string labelKey)
        {
            rows.Add(new ManyCatsRow { Kind = ManyCatsRowKind.Info, LabelKey = labelKey });
        }

        private static void AddBool(
            List<ManyCatsRow> rows,
            string member,
            string labelKey = null,
            string tooltipKey = null,
            bool indent = false,
            bool maintenance = false,
            string extraTooltipKey = null)
        {
            if (labelKey == null)
            {
                labelKey = DefaultMainLabelKey(member);
            }
            if (tooltipKey == null)
            {
                tooltipKey = labelKey + "_Tooltip";
            }
            rows.Add(new ManyCatsRow
            {
                Kind = ManyCatsRowKind.Bool,
                Member = member,
                LabelKey = labelKey,
                TooltipKey = tooltipKey,
                ExtraTooltipKey = extraTooltipKey,
                Indent = indent,
                Maintenance = maintenance
            });
        }

        private static void AddIntSlider(List<ManyCatsRow> rows, string member, string labelKey, string tooltipKey, int min, int max, string suffix = "", bool indent = false)
        {
            rows.Add(new ManyCatsRow
            {
                Kind = ManyCatsRowKind.IntSlider,
                Member = member,
                LabelKey = labelKey,
                TooltipKey = tooltipKey,
                Min = min,
                Max = max,
                ValueSuffix = suffix ?? string.Empty,
                Indent = indent
            });
        }

        private static void AddFloatSlider(List<ManyCatsRow> rows, string member, string labelKey, string tooltipKey, float min, float max, float step, string suffix = "", bool hasResetButton = false, string resetLabelKey = null)
        {
            rows.Add(new ManyCatsRow
            {
                Kind = ManyCatsRowKind.FloatSlider,
                Member = member,
                LabelKey = labelKey,
                TooltipKey = tooltipKey,
                Min = min,
                Max = max,
                Step = step,
                ValueSuffix = suffix ?? string.Empty,
                HasResetButton = hasResetButton,
                ResetLabelKey = resetLabelKey
            });
        }

        private static void AddKeyCycle(List<ManyCatsRow> rows, string member, string labelKey, string tooltipKey, string[] optionLabelKeys, bool indent = false, bool maintenance = false)
        {
            rows.Add(new ManyCatsRow
            {
                Kind = ManyCatsRowKind.KeyCycle,
                Member = member,
                LabelKey = labelKey,
                TooltipKey = tooltipKey,
                OptionLabelKeys = optionLabelKeys,
                Indent = indent,
                Maintenance = maintenance
            });
        }

        private static void AddScopeToggle(List<ManyCatsRow> rows, string member, string labelKey, string tooltipKey, string offKey, string onKey, bool indent = false)
        {
            rows.Add(new ManyCatsRow
            {
                Kind = ManyCatsRowKind.ScopeToggle,
                Member = member,
                LabelKey = labelKey,
                TooltipKey = tooltipKey,
                OptionLabelKeys = new[] { offKey, onKey },
                Indent = indent
            });
        }

        private static void AddButton(List<ManyCatsRow> rows, string actionName, string labelKey, string tooltipKey = null)
        {
            rows.Add(new ManyCatsRow
            {
                Kind = ManyCatsRowKind.Button,
                ActionName = actionName,
                LabelKey = labelKey,
                TooltipKey = tooltipKey
            });
        }

        private static void BuildManyCatsCombatRows(List<ManyCatsRow> rows)
        {
            AddHeader(rows, "MCT_Settings_Section_Combat_Damage");
            AddBool(rows, "enableNoDownedColonistWeaponDrop");
            AddBool(rows, "enableNoFriendlyDamageToColonists");
            AddBool(rows, "enableNoFriendlyDamageToColonyMechs");
            AddBool(rows, "enableNoFriendlyDamageToColonyAnimals");
            AddBool(rows, "enableNoFriendlyDamageToColonyBuildings");
            AddBool(rows, "enableFriendlyFireImmunityNeutralAllies");
            AddBool(rows, "enableTurretManualForceAttack");
            AddBool(rows, "enableFloatingDamageText");
            AddBool(rows, "floatingDamageTextShowColonists", indent: true);
            AddBool(rows, "floatingDamageTextShowHostileHumanoids", indent: true);
            AddBool(rows, "floatingDamageTextShowAnimals", indent: true);
            AddBool(rows, "floatingDamageTextShowMechanoids", indent: true);
            AddBool(rows, "enableDefenseRally");
            AddBool(rows, "enableCombatNeedsFreeze");
            AddBool(rows, "enableHiddenTimerVisualization");
            AddBool(rows, "enableColonyMechFreeWeaponSwap");
            AddBool(rows, "enablePreventAnimalsHuntingHumanlikes");
            AddBool(rows, "enablePreventRaidersRetreating");
            AddBool(rows, "enableAutoCompleteMortarCooldown");
            AddBool(rows, "enableNonCombatAutoShelter");
            AddBool(rows, "enableRunAndGun");
            AddBool(rows, "enableEnemyRunAndGun", indent: true);
            AddIntSlider(rows, "runAndGunAccuracyPenaltyPercent", "MCT_Settings_RunAndGunAccuracyPenalty", "MCT_Settings_RunAndGunAccuracyPenalty_Tooltip", 0, 50, "%", true);
            AddBool(rows, "enablePointBlankShooting");
            AddBool(rows, "enableCorpseCombatDamageReduction");
            AddBool(rows, "enableRangeFinder");
            AddIntSlider(rows, "rangeFinderMaxRange", "MCT_RangeFinder_MaxRange", null, 1, 200, "", true);
            AddBool(rows, "rangeFinderUseColors", "MCT_RangeFinder_UseColors", null, true);
            AddKeyCycle(rows, "rangeFinderHoldKey", "MCT_RangeFinder_HoldKey", null, RangeFinderKeyLabelKeys, true);
            AddKeyCycle(rows, "rangeFinderMouseKey", "MCT_RangeFinder_MouseKey", null, RangeFinderKeyLabelKeys, true);
            AddColorList(rows, "MCT_RangeFinder_CustomColors");
            AddBool(rows, "enableAntiDoorJam");
            AddBool(rows, "enableEmergencyLockdown", "MCT_Emergency_SettingsLabel", "MCT_Emergency_SettingsTooltip");
            AddButton(rows, "EmergencyGroups", "MCT_Emergency_GroupsTitle", "MCT_Emergency_SettingsTooltip");
            AddButton(rows, "EmergencyProgress", "MCT_Emergency_ProgressTitle", "MCT_Emergency_SettingsTooltip");
            AddHeader(rows, "MLQ.ManyCatsGroupMaintenanceCombat");
            AddBool(rows, "__BoomSlaughterOnly", "MCT_Settings_BoomAnimalSlaughterOnly", "MCT_Settings_BoomAnimalSlaughterOnly_Tooltip", false, true);
            AddBool(rows, "__BoomSuppressAll", "MCT_Settings_BoomAnimalSuppressAll", "MCT_Settings_BoomAnimalSuppressAll_Tooltip", false, true);
            AddBool(rows, "ShowRaidPoints", "MCT_Settings_ShowRaidPoints", "MCT_Settings_ShowRaidPoints_Tooltip", false, true);
            AddHeader(rows, "MCT_Settings_RaidTypeFilterHeader");
            AddBool(rows, "blockRaidCenterDrop", "MCT_Settings_BlockRaidCenterDrop", "MCT_Settings_BlockRaidCenterDrop_Tooltip", false, true);
            AddBool(rows, "blockRaidEdgeDrop", "MCT_Settings_BlockRaidEdgeDrop", "MCT_Settings_BlockRaidEdgeDrop_Tooltip", false, true);
            AddBool(rows, "blockRaidRandomDrop", "MCT_Settings_BlockRaidRandomDrop", "MCT_Settings_BlockRaidRandomDrop_Tooltip", false, true);
            AddBool(rows, "blockRaidWaterArrival", "MCT_Settings_BlockRaidWaterArrival", "MCT_Settings_BlockRaidWaterArrival_Tooltip", false, true);
            AddBool(rows, "blockRaidSappers", "MCT_Settings_BlockRaidSappers", "MCT_Settings_BlockRaidSappers_Tooltip", false, true);
            AddBool(rows, "blockRaidBreaching", "MCT_Settings_BlockRaidBreaching", "MCT_Settings_BlockRaidBreaching_Tooltip", false, true);
            AddBool(rows, "blockRaidSiege", "MCT_Settings_BlockRaidSiege", "MCT_Settings_BlockRaidSiege_Tooltip", false, true);
            AddBool(rows, "blockRaidStageThenAttack", "MCT_Settings_BlockRaidStageThenAttack", "MCT_Settings_BlockRaidStageThenAttack_Tooltip", false, true);
            AddBool(rows, "blockRaidSmartAttack", "MCT_Settings_BlockRaidSmartAttack", "MCT_Settings_BlockRaidSmartAttack_Tooltip", false, true);
        }

        private static void BuildManyCatsQoLRows(List<ManyCatsRow> rows)
        {
            AddHeader(rows, "MLQ.ManyCatsGroupBuildLogistics");
            AddBool(rows, "enableBuildMaterialStatPreview", "MCTBL_Preview", "MCTBL_Preview_Tip");
            AddBool(rows, "showBuildingMaterialHitPoints", "MCTBL_PreviewHP", "MCTBL_PreviewHP_Tip", true);
            AddBool(rows, "showFloorMaterialBeauty", "MCTBL_PreviewBeauty", "MCTBL_PreviewBeauty_Tip", true);
            AddBool(rows, "enableExplosionProofBridges", "MCTBL_Bridges", "MCTBL_Bridges_Tip");
            AddBool(rows, "enableAutomaticChunkHauling", "MCTBL_ChunkHaul", "MCTBL_ChunkHaul_Tip");
            AddBool(rows, "autoHaulNaturalChunks", "MCTBL_HaulNatural", "MCTBL_HaulNatural_Tip", true);
            AddBool(rows, "autoHaulSteelSlag", "MCTBL_HaulSlag", "MCTBL_HaulSlag_Tip", true);
            AddScopeToggle(rows, "autoChunkHaulWholeMap", "MCTBL_HaulScope", "MCTBL_HaulScope_Tip", "MCTBL_HomeOnly", "MCTBL_WholeMap", true);
            AddFloatSlider(rows, "moisturePumpSpeedMultiplier", "MCTBL_MoistureSpeed", "MCTBL_MoistureSpeed_Tip", 0.5f, 20f, 0.1f, "x", true, "MCTBL_ResetSpeed");

            AddHeader(rows, "MCT_Settings_Section_QoL_General");
            AddBool(rows, "enableQuickOpenSettingsShortcut");
            AddBool(rows, "enableMarkMapCenterCross");
            AddBool(rows, "enableCraftAuthorRestrictionRemoval");
            AddBool(rows, "enableSuppressQualityNotifications");
            AddBool(rows, "enableFoodPoisoningBedRest");
            AddBool(rows, "enableGroundScannerUnderRoof");
            AddBool(rows, "enableMapWideOrbitalTradeBeacon");
            AddBool(rows, "enableChunkStacking75", extraTooltipKey: "MLQ.ManyCatsChunkEnhanceNote");
            AddBool(rows, "enableCloseSettlements");
            AddBool(rows, "disableInitialSettlementProximityGoodwill");
            AddBool(rows, "disablePeriodicSettlementProximityGoodwill");
            AddBool(rows, "disableGravshipProximityGoodwill");
            AddBool(rows, "enableAnyStoneChunkToSpecificBlocks");
            AddBool(rows, "enablePawnLabelSystem");
            AddBool(rows, "enableAutoDestroyGearOnLethalHarvestAndHumanButchery");
            AddBool(rows, "enableTransportPodTradeMode");
            AddBool(rows, "enableTransferableDragSelection");
            AddBool(rows, "enableFactionIdentityCustomizer");
            AddBool(rows, "enableTradeTechprintInsights");
            AddBool(rows, "enableSettlementRestockInspect");
            AddBool(rows, "enableEventQuestPawnInfo");
            AddBool(rows, "enableNoInfestationOnBuildings");
            AddBool(rows, "enablePutItBack");
            AddBool(rows, "enableSteamGeyserMinifiable");
            AddBool(rows, "enableFullDeconstructRefund", indent: true);
            AddBool(rows, "enableHayNeverRots", indent: true);
            AddBool(rows, "enableNoFloorOverlay");
            AddBool(rows, "enableGrassFloor");
            AddBool(rows, "enableFertileBlackSoil", indent: true);
            AddBool(rows, "enableRoofTreePlanting", indent: true);
            AddBool(rows, "enableGrassFloorBeautyBoost", indent: true);
            AddBool(rows, "enableDenseTreePlanting");
            AddBool(rows, "enableFlowerbedFloor");
            AddBool(rows, "enableAutoCutStumps");
            AddBool(rows, "enableCutPlantsBeforeBuilding");
            AddBool(rows, "enableExcludeFloorWealth");
            AddBool(rows, "enableDisableAutoRoofAreaGeneration");
            AddBool(rows, "enableNoVisitorTableEating");
            AddBool(rows, "enableCaravanTradeSpotDismiss");
            AddBool(rows, "enableAirdropLandingSpot");
            AddBool(rows, "enableRemoveAteWithoutTableMoodDebuff");
            AddBool(rows, "enableRemoveSleepDisturbedMoodDebuff");
            AddBool(rows, "enableRemoveSharedBedroomMoodDebuff");
            AddBool(rows, "enableDisablePsychicWhispers");
            AddBool(rows, "enableMapWidePowerPool");
            AddBool(rows, "enableHidePowerConnectionLinesToAppliances");
            AddBool(rows, "enableDisableShortCircuit");
            AddBool(rows, "enableDisableSolarFlare");
            AddBool(rows, "enableNonFlammableMetalsPowerInfrastructure");
            AddBool(rows, "enableSmartSleepTemperature");
            AddBool(rows, "enableZeroStandbyPowerConsumption");
            AddBool(rows, "enableInstantPowerSwitch");
            AddBool(rows, "enableInstantDoorHoldOpenToggle");
            AddBool(rows, "enableDedicatedMedicalBedAssignment");
            AddBool(rows, "enableShelfWholeMove");
            AddBool(rows, "enableStorageAutoStackMerge");
            AddBool(rows, "enablePinyinInitialsSearch");
            AddBool(rows, "enableBlueprintResourceStats");
            AddBool(rows, "enableAutoHomeAreaOptimization");
            AddBool(rows, "enablePlayerBuiltFloorsHome", indent: true);
            AddBool(rows, "enableThickRoofRemoval");
            AddBool(rows, "enablePreventRoofSupportCollapse");
            AddBool(rows, "enableAutoRebuildUntilTargetQuality");
            AddBool(rows, "enableHydroponicsUnrestrictedCrops");

            AddHeader(rows, "MCT_Settings_QoLDivider_Animals");
            AddBool(rows, "enableDisableAnimalTrainingDecay");
            AddBool(rows, "enableAnimalShieldBeltTraining");
            AddBool(rows, "enableMeleeWeaponsForHunting");

            AddHeader(rows, "MCT_Settings_QoLDivider_Skills");
            AddBool(rows, "enableDisableSkillDecay");
            AddBool(rows, "enableRemoveSkillLevelCap");
            AddSkillCap(rows, "MCT_Settings_CustomSkillLevelCap", "MCT_Settings_CustomSkillLevelCap_Tooltip");

            AddHeader(rows, "MCT_Settings_QoLDivider_Relationships");
            AddBool(rows, "enablePawnOpinionBeyond100");
            AddBool(rows, "enableFactionGoodwillBeyond100");
            AddBool(rows, "GlobalNoRandomRelations", "MCT_Settings_EnableNoRandomGlobalPawnRelations", "MCT_Settings_EnableNoRandomGlobalPawnRelations_Tooltip", false, true);
            AddBool(rows, "__RomanceBlockAll", "MLQ.ManyCatsRomanceBlockAll", "MLQ.ManyCatsRomanceBlockAll_Tooltip", false, true);
            AddKeyCycle(rows, "RandomRelationMode", "MCT_Relation_RandomMode", "MCT_Relation_RandomMode_Tooltip", RandomRelationModeLabelKeys, false, true);
            AddKeyCycle(rows, "RomanceGlobalMode", "MCT_Relation_RomanceMode", "MCT_Relation_RomanceMode_Tooltip", RomanceGlobalModeLabelKeys, false, true);
            AddBool(rows, "allowRomanceWithPrisoners", "MCT_Relation_AllowPrisoners", "MCT_Relation_AllowPrisoners_Tooltip", true, true);
            AddBool(rows, "allowRomanceWithSlaves", "MCT_Relation_AllowSlaves", "MCT_Relation_AllowSlaves_Tooltip", true, true);
            AddBool(rows, "allowRomanceWithTemporaryMembers", "MCT_Relation_AllowTemporary", "MCT_Relation_AllowTemporary_Tooltip", true, true);
            AddBool(rows, "allowRomanceWithOutsiders", "MCT_Relation_AllowOutsiders", "MCT_Relation_AllowOutsiders_Tooltip", true, true);
            AddBool(rows, "intimacyFollowsRomancePermissions", "MCT_Relation_IntimacyFollows", "MCT_Relation_IntimacyFollows_Tooltip", true, true);
            AddButton(rows, "RelationManager", "MCT_Relation_OpenManager", "MCT_Relation_Header_Tooltip");

            AddHeader(rows, "MCT_Settings_QoLDivider_Needs");
            AddBool(rows, "enableNeedOverflow");

            AddHeader(rows, "MCT_Settings_QoLDivider_Equipment");
            AddBool(rows, "enableDisableTatteredApparelThought");
            AddBool(rows, "enableDisableTaintedApparelThought");
            AddBool(rows, "enableEquippedItemsNoDurabilityLoss");

            AddHeader(rows, "MLQ.ManyCatsGroupMaintenanceQoL");
            AddBool(rows, "PreventRaidersStealingBuildings", "MCT_Settings_EnablePreventRaidersStealingBuildings", "MCT_Settings_EnablePreventRaidersStealingBuildings_Tooltip", false, true);
            AddBool(rows, "SafeFriendlyAirdrops", "MCT_Settings_SafeFriendlyAirdrops", "MCT_Settings_SafeFriendlyAirdrops_Tooltip", false, true);
            AddBool(rows, "AutoCutBlight", "MCT_Settings_AutoCutBlight", "MCT_Settings_AutoCutBlight_Tooltip", false, true);

            AddHeader(rows, "MLQ.ManyCatsGroupGroupShortcuts");
            AddBool(rows, "enableColonistGroupPortraitDoubleClick", "MCT_GroupShortcut_EnableDoubleClick", "MCT_GroupShortcut_Rules");
            AddInfo(rows, "MCT_GroupShortcut_PortraitModifiers");
            AddBool(rows, "colonistGroupPortraitRequireCtrl", "Ctrl", "MCT_GroupShortcut_PortraitModifiers", true);
            AddBool(rows, "colonistGroupPortraitRequireShift", "Shift", "MCT_GroupShortcut_PortraitModifiers", true);
            AddBool(rows, "colonistGroupPortraitRequireAlt", "Alt", "MCT_GroupShortcut_PortraitModifiers", true);
            AddButton(rows, "GroupShortcuts", "MCT_GroupShortcut_ConfigureTitle", "MCT_GroupShortcut_Rules");
            AddButton(rows, "ManageGroups", "MCT_GroupShortcut_ManageGroups", "MCT_Emergency_GroupRules");
        }

        private static void BuildManyCatsDlcRows(List<ManyCatsRow> rows)
        {
            AddHeader(rows, "MCT_Settings_DLCDivider_Biotech");
            AddBool(rows, "enableMechanitorControlRangeUnlimited");
            AddBool(rows, "enableMechanitorCrossMapControl");
            AddBool(rows, "enableMechanitorControlWhileDowned");
            AddBool(rows, "enableMechResurrectionRememberGroup");
            AddBool(rows, "enableRemoveNegativeMetabolismHungerPenalty");
            AddFloatSlider(rows, "pollutionPumpSpeedMultiplier", "MCTBL_PollutionSpeed", "MCTBL_PollutionSpeed_Tip", 0.5f, 20f, 0.1f, "x", true, "MCTBL_ResetSpeed");

            AddHeader(rows, "MCT_Settings_DLCDivider_Royalty");
            AddBool(rows, "enableDisableNobleBedroomRequirements");
            AddBool(rows, "enableQuestNoblesIgnoreBedroomRequirements");
            AddBool(rows, "enableThroneRoomsAllowOtherBuildings");
            AddBool(rows, "enableNearbyPoweredLightballForRitual");

            AddHeader(rows, "MCT_Settings_DLCDivider_SpecialTrees");
            AddBool(rows, "enableSpecialTreesTransplantable");
            AddBool(rows, "enableSpecialTreesIgnoreBuildingProximity");

            AddHeader(rows, "MCT_Settings_DLCDivider_Ideology");
            AddBool(rows, "enableSpecialistMemePrerequisiteRemoval");
            AddBool(rows, "enableSpecialistWorkDisableRemoval");

            AddHeader(rows, "MCT_Settings_DLCDivider_Anomaly");
            AddBool(rows, "enableDisableAnomalyEntityRandomEscape");

            AddHeader(rows, "MCT_Settings_DLCDivider_Odyssey");
            AddBool(rows, "enableDisablePassengerShuttleLaunchCooldown");
            AddBool(rows, "enableFishPopulationNoDepletion");
        }

        private static void BuildManyCatsExtraRows(List<ManyCatsRow> rows)
        {
            AddHeader(rows, "MCT_ExtraFeatures_Header");
            AddBool(rows, "EnableMapEditor", "MCT_ExtraFeatures_MapEditor", "MCT_ExtraFeatures_MapEditor_Tooltip", false, true);
            AddBool(rows, "EnableBlueprints", "MCT_ExtraFeatures_Blueprints", "MCT_ExtraFeatures_Blueprints_Tooltip", false, true);
            AddBool(rows, "EnableMapTextMarkers", "MCT_ExtraFeatures_MapTextMarkers", "MCT_ExtraFeatures_MapTextMarkers_Tooltip", false, true);
            AddInfo(rows, "MCT_ExtraFeatures_ArchitectHint");
        }

        private static void AddColorList(List<ManyCatsRow> rows, string labelKey)
        {
            rows.Add(new ManyCatsRow { Kind = ManyCatsRowKind.ColorList, LabelKey = labelKey, Member = "rangeFinderCustomColors" });
        }

        private static void AddSkillCap(List<ManyCatsRow> rows, string labelKey, string tooltipKey)
        {
            rows.Add(new ManyCatsRow
            {
                Kind = ManyCatsRowKind.SkillCap,
                Member = "customSkillLevelCap",
                LabelKey = labelKey,
                TooltipKey = tooltipKey
            });
        }
    }
}
