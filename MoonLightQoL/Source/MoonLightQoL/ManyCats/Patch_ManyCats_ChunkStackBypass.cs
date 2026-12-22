using System;
using System.Reflection;
using HarmonyLib;
using Verse;

namespace MoonLightQoL.ManyCats
{
    /// <summary>
    /// 补强 ManyCats Toolbox 的“天然石块和钢铁矿渣堆叠 75”：
    /// ManyCats 原逻辑在检测到 OgreStack / StackXXL 等已知堆叠管理模组时整体让路；
    /// 这里只取消该白名单短路，让 ManyCats 自身的 ApplyCurrentSettingToDefs() 继续执行，
    /// 由其逐 Def 检查 stackLimit == 1 后才调整为 75（已有自定义上限的 Def 仍保持不变）。
    /// 不写入存档，只影响运行期 ThingDef.stackLimit。未安装 ManyCats 时不安装此补丁。
    /// </summary>
    internal static class Patch_ManyCats_ChunkStackBypass
    {
        private const string ChunkStackTypeName = "ManyCatsToolbox.Features.ChunkStackLimitFeature";
        private const string BypassMethodName = "ExternalStackManagerActive";

        public static void Install(Harmony harmony)
        {
            if (harmony == null)
            {
                return;
            }
            try
            {
                Type type = FindType(ChunkStackTypeName);
                if (type == null)
                {
                    return;
                }
                MethodInfo target = type.GetMethod(BypassMethodName, BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public, null, Type.EmptyTypes, null);
                if (target == null)
                {
                    Log.Warning("[MoonLightQoL] ManyCats Toolbox method not found for chunk stack enhancement: " + ChunkStackTypeName + "." + BypassMethodName);
                    return;
                }
                HarmonyMethod postfix = new HarmonyMethod(typeof(Patch_ManyCats_ChunkStackBypass).GetMethod(nameof(Postfix), BindingFlags.Static | BindingFlags.NonPublic));
                harmony.Patch(target, postfix: postfix);
            }
            catch (Exception ex)
            {
                Log.Warning("[MoonLightQoL] Could not install ManyCats Toolbox chunk stack enhancement: " + ex.Message);
            }
        }

        private static void Postfix(ref bool __result)
        {
            __result = false;
        }

        private static Type FindType(string fullName)
        {
            try
            {
                Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
                for (int i = 0; i < assemblies.Length; i++)
                {
                    Type type = assemblies[i].GetType(fullName, false);
                    if (type != null)
                    {
                        return type;
                    }
                }
            }
            catch (Exception)
            {
                // ignored
            }
            return null;
        }
    }
}
