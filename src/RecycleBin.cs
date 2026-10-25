using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace TrayBin
{
    internal static class RecycleBin
    {
        // Число объектов и общий размер корзины по всем дискам.
        public static bool Query(out long count, out long bytes)
        {
            int hr;
            if (IntPtr.Size == 8)
            {
                var info = new Native.SHQUERYRBINFO64();
                info.cbSize = Marshal.SizeOf(typeof(Native.SHQUERYRBINFO64));
                hr = Native.SHQueryRecycleBin64(null, ref info);
                count = info.i64NumItems;
                bytes = info.i64Size;
            }
            else
            {
                var info = new Native.SHQUERYRBINFO32();
                info.cbSize = Marshal.SizeOf(typeof(Native.SHQUERYRBINFO32));
                hr = Native.SHQueryRecycleBin32(null, ref info);
                count = info.i64NumItems;
                bytes = info.i64Size;
            }
            return hr == 0;
        }

        public static void Open()
        {
            Process.Start("explorer.exe", "shell:RecycleBinFolder");
        }

        // Блокирует поток до конца очистки (включая окно подтверждения), поэтому зовётся из отдельного STA-потока.
        public static int Empty(bool confirm, bool progress, bool sound)
        {
            uint flags = 0;
            if (!confirm) flags |= Native.SHERB_NOCONFIRMATION;
            if (!progress) flags |= Native.SHERB_NOPROGRESSUI;
            if (!sound) flags |= Native.SHERB_NOSOUND;
            return Native.SHEmptyRecycleBin(IntPtr.Zero, null, flags);
        }
    }

    // Мгновенные уведомления оболочки об изменениях корзины.
    // Если подписаться не вышло, состояние всё равно обновляется таймером.
    internal sealed class ShellChangeWatcher : NativeWindow, IDisposable
    {
        const int WM_SHELLNOTIFY = 0x0400 + 0x101;
        static readonly IntPtr HWND_MESSAGE = new IntPtr(-3);

        uint registration;

        public event EventHandler Changed;

        public ShellChangeWatcher()
        {
            CreateHandle(new CreateParams { Parent = HWND_MESSAGE });

            IntPtr pidl;
            if (Native.SHGetSpecialFolderLocation(IntPtr.Zero, Native.CSIDL_BITBUCKET, out pidl) != 0)
                return;
            try
            {
                var entry = new Native.SHChangeNotifyEntry { pidl = pidl, fRecursive = true };
                registration = Native.SHChangeNotifyRegister(Handle,
                    Native.SHCNRF_ShellLevel | Native.SHCNRF_InterruptLevel | Native.SHCNRF_RecursiveInterrupt,
                    Native.SHCNE_ALLEVENTS, WM_SHELLNOTIFY, 1, ref entry);
                if (registration == 0)
                    registration = Native.SHChangeNotifyRegister(Handle, Native.SHCNRF_ShellLevel,
                        Native.SHCNE_ALLEVENTS, WM_SHELLNOTIFY, 1, ref entry);
            }
            finally
            {
                Marshal.FreeCoTaskMem(pidl);
            }
        }

        public bool IsSubscribed { get { return registration != 0; } }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_SHELLNOTIFY)
            {
                var handler = Changed;
                if (handler != null) handler(this, EventArgs.Empty);
                return;
            }
            base.WndProc(ref m);
        }

        public void Dispose()
        {
            if (registration != 0)
            {
                Native.SHChangeNotifyDeregister(registration);
                registration = 0;
            }
            DestroyHandle();
        }
    }
}
