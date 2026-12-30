using System;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;

namespace MoonLightQoL.YaOpt
{
    /// <summary>
    /// Replace Stuff × YaOpt OptFrameWorkToBuildCache 兼容护栏：
    /// 对受 ReplaceStuff 影响的特殊 Frame（ReplaceFrame 或 NewThingReplacement Frame），
    /// 在 Frame.WorkToBuild 调用期间旁路 YaOpt 缓存的读与写，避免特殊 Frame 的结果污染普通 Frame 缓存。
    /// </summary>
    internal static class ReplaceStuffFrameCacheGuard
    {
        private const BindingFlags StaticAny = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;

        [ThreadStatic]
        private static int bypassDepth;

        private static bool installed;
        private static bool patchesApplied;
        private static Type yaOptFrameCacheType;
        private static MethodInfo tryGetMethod;
        private static MethodInfo storeMethod;
        private static MethodInfo invalidateMethod;
        private delegate bool IsNewThingReplacementDelegate(Frame frame, out Thing thing);
        private static IsNewThingReplacementDelegate isNewThingReplacement;
        private static bool reflectionWarned;

        public static CompatGuardState State { get; private set; } = CompatGuardState.Inactive;
        public static string StatusDetail { get; private set; } = string.Empty;

        public static bool ModDetected => YaOptBridge.IsReplaceStuffPresent;
        public static bool GuardEnabled => State == CompatGuardState.Active
            && (MoonLightQoLMod.Settings == null || MoonLightQoLMod.Settings.yaoptCompatReplaceStuffFrameCacheGuard);
        public static bool PatchesApplied => patchesApplied;

        public static void Install(Harmony harmony)
        {
            if (installed)
            {
                return;
            }
            installed = true;
            try
            {
                if (!YaOptBridge.IsAvailable || !ModDetected)
                {
                    State = CompatGuardState.Inactive;
                    StatusDetail = string.Empty;
                    return;
                }
                yaOptFrameCacheType = FindType("YaOpt.Patches.FrameWorkToBuildCache");
                tryGetMethod = FindMethod(yaOptFrameCacheType, "TryGet", 3);
                storeMethod = FindMethod(yaOptFrameCacheType, "Store", 3);
                invalidateMethod = FindMethod(yaOptFrameCacheType, "Invalidate", 0);
                Type replacementType = FindType("Replace_Stuff.NewThing.NewThingReplacement");
                MethodInfo replacementMethod = replacementType?.GetMethod(
                    "IsNewThingReplacement",
                    StaticAny,
                    null,
                    new[] { typeof(Frame), typeof(Thing).MakeByRefType() },
                    null);
                if (replacementMethod != null)
                {
                    try
                    {
                        isNewThingReplacement = (IsNewThingReplacementDelegate)Delegate.CreateDelegate(
                            typeof(IsNewThingReplacementDelegate),
                            replacementMethod);
                    }
                    catch (Exception)
                    {
                        isNewThingReplacement = null;
                    }
                }
                MethodInfo workToBuildGetter = FindPropertyGetter(typeof(Frame), "WorkToBuild");
                if (yaOptFrameCacheType == null || tryGetMethod == null || storeMethod == null
                    || invalidateMethod == null || isNewThingReplacement == null || workToBuildGetter == null)
                {
                    Degrade("ReplaceStuff/YaOpt frame cache hook signatures not found");
                    return;
                }

                Patch(harmony, workToBuildGetter, prefix: nameof(FrameWorkToBuildPrefix), finalizer: nameof(FrameWorkToBuildFinalizer), prefixPriority: Priority.First);
                Patch(harmony, tryGetMethod, prefix: nameof(TryGetPrefix));
                Patch(harmony, storeMethod, prefix: nameof(StorePrefix));

                patchesApplied = true;
                State = CompatGuardState.Active;
                StatusDetail = "active";
                InvalidateYaOptCache();
            }
            catch (Exception ex)
            {
                Degrade(ex.GetType().Name + ": " + ex.Message);
            }
        }

        public static void OnSettingChanged()
        {
            if (State == CompatGuardState.Active)
            {
                InvalidateYaOptCache();
            }
        }

        private static void InvalidateYaOptCache()
        {
            try
            {
                invalidateMethod?.Invoke(null, null);
            }
            catch (Exception ex)
            {
                WarnReflectionOnce("invalidate: " + ex.Message);
            }
        }

        private static void Degrade(string detail)
        {
            patchesApplied = false;
            State = CompatGuardState.Degraded;
            StatusDetail = detail ?? string.Empty;
            try
            {
                Log.Warning("[MoonLightQoL] ReplaceStuffFrameCacheGuard degraded: " + StatusDetail);
            }
            catch (Exception)
            {
                // ignore logging failure
            }
        }

