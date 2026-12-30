using System;
using System.Runtime.InteropServices;
using UnityEngine;

namespace JLOR.Calibration
{
    internal static class DesktopMonitor
    {
        internal static bool TryGet(out int width, out int height, out int refreshHz)
        {
            width = height = refreshHz = 0;
            try
            {
                var display = Screen.mainWindowDisplayInfo;
                double rate = display.refreshRate.value;
                if (rate > 1 && rate <= int.MaxValue)
                    refreshHz = (int)Math.Round(rate);

                // Exclusive fullscreen can replace the active desktop mode. Look up
                // the saved size for this window's monitor, retaining its live Hz.
                if (Screen.fullScreenMode == FullScreenMode.ExclusiveFullScreen)
                    return Application.platform == RuntimePlatform.WindowsPlayer &&
                           TryGetSavedSize(out width, out height);

                if (display.width <= 0 || display.height <= 0)
                    return false;

                width = display.width;
                height = display.height;
                return true;
            }
            catch (Exception ex)
            {
                Plugin.LogWarning($"Could not read the desktop display mode: {ex.Message}");
                return false;
            }
        }

        private static bool TryGetSavedSize(out int width, out int height)
        {
            width = height = 0;
            // Use the Unity UI thread's active window. Never guess the primary
            // display if the game lost focus or the monitor was disconnected.
            var window = GetActiveWindow();
            if (window == IntPtr.Zero)
                return false;

            var monitor = MonitorFromWindow(window, 0 /* MONITOR_DEFAULTTONULL */);
            var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
            if (monitor == IntPtr.Zero || !GetMonitorInfoW(monitor, ref info) || string.IsNullOrEmpty(info.Device))
                return false;

            const int EnumRegistrySettings = -2;
            var mode = new DevMode { Size = (ushort)Marshal.SizeOf<DevMode>() };
            if (!EnumDisplaySettingsW(info.Device, EnumRegistrySettings, ref mode) || mode.Width <= 0 || mode.Height <= 0)
                return false;

            width = mode.Width;
            height = mode.Height;
            return true;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct MonitorInfo
        {
            public int Size;
            public int Left, Top, Right, Bottom;
            public int WorkLeft, WorkTop, WorkRight, WorkBottom;
            public int Flags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Device;
        }

        // DEVMODEW has the same fixed layout on 32- and 64-bit Windows.
        [StructLayout(LayoutKind.Explicit, Size = 220)]
        private struct DevMode
        {
            [FieldOffset(68)] public ushort Size;
            [FieldOffset(172)] public int Width;
            [FieldOffset(176)] public int Height;
        }

        [DllImport("user32.dll")]
        private static extern IntPtr GetActiveWindow();

        [DllImport("user32.dll")]
        private static extern IntPtr MonitorFromWindow(IntPtr window, uint flags);

        [DllImport("user32.dll", ExactSpelling = true, CharSet = CharSet.Unicode)]
        private static extern bool GetMonitorInfoW(IntPtr monitor, ref MonitorInfo info);

        [DllImport("user32.dll", ExactSpelling = true, CharSet = CharSet.Unicode)]
        private static extern bool EnumDisplaySettingsW(string device, int index, ref DevMode mode);
    }
}
