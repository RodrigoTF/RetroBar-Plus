using System;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace RetroBar.Utilities
{
    internal static class TaskbarAlignmentHelper
    {
        private const string RegPath = @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced";
        private const string ValueName = "TaskbarAl";
        private const int HWND_BROADCAST = 0xffff;
        private const uint WM_SETTINGCHANGE = 0x001A;
        private const uint SMTO_ABORTIFHUNG = 0x0002;

        private static int? _originalAlignment;
        private static bool _hasChanged;

        [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Auto)]
        private static extern IntPtr SendMessageTimeout(
            IntPtr hWnd, uint Msg, UIntPtr wParam, string lParam,
            uint fuFlags, uint uTimeout, out UIntPtr lpdwResult);

        private static void NotifyShell()
        {
            SendMessageTimeout((IntPtr)HWND_BROADCAST, WM_SETTINGCHANGE, UIntPtr.Zero, "TraySettings",
                SMTO_ABORTIFHUNG, 1000, out _);
        }

        public static void SetLeftIfWindows11()
        {
            if (Environment.OSVersion.Version.Build < 22000)
                return;

            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(RegPath, writable: true);
                if (key == null)
                    return;

                var current = key.GetValue(ValueName);
                _originalAlignment = current is int val ? val : 1;

                if (_originalAlignment != 0)
                {
                    key.SetValue(ValueName, 0, RegistryValueKind.DWord);
                    _hasChanged = true;
                    NotifyShell();
                }
            }
            catch
            {
            }
        }

        public static void RestoreOriginal()
        {
            if (!_hasChanged || !_originalAlignment.HasValue)
                return;

            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(RegPath, writable: true);
                key?.SetValue(ValueName, _originalAlignment.Value, RegistryValueKind.DWord);
                _hasChanged = false;
                NotifyShell();
            }
            catch
            {
            }
        }
    }
}
