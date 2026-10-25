using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace TrayBin
{
    internal sealed class TrayApp : ApplicationContext
    {
        const string AppName = "TrayBin";
        static readonly CultureInfo Ru = new CultureInfo("ru-RU");

        readonly Settings settings = Settings.Load();
        readonly WindowsFormsSynchronizationContext ui = new WindowsFormsSynchronizationContext();
        readonly NotifyIcon tray = new NotifyIcon();
        readonly System.Windows.Forms.Timer pollTimer = new System.Windows.Forms.Timer();
        readonly System.Windows.Forms.Timer debounceTimer = new System.Windows.Forms.Timer();
        readonly ShellChangeWatcher watcher = new ShellChangeWatcher();

        IconPair icons;
        bool taskbarLight;
        bool isFull;
        long itemCount, totalBytes;
        bool querying, queryAgain, emptying;

        MenuItem miInfo, miOpen, miEmpty, miConfirm, miProgress, miSound, miStartup, miDesktop;
        MenuItem[] miDoubleClick, miTheme, miUpdate;

        public TrayApp()
        {
            taskbarLight = SystemTheme.TaskbarIsLight;
            SystemTheme.ApplyToMenus(taskbarLight);
            icons = IconFactory.Create(settings.Theme, taskbarLight, IconFactory.TraySize);

            // Первый опрос синхронно, чтобы значок сразу появился в правильном состоянии.
            long count, bytes;
            if (!RecycleBin.Query(out count, out bytes)) count = bytes = 0;

            tray.ContextMenu = BuildMenu();
            tray.MouseDoubleClick += OnDoubleClick;
            Apply(count, bytes, true);
            tray.Visible = true;

            debounceTimer.Interval = 250;
            debounceTimer.Tick += delegate { debounceTimer.Stop(); Refresh(); };
            watcher.Changed += delegate { debounceTimer.Stop(); debounceTimer.Start(); };

            pollTimer.Interval = settings.UpdateSeconds * 1000;
            pollTimer.Tick += delegate { Refresh(); };
            pollTimer.Start();

            SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;
        }

        ContextMenu BuildMenu()
        {
            miInfo = new MenuItem("") { Enabled = false };
            miOpen = new MenuItem("Открыть корзину", delegate { OpenBin(); });
            miEmpty = new MenuItem("Очистить корзину", delegate { EmptyBin(); });

            miDoubleClick = new[]
            {
                Radio("Открыть корзину", delegate { SetDoubleClick(DoubleClickAction.Open); }),
                Radio("Очистить корзину", delegate { SetDoubleClick(DoubleClickAction.Empty); }),
                Radio("Ничего не делать", delegate { SetDoubleClick(DoubleClickAction.None); }),
            };

            miTheme = new[]
            {
                Radio("Как на рабочем столе", delegate { SetTheme(IconTheme.System); }),
                Radio("Минимализм (под цвет панели задач)", delegate { SetTheme(IconTheme.Minimal); }),
                Radio("Свои иконки из папки icons", delegate { SetTheme(IconTheme.Custom); }),
            };
            var themeMenu = new MenuItem("Значок в трее");
            themeMenu.MenuItems.AddRange(miTheme);
            themeMenu.MenuItems.Add("-");
            themeMenu.MenuItems.Add("Открыть папку icons", delegate { OpenIconsFolder(); });

            miUpdate = new MenuItem[Settings.UpdateChoices.Length];
            for (int i = 0; i < miUpdate.Length; i++)
            {
                int seconds = Settings.UpdateChoices[i];
                miUpdate[i] = Radio(seconds + " сек", delegate { SetUpdateInterval(seconds); });
            }

            miConfirm = new MenuItem("Спрашивать перед очисткой", delegate { settings.Confirm = !settings.Confirm; settings.Save(); });
            miProgress = new MenuItem("Показывать ход очистки", delegate { settings.Progress = !settings.Progress; settings.Save(); });
            miSound = new MenuItem("Звук очистки", delegate { settings.Sound = !settings.Sound; settings.Save(); });
            miStartup = new MenuItem("Запускать вместе с Windows", delegate { ToggleStartup(); });
            miDesktop = new MenuItem("Корзина на рабочем столе", delegate { ToggleDesktopIcon(); });

            var settingsMenu = new MenuItem("Настройки");
            settingsMenu.MenuItems.Add(new MenuItem("Двойной клик по значку", miDoubleClick));
            settingsMenu.MenuItems.Add(themeMenu);
            settingsMenu.MenuItems.Add(new MenuItem("Проверять корзину каждые", miUpdate));
            settingsMenu.MenuItems.Add("-");
            settingsMenu.MenuItems.Add(miConfirm);
            settingsMenu.MenuItems.Add(miProgress);
            settingsMenu.MenuItems.Add(miSound);
            settingsMenu.MenuItems.Add("-");
            settingsMenu.MenuItems.Add(miStartup);
            settingsMenu.MenuItems.Add(miDesktop);

            var menu = new ContextMenu(new[]
            {
                miInfo,
                new MenuItem("-"),
                miOpen,
                miEmpty,
                new MenuItem("-"),
                settingsMenu,
                new MenuItem("О программе", delegate { ShowAbout(); }),
                new MenuItem("Выход", delegate { Quit(); }),
            });
            menu.Popup += delegate { UpdateMenu(); };
            return menu;
        }

        static MenuItem Radio(string text, EventHandler onClick)
        {
            return new MenuItem(text, onClick) { RadioCheck = true };
        }

        void UpdateMenu()
        {
            miInfo.Text = isFull ? FormatItems(itemCount) + "  ·  " + FormatSize(totalBytes) : "Корзина пуста";
            miEmpty.Enabled = isFull && !emptying;
            // Жирным — то, что делает двойной клик, как принято в Windows.
            miOpen.DefaultItem = settings.DoubleClick == DoubleClickAction.Open;
            miEmpty.DefaultItem = settings.DoubleClick == DoubleClickAction.Empty;

            for (int i = 0; i < miDoubleClick.Length; i++) miDoubleClick[i].Checked = i == (int)settings.DoubleClick;
            for (int i = 0; i < miTheme.Length; i++) miTheme[i].Checked = i == (int)settings.Theme;
            for (int i = 0; i < miUpdate.Length; i++) miUpdate[i].Checked = Settings.UpdateChoices[i] == settings.UpdateSeconds;

            miConfirm.Checked = settings.Confirm;
            miProgress.Checked = settings.Progress;
            miSound.Checked = settings.Sound;
            miStartup.Checked = Startup.Enabled;
            miDesktop.Checked = DesktopIcon.Visible;
        }

        // --- Состояние корзины ---

        // Опрос в пуле потоков: SHQueryRecycleBin обходит все диски и на медленных может подвиснуть.
        void Refresh()
        {
            if (querying)
            {
                queryAgain = true;
                return;
            }
            querying = true;
            ThreadPool.QueueUserWorkItem(delegate
            {
                long count, bytes;
                bool ok = RecycleBin.Query(out count, out bytes);
                try
                {
                    ui.Post(delegate
                    {
                        querying = false;
                        if (ok) Apply(count, bytes, false);
                        if (queryAgain)
                        {
                            queryAgain = false;
                            Refresh();
                        }
                    }, null);
                }
                catch (InvalidOperationException)
                {
                    // Приложение уже закрылось.
                }
            });
        }

        void Apply(long count, long bytes, bool force)
        {
            bool full = count > 0 || bytes > 0;
            if (force || full != isFull) tray.Icon = full ? icons.Full : icons.Empty;
            isFull = full;
            itemCount = count;
            totalBytes = bytes;
            tray.Text = full ? "Корзина: " + FormatItems(count) + ", " + FormatSize(bytes) : "Корзина пуста";
        }

        void ReloadIcons()
        {
            IconPair old = icons;
            icons = IconFactory.Create(settings.Theme, taskbarLight, IconFactory.TraySize);
            tray.Icon = isFull ? icons.Full : icons.Empty;
            old.Dispose();
        }

        // --- Действия ---

        void OnDoubleClick(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            if (settings.DoubleClick == DoubleClickAction.Open) OpenBin();
            else if (settings.DoubleClick == DoubleClickAction.Empty) EmptyBin();
        }

        void OpenBin()
        {
            try { RecycleBin.Open(); }
            catch (Exception ex) { ShowError("Не удалось открыть корзину", ex); }
        }

        void EmptyBin()
        {
            if (emptying || !isFull) return;
            emptying = true;
            bool confirm = settings.Confirm, progress = settings.Progress, sound = settings.Sound;
            // Окно подтверждения и прогресс — штатные окна Windows; пока они открыты, значок продолжает работать.
            var worker = new Thread(delegate ()
            {
                RecycleBin.Empty(confirm, progress, sound);
                try { ui.Post(delegate { emptying = false; Refresh(); }, null); }
                catch (InvalidOperationException) { }
            });
            worker.SetApartmentState(ApartmentState.STA);
            worker.Start();
        }

        void SetDoubleClick(DoubleClickAction action)
        {
            settings.DoubleClick = action;
            settings.Save();
        }

        void SetTheme(IconTheme theme)
        {
            if (theme == IconTheme.Custom && !IconFactory.CustomIconsExist())
            {
                MessageBox.Show(
                    "Положи в папку icons рядом с программой два файла:\n\n" +
                    "    " + IconFactory.CustomEmptyFile + " — пустая корзина\n" +
                    "    " + IconFactory.CustomFullFile + " — полная корзина\n\n" +
                    "и выбери этот пункт ещё раз. Папку сейчас открою.",
                    AppName, MessageBoxButtons.OK, MessageBoxIcon.Information);
                OpenIconsFolder();
                return;
            }
            settings.Theme = theme;
            settings.Save();
            ReloadIcons();
        }

        void OpenIconsFolder()
        {
            try
            {
                Directory.CreateDirectory(Settings.CustomIconsDir);
                Process.Start("explorer.exe", "\"" + Settings.CustomIconsDir + "\"");
            }
            catch (Exception ex) { ShowError("Не удалось открыть папку icons", ex); }
        }

        void SetUpdateInterval(int seconds)
        {
            settings.UpdateSeconds = seconds;
            settings.Save();
            pollTimer.Interval = seconds * 1000;
        }

        void ToggleStartup()
        {
            try { Startup.Enabled = !Startup.Enabled; }
            catch (Exception ex) { ShowError("Не удалось изменить автозапуск", ex); }
        }

        void ToggleDesktopIcon()
        {
            try { DesktopIcon.Visible = !DesktopIcon.Visible; }
            catch (Exception ex) { ShowError("Не удалось изменить значок на рабочем столе", ex); }
        }

        void ShowAbout()
        {
            Version v = Assembly.GetExecutingAssembly().GetName().Version;
            MessageBox.Show(
                AppName + " " + v.ToString(3) + "\n\n" +
                "Корзина Windows в системном трее.\n\n" +
                "Двойной клик по значку — действие из настроек,\n" +
                "правый клик — это меню.\n\n" +
                "Мгновенные уведомления: " + (watcher.IsSubscribed ? "включены" : "нет, только таймер") + "\n" +
                "Файл настроек:\n" + settings.FilePath,
                "О программе", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        void ShowError(string what, Exception ex)
        {
            MessageBox.Show(what + ".\n\n" + ex.Message, AppName, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        void OnUserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
        {
            try
            {
                ui.Post(delegate
                {
                    bool light = SystemTheme.TaskbarIsLight;
                    if (light == taskbarLight) return;
                    taskbarLight = light;
                    SystemTheme.ApplyToMenus(light);
                    ReloadIcons();
                }, null);
            }
            catch (InvalidOperationException) { }
        }

        void Quit()
        {
            tray.Visible = false;
            ExitThread();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;
                pollTimer.Dispose();
                debounceTimer.Dispose();
                watcher.Dispose();
                tray.Visible = false;
                if (tray.ContextMenu != null) tray.ContextMenu.Dispose();
                tray.Dispose();
                icons.Dispose();
            }
            base.Dispose(disposing);
        }

        // --- Форматирование ---

        static string FormatItems(long n)
        {
            long mod10 = n % 10, mod100 = n % 100;
            string word = mod10 == 1 && mod100 != 11 ? "объект"
                : mod10 >= 2 && mod10 <= 4 && (mod100 < 12 || mod100 > 14) ? "объекта"
                : "объектов";
            return n.ToString("N0", Ru) + " " + word;
        }

        static string FormatSize(long bytes)
        {
            string[] units = { "Б", "КБ", "МБ", "ГБ", "ТБ" };
            double value = bytes;
            int unit = 0;
            while (value >= 1024 && unit < units.Length - 1)
            {
                value /= 1024;
                unit++;
            }
            string format = unit == 0 || value >= 100 ? "0" : value >= 10 ? "0.#" : "0.##";
            return value.ToString(format, Ru) + " " + units[unit];
        }
    }
}
