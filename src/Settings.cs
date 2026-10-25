using System;
using System.IO;
using System.Text;
using System.Windows.Forms;
using Microsoft.Win32;

namespace TrayBin
{
    internal enum DoubleClickAction { Open, Empty, None }

    internal enum IconTheme { System, Minimal, Custom }

    // Настройки в INI рядом с exe (портативно, как у MiniBin).
    // Если туда писать нельзя (например, Program Files) — в %APPDATA%\TrayBin.
    internal sealed class Settings
    {
        public static readonly string AppDir = Path.GetDirectoryName(Application.ExecutablePath);
        public static readonly int[] UpdateChoices = { 1, 2, 5, 10, 30 };

        public DoubleClickAction DoubleClick = DoubleClickAction.Open;
        public IconTheme Theme = IconTheme.System;
        public bool Confirm = true;
        public bool Progress = true;
        public bool Sound = true;
        public int UpdateSeconds = 2;

        public string FilePath { get; private set; }

        public static string CustomIconsDir { get { return Path.Combine(AppDir, "icons"); } }

        static string PortableFile { get { return Path.Combine(AppDir, "TrayBin.ini"); } }

        static string RoamingFile
        {
            get
            {
                return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    "TrayBin", "TrayBin.ini");
            }
        }

        public static Settings Load()
        {
            var s = new Settings();
            s.FilePath = File.Exists(PortableFile) || !File.Exists(RoamingFile) ? PortableFile : RoamingFile;
            if (!File.Exists(s.FilePath)) return s;

            try
            {
                foreach (string line in File.ReadAllLines(s.FilePath, Encoding.UTF8))
                {
                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    string key = line.Substring(0, eq).Trim().ToLowerInvariant();
                    string val = line.Substring(eq + 1).Trim();
                    switch (key)
                    {
                        case "doubleclick": s.DoubleClick = ParseEnum(val, s.DoubleClick); break;
                        case "icons": s.Theme = ParseEnum(val, s.Theme); break;
                        case "confirm": s.Confirm = val != "0"; break;
                        case "progress": s.Progress = val != "0"; break;
                        case "sound": s.Sound = val != "0"; break;
                        case "updateseconds":
                            int n;
                            if (int.TryParse(val, out n)) s.UpdateSeconds = Math.Max(1, Math.Min(60, n));
                            break;
                    }
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return s;
        }

        public void Save()
        {
            var sb = new StringBuilder();
            sb.AppendLine("[TrayBin]");
            sb.AppendLine("DoubleClick=" + DoubleClick);
            sb.AppendLine("Icons=" + Theme);
            sb.AppendLine("Confirm=" + (Confirm ? 1 : 0));
            sb.AppendLine("Progress=" + (Progress ? 1 : 0));
            sb.AppendLine("Sound=" + (Sound ? 1 : 0));
            sb.AppendLine("UpdateSeconds=" + UpdateSeconds);

            if (TryWrite(FilePath, sb.ToString())) return;
            if (FilePath != RoamingFile && TryWrite(RoamingFile, sb.ToString())) FilePath = RoamingFile;
        }

        static bool TryWrite(string path, string text)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllText(path, text, Encoding.UTF8);
                return true;
            }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }

        static T ParseEnum<T>(string value, T fallback) where T : struct
        {
            T result;
            return Enum.TryParse(value, true, out result) && Enum.IsDefined(typeof(T), result) ? result : fallback;
        }
    }

    // Автозапуск через HKCU\...\Run.
    internal static class Startup
    {
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const string ValueName = "TrayBin";

        static string Command { get { return "\"" + Application.ExecutablePath + "\""; } }

        public static bool Enabled
        {
            get
            {
                using (var key = Registry.CurrentUser.OpenSubKey(RunKey))
                {
                    var value = key == null ? null : key.GetValue(ValueName) as string;
                    return string.Equals(value, Command, StringComparison.OrdinalIgnoreCase);
                }
            }
            set
            {
                using (var key = Registry.CurrentUser.CreateSubKey(RunKey))
                {
                    if (value) key.SetValue(ValueName, Command);
                    else key.DeleteValue(ValueName, false);
                }
            }
        }
    }

    // Тот же переключатель, что «Параметры значков рабочего стола» → «Корзина».
    internal static class DesktopIcon
    {
        public const string BinClsid = "{645FF040-5081-101B-9F08-00AA002F954E}";
        const string HideKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\HideDesktopIcons\";

        public static bool Visible
        {
            get
            {
                using (var key = Registry.CurrentUser.OpenSubKey(HideKey + "NewStartPanel"))
                {
                    object value = key == null ? null : key.GetValue(BinClsid);
                    return !(value is int && (int)value == 1);
                }
            }
            set
            {
                foreach (string panel in new[] { "NewStartPanel", "ClassicStartMenu" })
                {
                    using (var key = Registry.CurrentUser.CreateSubKey(HideKey + panel))
                        key.SetValue(BinClsid, value ? 0 : 1, RegistryValueKind.DWord);
                }
                // Просим Проводник перерисовать рабочий стол.
                Native.SHChangeNotify(Native.SHCNE_ASSOCCHANGED, 0, IntPtr.Zero, IntPtr.Zero);
            }
        }
    }

    internal static class SystemTheme
    {
        // Цвет панели задач (не приложений): под него подстраиваются значок и меню.
        public static bool TaskbarIsLight
        {
            get
            {
                try
                {
                    using (var key = Registry.CurrentUser.OpenSubKey(
                        @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                    {
                        object value = key == null ? null : key.GetValue("SystemUsesLightTheme");
                        return value is int && (int)value != 0;
                    }
                }
                catch (System.Security.SecurityException) { return false; }
            }
        }

        public static void ApplyToMenus(bool light)
        {
            Version v = Environment.OSVersion.Version;
            if (v.Major < 10 || v.Build < 18362) return;
            try
            {
                Native.SetPreferredAppMode(light ? Native.AppModeForceLight : Native.AppModeForceDark);
                Native.FlushMenuThemes();
            }
            catch (EntryPointNotFoundException) { }
            catch (DllNotFoundException) { }
        }
    }
}
