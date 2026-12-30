using System;
using System.Runtime.InteropServices;

namespace MoonLightQoL.Notifications
{
    internal static class WindowFocusHelper
    {
        public static bool IsGameWindowFocused()
        {
            if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
                return true;
            }

            try
            {
                IntPtr foreground = GetForegroundWindow();
                if (foreground == IntPtr.Zero)
                {
                    return false;
                }
                if (!IsWindowVisible(foreground) || IsIconic(foreground))
                {
                    return false;
                }
                GetWindowThreadProcessId(foreground, out uint processId);
                return processId == (uint)Environment.ProcessId;
            }
            catch
            {
                return false;
            }
        }

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr windowHandle, out uint processId);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool IsIconic(IntPtr windowHandle);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool IsWindowVisible(IntPtr windowHandle);
    }
}
