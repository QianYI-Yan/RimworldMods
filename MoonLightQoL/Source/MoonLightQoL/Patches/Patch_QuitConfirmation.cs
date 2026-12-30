using System;
using MoonLightQoL.ManyCats;
using MoonLightQoL.NeedOverflow;
using MoonLightQoL.Notifications;
using MoonLightQoL.UiKit.Core;
using UnityEngine;
using Verse;
using Waylith;

namespace MoonLightQoL.Patches
{
    /// <summary>
    /// 拦截 Waylith 的 WindowClose 退出请求（Alt+F4 / 窗口 X），使用游戏内主题化二次确认框确认后再退出。
    /// 游戏内正常菜单退出走 Root.Shutdown / Quit(0)，会自动放行；系统关机 / 注销的 SessionEnding / Terminating 不拦截。
    /// </summary>
    public static class QuitConfirmationGuard
    {
        private const string WindowCloseReason = "WindowClose";
        private static readonly object Sync = new object();
        private static volatile bool initialized;
        private static volatile bool pendingDialog;
        private static volatile Dialog_UiConfirm activeDialog;
        private static volatile EngineApplication pendingApplication;
        private static float bypassUntilRealtime = -1f;

        public static void Initialize()
        {
            if (initialized)
            {
                return;
            }
            initialized = true;
            // 兼容仍走 Unity wantsToQuit 的退出路径；Waylith 1.7 主路径为 EngineApplication.RequestShutdown("WindowClose")。
            Application.wantsToQuit += OnWantsToQuit;
            AppDomain.CurrentDomain.ProcessExit += (_, _) =>
            {
                NotificationCenter.CancelPending();
                WinRtToastNative.Shutdown();
            };
        }

        public static void BypassNextQuit()
        {
            lock (Sync)
            {
                bypassUntilRealtime = UnityEngine.Time.realtimeSinceStartup + 2f;
            }
        }

        public static void Reset()
        {
            Dialog_UiConfirm dialog;
            lock (Sync)
            {
                dialog = activeDialog;
                pendingDialog = false;
                activeDialog = null;
                pendingApplication = null;
            }
            if (dialog != null)
            {
                try
                {
                    if (Find.WindowStack != null && Find.WindowStack.IsOpen(dialog))
                    {
                        Find.WindowStack.TryRemove(dialog, false);
                    }
                }
                catch
                {
                    // teardown best effort
                }
            }
        }

