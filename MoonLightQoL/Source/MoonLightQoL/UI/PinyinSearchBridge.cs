using System;
using System.Reflection;

namespace MoonLightQoL.UI
{
    /// <summary>
    /// 对可选模组「快速拼音搜索」（assssssqwww.PinYinSearchFast，Workshop 3669093019）的零硬依赖反射桥接：
    /// 查找 PinYinSearchFast.SearchHelper.TrySearch(string text, string query) 并缓存强类型委托，
    /// 未安装或异常时平滑退化为 false（调用方继续使用普通文本匹配）。
    /// </summary>
    internal static class PinyinSearchBridge
    {
        private const string HelperTypeName = "PinYinSearchFast.SearchHelper";
        private const string MethodName = "TrySearch";

        private static bool initialized;
        private static bool exceptionWarned;
        private static int consecutiveErrors;
        private static float circuitOpenUntilUnscaledTime;
        private static Func<string, string, bool> trySearch;

        public static bool IsAvailable
        {
            get
            {
                EnsureInitialized();
                return trySearch != null;
            }
        }

        public static bool TrySearch(string text, string query)
        {
            if (string.IsNullOrEmpty(text) || string.IsNullOrEmpty(query))
            {
                return false;
            }
            if (UnityEngine.Time.unscaledTime < circuitOpenUntilUnscaledTime)
            {
                return false;
            }
            EnsureInitialized();
            Func<string, string, bool> search = trySearch;
            if (search == null)
            {
                return false;
            }
            try
            {
                bool matched = search(text, query);
                consecutiveErrors = 0;
                return matched;
            }
            catch (Exception ex)
            {
                consecutiveErrors++;
                if (consecutiveErrors >= 5)
                {
                    circuitOpenUntilUnscaledTime = UnityEngine.Time.unscaledTime + 30f;
                    consecutiveErrors = 0;
                    Verse.Log.Warning("[MoonLightQoL] PinyinSearchFast.TrySearch failed repeatedly; pausing calls for 30s: " + ex.Message);
                }
                else if (!exceptionWarned)
                {
                    exceptionWarned = true;
                    Verse.Log.Warning("[MoonLightQoL] PinyinSearchFast.TrySearch failed once; continuing with default matching: " + ex.Message);
                }
                return false;
            }
        }

        private static void EnsureInitialized()
        {
            if (initialized)
            {
                return;
            }
            initialized = true;
            try
            {
                Type helperType = FindHelperType();
                if (helperType == null)
                {
                    return;
                }
                MethodInfo method = helperType.GetMethod(
                    MethodName,
                    BindingFlags.Public | BindingFlags.Static,
                    null,
                    new[] { typeof(string), typeof(string) },
                    null);
                if (method == null || method.ReturnType != typeof(bool))
                {
                    return;
                }
                trySearch = Delegate.CreateDelegate(typeof(Func<string, string, bool>), method) as Func<string, string, bool>;
            }
            catch (Exception)
            {
                trySearch = null;
            }
        }

        private static Type FindHelperType()
        {
            Assembly[] assemblies;
            try
            {
                assemblies = AppDomain.CurrentDomain.GetAssemblies();
            }
            catch (Exception)
            {
                return null;
            }
            for (int i = 0; i < assemblies.Length; i++)
            {
                Assembly assembly = assemblies[i];
                if (assembly == null)
                {
                    continue;
                }
                try
                {
                    Type type = assembly.GetType(HelperTypeName, false);
                    if (type != null)
                    {
                        return type;
                    }
                }
                catch (Exception)
                {
                    // 忽略无法反射的动态程序集
                }
            }
            return null;
        }
    }
}
