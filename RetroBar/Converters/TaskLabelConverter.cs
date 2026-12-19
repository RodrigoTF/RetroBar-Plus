using ManagedShell.Interop;
using RetroBar.Utilities;
using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Windows.Data;

namespace RetroBar.Converters
{
    public class TaskLabelConverter : IMultiValueConverter
    {
        private static readonly ConcurrentDictionary<string, string> AppNameCache = new ConcurrentDictionary<string, string>();

        public object Convert(object[] values, Type targetType, object parameter, System.Globalization.CultureInfo culture)
        {
            if (values.Length < 3 ||
                !(values[0] is string title &&
                  values[1] is int progressValue &&
                  values[2] is NativeMethods.TBPFLAG progressState))
            {
                return Binding.DoNothing;
            }

            string winFileName = values.Length >= 4 ? values[3] as string : null;
            string displayName = Settings.Instance.CombineTaskbarButtons ? GetFriendlyAppName(winFileName, title) : title;

            if (progressState == NativeMethods.TBPFLAG.TBPF_NOPROGRESS ||
                progressState == NativeMethods.TBPFLAG.TBPF_INDETERMINATE ||
                progressValue < 0)
            {
                return displayName;
            }

            return $"[{Math.Floor(progressValue / 65534.0 * 100)}%] {displayName}";
        }

        private static string GetFriendlyAppName(string filePath, string fallbackTitle)
        {
            if (string.IsNullOrWhiteSpace(filePath))
                return fallbackTitle;

            return AppNameCache.GetOrAdd(filePath.ToLowerInvariant(), _ =>
            {
                try
                {
                    if (File.Exists(filePath))
                    {
                        var info = FileVersionInfo.GetVersionInfo(filePath);
                        if (!string.IsNullOrWhiteSpace(info.FileDescription))
                            return info.FileDescription;
                        if (!string.IsNullOrWhiteSpace(info.ProductName))
                            return info.ProductName;
                    }
                    return Path.GetFileNameWithoutExtension(filePath);
                }
                catch
                {
                    return fallbackTitle;
                }
            });
        }

        public object[] ConvertBack(object value, Type[] targetTypes, object parameter, System.Globalization.CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }
}

