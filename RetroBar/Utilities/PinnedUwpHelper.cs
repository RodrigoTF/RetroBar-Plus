using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace RetroBar.Utilities
{
    public class PinnedUwpApp
    {
        public string DisplayName { get; set; }
        public string Aumid { get; set; }
        public ImageSource Icon { get; set; }
        public string LaunchPath => $"shell:AppsFolder\\{Aumid}";
    }

    public static class PinnedUwpHelper
    {
        private static readonly Guid IShellItemImageFactoryGuid = new("bcc18b79-ba16-442f-80c4-8a59c30c463b");
        private static readonly Guid IShellItemGuid = new("43826d1e-e718-42ee-bc55-a1e261c37bfe");

        [StructLayout(LayoutKind.Sequential)]
        private struct SIZE
        {
            public int cx;
            public int cy;
        }

        [ComImport]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        [Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b")]
        private interface IShellItemImageFactory
        {
            void GetImage(SIZE size, int flags, out IntPtr phbm);
        }

        [ComImport]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        [Guid("43826d1e-e718-42ee-bc55-a1e261c37bfe")]
        private interface IShellItem
        {
            void BindToHandler(IntPtr pbc, ref Guid bhid, ref Guid riid, out IntPtr ppv);
            void GetParent(out IShellItem ppsi);
            void GetDisplayName(uint sigdnName, [MarshalAs(UnmanagedType.LPWStr)] out string ppszName);
            void GetAttributes(uint sfgaoMask, out uint psfgaoAttribs);
            void Compare(IShellItem psi, uint hint, out int piOrder);
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = false)]
        private static extern void SHCreateItemFromParsingName(
            string pszPath,
            IntPtr pbc,
            ref Guid riid,
            [MarshalAs(UnmanagedType.Interface)] out IShellItem ppv);

        [DllImport("gdi32.dll")]
        private static extern bool DeleteObject(IntPtr hObject);

        public static List<PinnedUwpApp> GetPinnedUwpApps(int iconSize = 32)
        {
            var result = new List<PinnedUwpApp>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Taskband");
                if (key?.GetValue("Favorites") is not byte[] favBytes)
                    return result;

                string text = Encoding.Unicode.GetString(favBytes);
                foreach (Match m in Regex.Matches(text, @"[A-Za-z0-9\._-]+_[a-z0-9]{13}![A-Za-z0-9\._-]+"))
                {
                    string aumid = m.Value;
                    if (!seen.Add(aumid))
                        continue;

                    var app = LoadShellApp(aumid, iconSize);
                    if (app != null)
                        result.Add(app);
                }
            }
            catch
            {
                // Ignora falhas de leitura do registro
            }

            return result;
        }

        private static PinnedUwpApp LoadShellApp(string aumid, int iconSize)
        {
            try
            {
                string parsingName = $"shell:AppsFolder\\{aumid}";
                Guid iid = IShellItemGuid;
                SHCreateItemFromParsingName(parsingName, IntPtr.Zero, ref iid, out IShellItem item);

                item.GetDisplayName(0, out string displayName);
                ImageSource icon = null;

                if (item is IShellItemImageFactory factory)
                {
                    var size = new SIZE { cx = iconSize, cy = iconSize };
                    // 0x0 = SIIGBF_RESIZETOFIT
                    factory.GetImage(size, 0x0, out IntPtr hBitmap);
                    if (hBitmap != IntPtr.Zero)
                    {
                        try
                        {
                            icon = Imaging.CreateBitmapSourceFromHBitmap(
                                hBitmap,
                                IntPtr.Zero,
                                Int32Rect.Empty,
                                BitmapSizeOptions.FromEmptyOptions());
                            icon.Freeze();
                        }
                        finally
                        {
                            DeleteObject(hBitmap);
                        }
                    }
                }

                Marshal.ReleaseComObject(item);

                return new PinnedUwpApp
                {
                    Aumid = aumid,
                    DisplayName = string.IsNullOrWhiteSpace(displayName) ? aumid : displayName,
                    Icon = icon
                };
            }
            catch
            {
                return null;
            }
        }
    }
}
