using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text;
using System.Threading;

namespace MoonLightQoL.Notifications
{
    /// <summary>
    /// 为无打包桌面应用注册 AUMID（AppUserModelID）。
    /// Windows 10/11 上未注册 AUMID 的应用发送的 Toast 会被静默丢弃，
    /// 因此需要在开始菜单创建快捷方式并写入 AUMID 属性。
    /// </summary>
    internal static class AumidRegistration
    {
        public const string AppUserModelId = "RimWorld.MoonLightQoL";
        public const string ShortcutFileName = "RimWorld MoonLight QoL.lnk";

        private static readonly Guid AppUserModelIdKey = new Guid("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3");
        private const int AppUserModelIdPropertyId = 5;

        private static readonly Guid ShellLinkClassId = new Guid("00021401-0000-0000-C000-000000000046");
        private static readonly Guid ShellLinkInterfaceId = new Guid("000214F9-0000-0000-C000-000000000046");

        private const int ClsContextInprocServer = 1;

        public static bool EnsureRegistered(string aumid, string executablePath, out string error, string shortcutFileName = ShortcutFileName)
        {
            error = string.Empty;
            if (!OperatingSystem.IsWindows())
            {
                error = "AUMID registration is only supported on Windows.";
                return false;
            }
            if (string.IsNullOrWhiteSpace(aumid))
            {
                error = "AUMID is empty.";
                return false;
            }
            if (string.IsNullOrWhiteSpace(executablePath))
            {
                error = "Executable path is empty.";
                return false;
            }

            try
            {
                string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
                if (string.IsNullOrWhiteSpace(appData))
                {
                    error = "ApplicationData path is unavailable.";
                    return false;
                }
                string startMenuDirectory = Path.Combine(appData, "Microsoft", "Windows", "Start Menu", "Programs");
                Directory.CreateDirectory(startMenuDirectory);

                string fileName = string.IsNullOrWhiteSpace(shortcutFileName) ? ShortcutFileName : shortcutFileName;
                string shortcutPath = Path.Combine(startMenuDirectory, fileName);
                bool ok = false;
                string threadError = string.Empty;
                Action registerAction = () =>
                {
                    ok = RegisterShortcutCore(startMenuDirectory, fileName, shortcutPath, aumid, executablePath, out threadError);
                };
                if (Thread.CurrentThread.GetApartmentState() == ApartmentState.STA)
                {
                    registerAction();
                }
                else
                {
                    Thread sta = new Thread(() => registerAction())
                    {
                        IsBackground = true,
                        Name = "MoonLightQoL-AUMID-STA"
                    };
                    sta.SetApartmentState(ApartmentState.STA);
                    sta.Start();
                    if (!sta.Join(5000))
                    {
                        error = "Timed out registering AUMID shortcut on STA thread.";
                        return false;
                    }
                }
                error = threadError;
                return ok;
            }
            catch (Exception exception)
            {
                error = exception.Message;
                return false;
            }
        }

        [SupportedOSPlatform("windows")]
        private static bool RegisterShortcutCore(
            string startMenuDirectory,
            string fileName,
            string shortcutPath,
            string aumid,
            string executablePath,
            out string error)
        {
            error = string.Empty;
            try
            {
                if (File.Exists(shortcutPath)
                    && VerifyAppUserModelId(shortcutPath, aumid, out _)
                    && VerifyShortcutTargetPath(shortcutPath, executablePath))
                {
                    return true;
                }
                string tempFileName = Path.GetFileNameWithoutExtension(fileName)
                    + ".tmp-" + Environment.ProcessId + "-" + Environment.TickCount64 + ".lnk";
                string tempShortcutPath = Path.Combine(startMenuDirectory, tempFileName);
                try
                {
                    if (File.Exists(tempShortcutPath))
                    {
                        File.Delete(tempShortcutPath);
                    }
                    CreateShortcutViaShellLink(tempShortcutPath, executablePath);
                    SetAppUserModelId(tempShortcutPath, aumid);
                    if (!VerifyAppUserModelId(tempShortcutPath, aumid, out string verifyError))
                    {
                        throw new InvalidOperationException("AUMID verification failed: " + verifyError);
                    }
                    ReplaceShortcutFile(tempShortcutPath, shortcutPath);
                    return true;
                }
                finally
                {
                    try
                    {
                        if (File.Exists(tempShortcutPath))
                        {
                            File.Delete(tempShortcutPath);
                        }
                    }
                    catch
                    {
                        // 临时文件清理失败不影响已有有效快捷方式。
                    }
                }
            }
            catch (Exception exception)
            {
                error = exception.Message;
                return false;
            }
        }

