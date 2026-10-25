using System;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace TrayBin
{
    internal sealed class IconPair : IDisposable
    {
        public readonly Icon Empty;
        public readonly Icon Full;

        public IconPair(Icon empty, Icon full)
        {
            Empty = empty;
            Full = full;
        }

        public void Dispose()
        {
            Empty.Dispose();
            Full.Dispose();
        }
    }

    internal static class IconFactory
    {
        public const string CustomEmptyFile = "empty.ico";
        public const string CustomFullFile = "full.ico";

        // Размер значка в трее с учётом масштаба экрана: 16 при 100%, 20 при 125%, 24 при 150%...
        public static int TraySize
        {
            get { return Math.Max(16, Native.GetSystemMetrics(Native.SM_CXSMICON)); }
        }

        public static bool CustomIconsExist()
        {
            return File.Exists(Path.Combine(Settings.CustomIconsDir, CustomEmptyFile))
                && File.Exists(Path.Combine(Settings.CustomIconsDir, CustomFullFile));
        }

        public static IconPair Create(IconTheme theme, bool taskbarLight, int size)
        {
            Icon empty = null, full = null;
            try
            {
                switch (theme)
                {
                    case IconTheme.Minimal:
                        Color color = taskbarLight ? Color.FromArgb(0x1C, 0x1C, 0x1C) : Color.White;
                        empty = Painted(size, color, false);
                        full = Painted(size, color, true);
                        break;
                    case IconTheme.Custom:
                        empty = new Icon(Path.Combine(Settings.CustomIconsDir, CustomEmptyFile), size, size);
                        full = new Icon(Path.Combine(Settings.CustomIconsDir, CustomFullFile), size, size);
                        break;
                    default:
                        empty = LoadSystem("empty", Native.SIID_RECYCLER, size);
                        full = LoadSystem("full", Native.SIID_RECYCLERFULL, size);
                        break;
                }
            }
            catch (Exception)
            {
                // Битый или отсутствующий .ico — откатываемся на системные иконки ниже.
            }

            if (empty == null || full == null)
            {
                DisposeAll(empty, full);
                empty = LoadSystem("empty", Native.SIID_RECYCLER, size);
                full = LoadSystem("full", Native.SIID_RECYCLERFULL, size);
            }
            if (empty == null || full == null)
            {
                DisposeAll(empty, full);
                empty = Painted(size, Color.White, false);
                full = Painted(size, Color.White, true);
            }
            return new IconPair(empty, full);
        }

        static Icon Painted(int size, Color color, bool full)
        {
            using (var bmp = IconPainter.DrawBin(size, color, full)) return IconPainter.ToIcon(bmp);
        }

        // Те же значки, что у корзины на рабочем столе (учитывает, если их меняли в «Параметрах значков»),
        // иначе — стандартные значки оболочки.
        static Icon LoadSystem(string state, uint stockId, int size)
        {
            string[] keys =
            {
                @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\CLSID\" + DesktopIcon.BinClsid + @"\DefaultIcon",
                @"HKEY_CLASSES_ROOT\CLSID\" + DesktopIcon.BinClsid + @"\DefaultIcon",
            };
            foreach (string key in keys)
            {
                string location = null;
                try { location = Registry.GetValue(key, state, null) as string; }
                catch (System.Security.SecurityException) { }
                Icon icon = ExtractFromLocation(location, size);
                if (icon != null) return icon;
            }

            var info = new Native.SHSTOCKICONINFO();
            info.cbSize = (uint)Marshal.SizeOf(typeof(Native.SHSTOCKICONINFO));
            if (Native.SHGetStockIconInfo(stockId, Native.SHGSI_ICONLOCATION, ref info) == 0)
            {
                Icon icon = Extract(info.szPath, info.iIcon, size);
                if (icon != null) return icon;
            }

            info = new Native.SHSTOCKICONINFO();
            info.cbSize = (uint)Marshal.SizeOf(typeof(Native.SHSTOCKICONINFO));
            if (Native.SHGetStockIconInfo(stockId, Native.SHGSI_ICON | Native.SHGSI_SMALLICON, ref info) == 0
                && info.hIcon != IntPtr.Zero)
                return TakeOwnership(info.hIcon);
            return null;
        }

        // "%SystemRoot%\System32\imageres.dll,-55" → файл и индекс (отрицательный = ID ресурса).
        static Icon ExtractFromLocation(string location, int size)
        {
            if (string.IsNullOrEmpty(location)) return null;
            location = Environment.ExpandEnvironmentVariables(location.Trim().Trim('"'));
            int index = 0;
            int comma = location.LastIndexOf(',');
            if (comma > 0 && int.TryParse(location.Substring(comma + 1).Trim(), out index))
                location = location.Substring(0, comma);
            return Extract(location.Trim().Trim('"'), index, size);
        }

        static Icon Extract(string file, int index, int size)
        {
            if (string.IsNullOrEmpty(file)) return null;
            IntPtr large, small;
            uint packed = ((uint)size << 16) | (uint)size;
            if (Native.SHDefExtractIcon(file, index, 0, out large, out small, packed) != 0) return null;
            if (small != IntPtr.Zero) Native.DestroyIcon(small);
            return large == IntPtr.Zero ? null : TakeOwnership(large);
        }

        static Icon TakeOwnership(IntPtr handle)
        {
            using (var borrowed = Icon.FromHandle(handle))
            {
                var copy = (Icon)borrowed.Clone();
                Native.DestroyIcon(handle);
                return copy;
            }
        }

        static void DisposeAll(params Icon[] icons)
        {
            foreach (var icon in icons)
                if (icon != null) icon.Dispose();
        }
    }
}