        private static void WarnReflectionOnce(string detail)
        {
            if (reflectionWarned)
            {
                return;
            }
            reflectionWarned = true;
            try
            {
                Log.Warning("[MoonLightQoL] ReplaceStuffFrameCacheGuard reflection fallback: " + detail);
            }
            catch (Exception)
            {
                // ignore
            }
        }

        private static Type FindType(string fullName)
        {
            try
            {
                Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
                for (int i = 0; i < assemblies.Length; i++)
                {
                    try
                    {
                        Type found = assemblies[i].GetType(fullName, false);
                        if (found != null)
                        {
                            return found;
                        }
                    }
                    catch (Exception)
                    {
                        // continue
                    }
                }
            }
            catch (Exception)
            {
                // ignore
            }
            return null;
        }

        private static MethodInfo FindMethod(Type type, string name, int paramCount, BindingFlags flags = StaticAny)
        {
            if (type == null)
            {
                return null;
            }
            try
            {
                MethodInfo[] methods = type.GetMethods(flags);
                for (int i = 0; i < methods.Length; i++)
                {
                    MethodInfo method = methods[i];
                    if (method.Name == name && method.GetParameters().Length == paramCount)
                    {
                        return method;
                    }
                }
            }
            catch (Exception)
            {
                // ignore
            }
            return null;
        }

        private static MethodInfo FindPropertyGetter(Type type, string propertyName)
        {
            if (type == null)
            {
                return null;
            }
            try
            {
                PropertyInfo property = type.GetProperty(propertyName, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static);
                return property?.GetGetMethod(true);
            }
            catch (Exception)
            {
                return null;
            }
        }

        private static MethodInfo PatchMethod(string name)
        {
            return typeof(ReplaceStuffFrameCacheGuard).GetMethod(name, BindingFlags.Static | BindingFlags.NonPublic);
        }

        private static void Patch(Harmony harmony, MethodInfo target, string prefix = null, string finalizer = null, int? prefixPriority = null)
        {
            if (target == null)
            {
                return;
            }
            HarmonyMethod prefixMethod = null;
            if (!string.IsNullOrEmpty(prefix))
            {
                MethodInfo method = PatchMethod(prefix);
                if (method != null)
                {
                    prefixMethod = new HarmonyMethod(method);
                    if (prefixPriority.HasValue)
                    {
                        prefixMethod.priority = prefixPriority.Value;
                    }
                }
            }
            HarmonyMethod finalizerMethod = null;
            if (!string.IsNullOrEmpty(finalizer))
            {
                MethodInfo method = PatchMethod(finalizer);
                if (method != null)
                {
                    finalizerMethod = new HarmonyMethod(method);
                }
            }
            harmony.Patch(target, prefixMethod, null, null, finalizerMethod);
        }

        private static void FrameWorkToBuildPrefix(Frame __instance, ref int __state)
        {
            __state = 0;
            if (!GuardEnabled || !IsSpecialFrame(__instance))
            {
                return;
            }
            bypassDepth++;
            __state = 1;
        }

        private static Exception FrameWorkToBuildFinalizer(Exception __exception, int __state)
        {
            if (__state > 0 && bypassDepth > 0)
            {
                bypassDepth--;
            }
            return __exception;
        }

        private static bool TryGetPrefix(ref bool __result, ref float value)
        {
            if (!GuardEnabled || bypassDepth <= 0)
            {
                return true;
            }
            __result = false;
            value = 0f;
            return false;
        }

        private static bool StorePrefix()
        {
            return !GuardEnabled || bypassDepth <= 0;
        }

        private static bool IsSpecialFrame(Frame frame)
        {
            if (frame == null)
            {
                return false;
            }
            if (!YaOptBridge.IsOptionEnabledFast("OptFrameWorkToBuildCache"))
            {
                return false;
            }
            // ReplaceFrame 以及其他模组自定义 Frame 子类都不应复用仅按 def+stuff 索引的缓存。
            if (frame.GetType() != typeof(Frame))
            {
                return true;
            }
            if (!frame.Spawned || isNewThingReplacement == null)
            {
                return false;
            }
            try
            {
                return isNewThingReplacement(frame, out _);
            }
            catch (Exception ex)
            {
                // 反射探测异常时保守旁路缓存，避免把可能受 ReplaceStuff 影响的 Frame 写入普通缓存。
                WarnReflectionOnce("IsNewThingReplacement: " + ex.Message);
                return true;
            }
        }
    }
}
