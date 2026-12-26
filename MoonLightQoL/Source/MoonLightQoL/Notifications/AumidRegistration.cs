using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text;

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
        private static readonly Guid PersistFileInterfaceId = new Guid("0000010B-0000-0000-C000-000000000046");

        private const int ClsContextInprocServer = 1;

        public static bool EnsureRegistered(string aumid, string executablePath, string shortcutFileName = ShortcutFileName)
        {
            if (!OperatingSystem.IsWindows())
            {
                return false;
            }
            if (string.IsNullOrWhiteSpace(aumid) || string.IsNullOrWhiteSpace(executablePath))
            {
                return false;
            }

            try
            {
                string startMenuDirectory = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    "Microsoft",
                    "Windows",
                    "Start Menu",
                    "Programs");
                Directory.CreateDirectory(startMenuDirectory);

                string fileName = string.IsNullOrWhiteSpace(shortcutFileName) ? ShortcutFileName : shortcutFileName;
                string shortcutPath = Path.Combine(startMenuDirectory, fileName);
                CreateShortcutViaShellLink(shortcutPath, executablePath);
                SetAppUserModelId(shortcutPath, aumid);
                return true;
            }
            catch
            {
                return false;
            }
        }

        [SupportedOSPlatform("windows")]
        private static void CreateShortcutViaShellLink(string shortcutPath, string executablePath)
        {
            if (File.Exists(shortcutPath))
            {
                File.Delete(shortcutPath);
            }

            Guid shellLinkInterfaceId = ShellLinkInterfaceId;
            Guid shellLinkClassId = ShellLinkClassId;
            int result = CoCreateInstance(
                ref shellLinkClassId,
                IntPtr.Zero,
                ClsContextInprocServer,
                ref shellLinkInterfaceId,
                out IntPtr shellLinkPointer);
            if (result != 0)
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

                    Guid persistFileInterfaceId = PersistFileInterfaceId;
                    int queryResult = Marshal.QueryInterface(shellLinkPointer, in persistFileInterfaceId, out IntPtr persistFilePointer);
                    if (queryResult != 0)
                    {
                        throw new COMException("QueryInterface(IPersistFile) failed: 0x" + queryResult.ToString("X8"));
                    }

                    try
                    {
                        IPersistFile persistFile = (IPersistFile)Marshal.GetObjectForIUnknown(persistFilePointer);
                        try
                        {
                            persistFile.Save(shortcutPath, true);
                        }
                        finally
                        {
                            Marshal.FinalReleaseComObject(persistFile);
                        }
                    }
                    finally
                    {
                        Marshal.Release(persistFilePointer);
                    }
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
            if (result != 0)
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

                    PropVariant value;
                    value.type = (short)VarEnum.VT_LPWSTR;
                    value.pointer = Marshal.StringToCoTaskMemUni(aumid);
                    try
                    {
                        propertyStore.SetValue(ref propertyKey, ref value);
                        propertyStore.Commit();
                    }
                    finally
                    {
                        Marshal.FreeCoTaskMem(value.pointer);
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

    [StructLayout(LayoutKind.Explicit)]
    internal struct PropVariant
    {
        [FieldOffset(0)] public short type;
        [FieldOffset(8)] public IntPtr pointer;
    }
}