        [SupportedOSPlatform("windows")]
        private static bool VerifyShortcutTargetPath(string shortcutPath, string expectedExecutablePath)
        {
            Guid shellLinkInterfaceId = ShellLinkInterfaceId;
            Guid shellLinkClassId = ShellLinkClassId;
            int result = CoCreateInstance(
                ref shellLinkClassId,
                IntPtr.Zero,
                ClsContextInprocServer,
                ref shellLinkInterfaceId,
                out IntPtr shellLinkPointer);
            if (result < 0 || shellLinkPointer == IntPtr.Zero)
            {
                return false;
            }
            try
            {
                IShellLinkW shellLink = (IShellLinkW)Marshal.GetObjectForIUnknown(shellLinkPointer);
                try
                {
                    IPersistFile persistFile = (IPersistFile)shellLink;
                    persistFile.Load(shortcutPath, 0);
                    StringBuilder path = new StringBuilder(1024);
                    shellLink.GetPath(path, path.Capacity, IntPtr.Zero, 0);
                    string actual = path.ToString().Trim();
                    return !string.IsNullOrEmpty(actual)
                        && string.Equals(actual, expectedExecutablePath.Trim(), StringComparison.OrdinalIgnoreCase);
                }
                finally
                {
                    Marshal.FinalReleaseComObject(shellLink);
                }
            }
            catch
            {
                return false;
            }
            finally
            {
                Marshal.Release(shellLinkPointer);
            }
        }

        [SupportedOSPlatform("windows")]
        private static void ReplaceShortcutFile(string tempShortcutPath, string shortcutPath)
        {
            if (File.Exists(shortcutPath))
            {
                try
                {
                    File.Replace(tempShortcutPath, shortcutPath, null, true);
                    return;
                }
                catch (IOException)
                {
                    // 某些文件系统不支持 Replace 时退回同目录覆盖移动；失败会保留旧快捷方式。
                }
                catch (PlatformNotSupportedException)
                {
                }
            }
            File.Move(tempShortcutPath, shortcutPath, true);
        }

        [SupportedOSPlatform("windows")]
        private static void CreateShortcutViaShellLink(string shortcutPath, string executablePath)
        {
            Guid shellLinkInterfaceId = ShellLinkInterfaceId;
            Guid shellLinkClassId = ShellLinkClassId;
            int result = CoCreateInstance(
                ref shellLinkClassId,
                IntPtr.Zero,
                ClsContextInprocServer,
                ref shellLinkInterfaceId,
                out IntPtr shellLinkPointer);
            if (result < 0 || shellLinkPointer == IntPtr.Zero)
            {
                throw new COMException("CoCreateInstance(ShellLink) failed: 0x" + result.ToString("X8"));
            }

            try
            {
                IShellLinkW shellLink = (IShellLinkW)Marshal.GetObjectForIUnknown(shellLinkPointer);
                try
                {
                    shellLink.SetPath(executablePath);
                    string workingDirectory = Path.GetDirectoryName(executablePath);
                    if (!string.IsNullOrEmpty(workingDirectory))
                    {
                        shellLink.SetWorkingDirectory(workingDirectory);
                    }
                    shellLink.SetDescription("MoonLight QoL for RimWorld");
                    shellLink.SetIconLocation(executablePath, 0);

                    // Shell Link 对象同时实现 IShellLinkW 与 IPersistFile；直接转换共用同一 RCW，避免二次释放共享引用。
                    IPersistFile persistFile = (IPersistFile)shellLink;
                    persistFile.Save(shortcutPath, true);
                }
                finally
                {
                    Marshal.FinalReleaseComObject(shellLink);
                }
            }
            finally
            {
                Marshal.Release(shellLinkPointer);
            }
        }

        [SupportedOSPlatform("windows")]
        private static void SetAppUserModelId(string shortcutPath, string aumid)
        {
            Guid propertyStoreInterfaceId = typeof(IPropertyStore).GUID;
            const int gpsReadWrite = 2;
            int result = SHGetPropertyStoreFromParsingName(
                shortcutPath,
                IntPtr.Zero,
                gpsReadWrite,
                ref propertyStoreInterfaceId,
                out IntPtr storePointer);
            if (result < 0 || storePointer == IntPtr.Zero)
            {
                throw new COMException("SHGetPropertyStoreFromParsingName failed: 0x" + result.ToString("X8"));
            }

            try
            {
                IPropertyStore propertyStore = (IPropertyStore)Marshal.GetObjectForIUnknown(storePointer);
                try
                {
                    PropertyKey propertyKey = new PropertyKey
                    {
                        formatId = AppUserModelIdKey,
                        propertyId = AppUserModelIdPropertyId
                    };

                    PropVariant value = default;
                    value.type = (short)VarEnum.VT_LPWSTR;
                    value.pointer = Marshal.StringToCoTaskMemUni(aumid);
                    try
                    {
                        propertyStore.SetValue(ref propertyKey, ref value);
                        propertyStore.Commit();
                    }
                    finally
                    {
                        PropVariantClear(ref value);
                    }
                }
                finally
                {
                    Marshal.FinalReleaseComObject(propertyStore);
                }
            }
            finally
            {
                Marshal.Release(storePointer);
            }
        }

