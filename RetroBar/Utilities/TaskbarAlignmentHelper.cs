using System;
using Microsoft.Win32;

namespace RetroBar.Utilities
{
    internal static class TaskbarAlignmentHelper
    {
        private const string RegPath = @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced";
        private const string ValueName = "TaskbarAl";
        private static int? _originalAlignment;
        private static bool _hasChanged;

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
                }
            }
            catch
            {
                // Ignora caso o Registro esteja bloqueado por política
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
            }
            catch
            {
            }
        }
    }
}
