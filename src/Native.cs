using System;
using System.Runtime.InteropServices;

namespace TrayBin
{
    internal static class Native
    {
        // --- Корзина ---

        // В 32-битном shellapi.h структура упакована по 1 байту, в 64-битном — нет.
        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        public struct SHQUERYRBINFO32 { public int cbSize; public long i64Size; public long i64NumItems; }

        [StructLayout(LayoutKind.Sequential)]
        public struct SHQUERYRBINFO64 { public int cbSize; public long i64Size; public long i64NumItems; }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode, EntryPoint = "SHQueryRecycleBinW")]
        public static extern int SHQueryRecycleBin32(string pszRootPath, ref SHQUERYRBINFO32 info);

        [DllImport("shell32.dll", CharSet = CharSet.Unicode, EntryPoint = "SHQueryRecycleBinW")]
        public static extern int SHQueryRecycleBin64(string pszRootPath, ref SHQUERYRBINFO64 info);

        public const uint SHERB_NOCONFIRMATION = 0x1;
        public const uint SHERB_NOPROGRESSUI = 0x2;
        public const uint SHERB_NOSOUND = 0x4;

        [DllImport("shell32.dll", CharSet = CharSet.Unicode, EntryPoint = "SHEmptyRecycleBinW")]
        public static extern int SHEmptyRecycleBin(IntPtr hwnd, string pszRootPath, uint dwFlags);

        // --- Иконки ---

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        public struct SHSTOCKICONINFO
        {
            public uint cbSize;
            public IntPtr hIcon;
            public int iSysImageIndex;
            public int iIcon;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
            public string szPath;
        }

        public const uint SIID_RECYCLER = 31;
        public const uint SIID_RECYCLERFULL = 32;
        public const uint SHGSI_ICONLOCATION = 0x0;
        public const uint SHGSI_ICON = 0x100;
        public const uint SHGSI_SMALLICON = 0x1;

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        public static extern int SHGetStockIconInfo(uint siid, uint uFlags, ref SHSTOCKICONINFO psii);

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        public static extern int SHDefExtractIcon(string pszIconFile, int iIndex, uint uFlags,
            out IntPtr phiconLarge, out IntPtr phiconSmall, uint nIconSize);

        [DllImport("user32.dll")]
        public static extern bool DestroyIcon(IntPtr hIcon);

        public const int SM_CXSMICON = 49;

        [DllImport("user32.dll")]
        public static extern int GetSystemMetrics(int nIndex);

        // --- Уведомления оболочки ---

        [StructLayout(LayoutKind.Sequential)]
        public struct SHChangeNotifyEntry
        {
            public IntPtr pidl;
            [MarshalAs(UnmanagedType.Bool)]
            public bool fRecursive;
        }

        public const int SHCNRF_InterruptLevel = 0x0001;
        public const int SHCNRF_ShellLevel = 0x0002;
        public const int SHCNRF_RecursiveInterrupt = 0x1000;
        public const int SHCNE_ALLEVENTS = 0x7FFFFFFF;
        public const int SHCNE_ASSOCCHANGED = 0x08000000;
        public const int CSIDL_BITBUCKET = 0x000A;

        [DllImport("shell32.dll")]
        public static extern uint SHChangeNotifyRegister(IntPtr hwnd, int fSources, int fEvents, int wMsg,
            int cEntries, ref SHChangeNotifyEntry pshcne);

        [DllImport("shell32.dll")]
        public static extern bool SHChangeNotifyDeregister(uint ulID);

        [DllImport("shell32.dll")]
        public static extern int SHGetSpecialFolderLocation(IntPtr hwndOwner, int nFolder, out IntPtr ppidl);

        [DllImport("shell32.dll")]
        public static extern void SHChangeNotify(int wEventId, uint uFlags, IntPtr dwItem1, IntPtr dwItem2);

        // --- Тёмное меню (недокументированные экспорты uxtheme, Windows 10 1903+) ---

        public const int AppModeForceDark = 2;
        public const int AppModeForceLight = 3;

        [DllImport("uxtheme.dll", EntryPoint = "#135")]
        public static extern int SetPreferredAppMode(int mode);

        [DllImport("uxtheme.dll", EntryPoint = "#136")]
        public static extern void FlushMenuThemes();
    }
}