        public static bool InterceptShutdownRequest(EngineApplication application, string reason)
        {
            if (!string.Equals(reason, WindowCloseReason, StringComparison.Ordinal))
            {
                return true;
            }
            if (LongEventHandler.AnyEventNowOrWaiting)
            {
                return true;
            }
            lock (Sync)
            {
                if (UnityEngine.Time.realtimeSinceStartup <= bypassUntilRealtime)
                {
                    return true;
                }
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
            lock (Sync)
            {
                if (pendingDialog || activeDialog != null)
                {
                    return false;
                }
                pendingDialog = true;
                pendingApplication = application;
            }
            return false;
        }

        private static bool OnWantsToQuit()
        {
            if (LongEventHandler.AnyEventNowOrWaiting)
            {
                return true;
            }
            lock (Sync)
            {
                if (UnityEngine.Time.realtimeSinceStartup <= bypassUntilRealtime)
                {
                    return true;
                }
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
            lock (Sync)
            {
                if (pendingDialog || activeDialog != null)
                {
                    return false;
                }
                pendingDialog = true;
                pendingApplication = null;
            }
            return false;
        }

        public static void OnRootUpdate()
        {
            if (LongEventHandler.AnyEventNowOrWaiting)
            {
                lock (Sync)
                {
                    pendingDialog = false;
                    pendingApplication = null;
                }
                return;
            }
            Dialog_UiConfirm currentDialog = activeDialog;
            if (currentDialog != null)
            {
                if (Find.WindowStack == null || !Find.WindowStack.IsOpen(currentDialog))
                {
                    lock (Sync)
                    {
                        if (ReferenceEquals(activeDialog, currentDialog))
                        {
                            activeDialog = null;
                        }
                    }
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
            EngineApplication application;
            lock (Sync)
            {
                if (!pendingDialog)
                {
                    return;
                }
                pendingDialog = false;
                application = pendingApplication;
                pendingApplication = null;
            }
            if (Find.WindowStack == null)
            {
                return;
            }
            MoonLightQoLSettings settings = MoonLightQoLMod.Settings;
            if (settings == null || !settings.confirmAltF4Quit)
            {
                return;
            }
            string textKey = Current.ProgramState == ProgramState.Playing
                ? "MLQ.QuitConfirmText"
                : "MLQ.QuitConfirmTextMenu";
            Dialog_UiConfirm dialog = new Dialog_UiConfirm(
                "MLQ.QuitConfirmTitle".Translate(),
                textKey.Translate(),
                "MLQ.QuitConfirmExit".Translate(),
                "MLQ.DialogCancel".Translate(),
                () =>
                {
                    lock (Sync)
                    {
                        activeDialog = null;
                    }
                    ManyCatsBridge.FlushPendingSaves(force: true);
                    NeedOverflowBridge.FlushPendingSaves(force: true);
                    MoonLightQoLMod.Instance?.SaveSettingsIfDirty();
                    BypassNextQuit();
                    try
                    {
                        if (application != null)
                        {
                            application.RequestShutdown(WindowCloseReason);
                        }
                        else
                        {
                            Root.Shutdown();
                        }
                    }
                    catch
                    {
                        BypassNextQuit();
                        Root.Shutdown();
                    }
                },
                () =>
                {
                    lock (Sync)
                    {
                        activeDialog = null;
                    }
                },
                allowAcceptKey: false);
            lock (Sync)
            {
                activeDialog = dialog;
            }
            Find.WindowStack.Add(dialog);
        }
    }

    [HarmonyLib.HarmonyPatch]
    public static class Patch_Waylith_RequestShutdown_QuitConfirmation
    {
        private static bool missingLogged;

        private static System.Reflection.MethodBase TargetMethod()
        {
            return HarmonyLib.AccessTools.Method(typeof(EngineApplication), "RequestShutdown", new[] { typeof(string) });
        }

        private static bool Prepare()
        {
            bool found = TargetMethod() != null;
            if (!found && !missingLogged)
            {
                missingLogged = true;
                Log.Warning("[MoonLightQoL] EngineApplication.RequestShutdown(string) not found; falling back to Application.wantsToQuit.");
            }
            return found;
        }

        [HarmonyLib.HarmonyPrefix]
        private static bool Prefix(EngineApplication __instance, string reason)
        {
            return QuitConfirmationGuard.InterceptShutdownRequest(__instance, reason);
        }
    }

    [HarmonyLib.HarmonyPatch(typeof(Root), nameof(Root.Shutdown))]
    public static class Patch_Root_Shutdown_BypassQuitConfirmation
    {
        [HarmonyLib.HarmonyPrefix]
        private static void Prefix()
        {
            QuitConfirmationGuard.BypassNextQuit();
            ManyCatsBridge.FlushPendingSaves(force: true);
            NeedOverflowBridge.FlushPendingSaves(force: true);
            MoonLightQoLMod.Instance?.SaveSettingsIfDirty();
            NotificationCenter.CancelPending();
            WinRtToastNative.Shutdown();
        }
    }

    [HarmonyLib.HarmonyPatch(typeof(Root), nameof(Root.Update))]
    public static class Patch_Root_Update_QuitConfirmation
    {
        [HarmonyLib.HarmonyPostfix]
        private static void Postfix()
        {
            QuitConfirmationGuard.OnRootUpdate();
            MoonLightQoLMod.Instance?.TickSettingsRetry();
        }
    }
}
