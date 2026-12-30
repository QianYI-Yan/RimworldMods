using System.Reflection;
using HarmonyLib;
using MoonLightQoL.Storage;
using MoonLightQoL.UI;
using MoonLightQoL.UiKit.Core;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace MoonLightQoL.Patches
{
    [HarmonyPatch]
    public static class Patch_ITabStorage_ResetButton
    {
        private static MethodBase targetMethod;
        private static MethodInfo selParentGetter;
        private static MethodInfo isPriorityVisibleGetter;
        private static FieldInfo sizeField;

        private static MethodBase TargetMethod()
        {
            targetMethod = AccessTools.Method(typeof(ITab_Storage), "FillTab");
            selParentGetter = AccessTools.PropertyGetter(typeof(ITab_Storage), "SelStoreSettingsParent")
                ?? typeof(ITab_Storage).GetProperty("SelStoreSettingsParent",
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetGetMethod(true);
            isPriorityVisibleGetter = AccessTools.PropertyGetter(typeof(ITab_Storage), "IsPrioritySettingVisible")
                ?? typeof(ITab_Storage).GetProperty("IsPrioritySettingVisible",
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetGetMethod(true);
            sizeField = AccessTools.Field(typeof(InspectTabBase), "size");
            return targetMethod;
        }

        private static bool Prepare()
        {
            TargetMethod();
            return targetMethod != null;
        }

        [HarmonyPriority(Priority.Last)]
        [HarmonyPostfix]
        private static void Postfix(ITab_Storage __instance)
        {
            if (__instance == null || selParentGetter == null
                || MoonLightQoLMod.Settings == null || !MoonLightQoLMod.Settings.enableStorageResetGizmo)
            {
                return;
            }
            IStoreSettingsParent parent;
            try
            {
                parent = selParentGetter.Invoke(__instance, null) as IStoreSettingsParent;
            }
            catch
            {
                return;
            }
            if (parent == null)
            {
                return;
            }
            if (parent is Zone zone && !(zone is Zone_Stockpile))
            {
                return;
            }
            try
            {
                if (!parent.StorageTabVisible)
                {
                    return;
                }
            }
            catch
            {
                return;
            }

            Vector2 size = new Vector2(300f, 480f);
            try
            {
                if (sizeField != null && sizeField.GetValue(__instance) is Vector2 value)
                {
                    size = value;
                }
            }
            catch
            {
                // keep default tab size
            }

            bool priorityVisible = true;
            try
            {
                if (isPriorityVisibleGetter != null && isPriorityVisibleGetter.Invoke(__instance, null) is bool pv)
                {
                    priorityVisible = pv;
                }
            }
            catch
            {
                priorityVisible = true;
            }
            float btnY = priorityVisible ? 10f : 8f;
            float btnH = priorityVisible ? 26f : 20f;
            Rect buttonRect = new Rect(Mathf.Max(174f, size.x - 126f), btnY, 96f, btnH);
            if (UiWidgets.Button(buttonRect, "MLQ.StorageResetTabButton".Translate(), false, 7301, true))
            {
                bool applied = StorageResetUtility.ResetFromOwner(parent, out bool rollbackFailed);
                if (rollbackFailed)
                {
                    Messages.Message("MLQ.StorageResetRollbackFailed".Translate(1).ToString(), MessageTypeDefOf.RejectInput, false);
                }
                else if (applied)
                {
                    SoundDefOf.Tick_High.PlayOneShotOnCamera();
                    Messages.Message("MLQ.StorageResetDone".Translate(1).ToString(), MessageTypeDefOf.NeutralEvent, false);
                }
                else
                {
                    Messages.Message("MLQ.StorageResetSkipped".Translate(1).ToString(), MessageTypeDefOf.RejectInput, false);
                }
            }
            UiTooltip.RegisterOverlay(buttonRect, "MLQ.StorageResetCommandDesc".Translate());
        }
    }
}
