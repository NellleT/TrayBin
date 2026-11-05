# TrayBin

The Windows Recycle Bin in the system tray — a MiniBin replacement. A single ~90 KB exe, no installation, no dependencies.

- empty / full bin icon, tooltip showing item count and total size
- double-click — open the Recycle Bin (or empty it, configurable)
- right-click — open, empty, settings
- can hide the Recycle Bin from the desktop and start with Windows

## Installation

1. Download `TrayBin.exe` from the [Releases](https://github.com/NellleT/TrayBin/releases/latest) page.
2. Put it in a permanent folder, e.g. `C:\Programs\TrayBin\`, and run it.
   If you see "Windows protected your PC", click "More info" → "Run anyway" (the exe is not signed).
3. Drag the icon from under the `^` arrow in the tray onto the taskbar.
4. Right-click the icon → "Settings" («Настройки») → turn on "Start with Windows" («Запускать вместе с Windows») and uncheck "Recycle Bin on desktop" («Корзина на рабочем столе»).

Requires Windows 10 or 11 — the required .NET Framework 4.8 is already included.

Custom icons: put `empty.ico` and `full.ico` in an `icons` folder next to the exe and select them in the settings.

## Building from source

```
powershell -ExecutionPolicy Bypass -File build.ps1
```

The built exe will appear in `bin\`.

## License

[MIT](LICENSE)
