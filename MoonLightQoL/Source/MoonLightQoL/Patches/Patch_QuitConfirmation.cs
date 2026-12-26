using System;
using MoonLightQoL.UiKit.Core;
using UnityEngine;
using Verse;

namespace MoonLightQoL.Patches
{
    /// <summary>
    /// 拦截 Alt+F4 / 操作系统关闭窗口触发的退出请求，使用游戏内主题化二次确认框确认后再退出。
    /// 游戏内正常菜单退出走 Root.Shutdown，会自动放行。
    /// </summary>
    public static class QuitConfirmationGuard
    {
        private static bool initialized;
        private static bool pendingDialog;
        private static Dialog_UiConfirm activeDialog;
        private static float bypassUntilRealtime = -1f;

        public static void Initialize()
        {
            if (initialized)
            {
                return;
            }
            initialized = true;
            Application.wantsToQuit += OnWantsToQuit;
        }

        public static void BypassNextQuit()
        {
            bypassUntilRealtime = Time.realtimeSinceStartup + 2f;
        }

        public static void Reset()
        {
            pendingDialog = false;
            activeDialog = null;
        }

        private static bool OnWantsToQuit()
        {
            if (Time.realtimeSinceStartup <= bypassUntilRealtime)
            {
                return true;
            }
            MoonLightQoLSettings settings = MoonLightQoLMod.Settings;
            if (settings == null || !settings.confirmAltF4Quit)
            {
                return true;
            }
            if (Find.WindowStack == null)
            {
                return true;
            }
            if (pendingDialog || activeDialog != null)
            {
                return false;
            }
            pendingDialog = true;
            return false;
        }

        public static void OnRootUpdate()
        {
            if (activeDialog != null)
            {
                if (Find.WindowStack == null || !Find.WindowStack.IsOpen(activeDialog))
                {
                    activeDialog = null;
                }
                else
                {
                    return;
                }
            }
            if (!pendingDialog)
            {
                return;
            }
            pendingDialog = false;
            if (Find.WindowStack == null)
            {
                return;
            }
            MoonLightQoLSettings settings = MoonLightQoLMod.Settings;
            if (settings == null || !settings.confirmAltF4Quit)
            {
                return;
            }
            Dialog_UiConfirm dialog = new Dialog_UiConfirm(
                "MLQ.QuitConfirmTitle".Translate(),
                "MLQ.QuitConfirmText".Translate(),
                "MLQ.QuitConfirmExit".Translate(),
                "MLQ.DialogCancel".Translate(),
                () =>
                {
                    activeDialog = null;
                    BypassNextQuit();
                    Root.Shutdown();
                },
                () =>
                {
                    activeDialog = null;
                });
            activeDialog = dialog;
            Find.WindowStack.Add(dialog);
        }
    }

    [HarmonyLib.HarmonyPatch(typeof(Root), nameof(Root.Shutdown))]
    public static class Patch_Root_Shutdown_BypassQuitConfirmation
    {
        [HarmonyLib.HarmonyPrefix]
        private static void Prefix()
        {
            QuitConfirmationGuard.BypassNextQuit();
        }
    }

    [HarmonyLib.HarmonyPatch(typeof(Root), nameof(Root.Update))]
    public static class Patch_Root_Update_QuitConfirmation
    {
        [HarmonyLib.HarmonyPostfix]
        private static void Postfix()
        {
            QuitConfirmationGuard.OnRootUpdate();
        }
    }
}