        [SupportedOSPlatform("windows")]
        private static bool VerifyAppUserModelId(string shortcutPath, string expectedAumid, out string error)
        {
            error = string.Empty;
            Guid propertyStoreInterfaceId = typeof(IPropertyStore).GUID;
            int result = SHGetPropertyStoreFromParsingName(
                shortcutPath,
                IntPtr.Zero,
                0,
                ref propertyStoreInterfaceId,
                out IntPtr storePointer);
            if (result < 0 || storePointer == IntPtr.Zero)
            {
                error = "SHGetPropertyStoreFromParsingName failed: 0x" + result.ToString("X8");
                return false;
            }

            try
            {
                IPropertyStore propertyStore = (IPropertyStore)Marshal.GetObjectForIUnknown(storePointer);
                try
                {
                    PropertyKey propertyKey = new PropertyKey
                    {
                        formatId = AppUserModelIdKey,
                        propertyId = AppUserModelIdPropertyId
                    };
                    PropVariant storedValue = default;
                    propertyStore.GetValue(ref propertyKey, out storedValue);
                    try
                    {
                        if (storedValue.type != (short)VarEnum.VT_LPWSTR || storedValue.pointer == IntPtr.Zero)
                        {
                            error = "AppUserModelID property is missing or has an unexpected type.";
                            return false;
                        }
                        string actualAumid = Marshal.PtrToStringUni(storedValue.pointer) ?? string.Empty;
                        if (!string.Equals(actualAumid, expectedAumid, StringComparison.Ordinal))
                        {
                            error = "AppUserModelID property does not match the expected value.";
                            return false;
                        }
                        return true;
                    }
                    finally
                    {
                        PropVariantClear(ref storedValue);
                    }
                }
                finally
                {
                    Marshal.FinalReleaseComObject(propertyStore);
                }
            }
            finally
            {
                Marshal.Release(storePointer);
            }
        }

        [DllImport("ole32.dll")]
        private static extern int PropVariantClear(ref PropVariant value);

        [DllImport("ole32.dll")]
        private static extern int CoCreateInstance(
            ref Guid classId,
            IntPtr outerUnknown,
            int context,
            ref Guid interfaceId,
            out IntPtr instance);

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        private static extern int SHGetPropertyStoreFromParsingName(
            string path,
            IntPtr bindingContext,
            int flags,
            ref Guid riid,
            out IntPtr propertyStore);
    }

    [ComImport]
    [Guid("000214F9-0000-0000-C000-000000000046")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IShellLinkW
    {
        void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder path, int maxChars, IntPtr fileData, uint flags);
        void GetIDList(out IntPtr idList);
        void SetIDList(IntPtr idList);
        void GetDescription([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder name, int maxChars);
        void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string name);
        void GetWorkingDirectory([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder directory, int maxChars);
        void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string directory);
        void GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder arguments, int maxChars);
        void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string arguments);
        void GetHotkey(out ushort hotkey);
        void SetHotkey(ushort hotkey);
        void GetShowCmd(out int showCommand);
        void SetShowCmd(int showCommand);
        void GetIconLocation([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder iconPath, int maxChars, out int iconIndex);
        void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string iconPath, int iconIndex);
        void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string pathRelative, uint reserved);
        void Resolve(IntPtr windowHandle, uint flags);
        void SetPath([MarshalAs(UnmanagedType.LPWStr)] string path);
    }

    [ComImport]
    [Guid("0000010B-0000-0000-C000-000000000046")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IPersistFile
    {
        void GetClassID(out Guid classId);
        [PreserveSig]
        int IsDirty();
        void Load([MarshalAs(UnmanagedType.LPWStr)] string fileName, uint mode);
        void Save([MarshalAs(UnmanagedType.LPWStr)] string fileName, [MarshalAs(UnmanagedType.Bool)] bool remember);
        void SaveCompleted([MarshalAs(UnmanagedType.LPWStr)] string fileName);
        void GetCurFile([Out, MarshalAs(UnmanagedType.LPWStr)] out string fileName);
    }

    [ComImport]
    [Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IPropertyStore
    {
        void GetCount(out uint count);
        void GetAt(uint index, out PropertyKey key);
        void GetValue(ref PropertyKey key, out PropVariant value);
        void SetValue(ref PropertyKey key, ref PropVariant value);
        void Commit();
    }

    [StructLayout(LayoutKind.Sequential, Pack = 4)]
    internal struct PropertyKey
    {
        public Guid formatId;
        public int propertyId;
    }

    [StructLayout(LayoutKind.Explicit, Size = 24)]
    internal struct PropVariant
    {
        [FieldOffset(0)] public short type;
        [FieldOffset(8)] public IntPtr pointer;
    }
}
