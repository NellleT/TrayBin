# TrayBin

The Windows Recycle Bin in the system tray — a MiniBin replacement. A single ~90 KB exe, no installation, no dependencies.

- empty / full bin icon, tooltip showing item count and total size
- double-click — open the Recycle Bin (or empty it, configurable)
- right-click — open, empty, settings
- can hide the Recycle Bin from the desktop and start with Windows

## Installation

1. Download `TrayBin.exe` from the [Releases](https://github.com/NellleT/TrayBin/releases/latest) page.
2. Put it in a permanent folder, e.g. `C:\Programs\TrayBin\`, and run it.
   The exe is not signed yet, so Windows may stop it — see [If Windows blocks it](#if-windows-blocks-it).
3. Drag the icon from under the `^` arrow in the tray onto the taskbar.
4. Right-click the icon → "Settings" («Настройки») → turn on "Start with Windows" («Запускать вместе с Windows») and uncheck "Recycle Bin on desktop" («Корзина на рабочем столе»).

Requires Windows 10 or 11 — the required .NET Framework 4.8 is already included.

Custom icons: put `empty.ico` and `full.ico` in an `icons` folder next to the exe and select them in the settings.

### If Windows blocks it

- **"Windows protected your PC"** (SmartScreen): click "More info" → "Run anyway".
- **Smart App Control**: Windows has no exception for a single app. The exe only runs with Smart App Control off (Windows Security → App & browser control → Smart App Control settings), and that lowers protection for the whole PC, so it is your call. A signed release should remove the problem.

### Uninstalling

1. Right-click the icon → "Settings" («Настройки») → uncheck "Start with Windows" («Запускать вместе с Windows») and, if you hid it, check "Recycle Bin on desktop" («Корзина на рабочем столе»).
2. Right-click the icon → "Exit" («Выход»).
3. Delete the folder with `TrayBin.exe`, and `%APPDATA%\TrayBin` if it exists.

## Building from source

```
powershell -ExecutionPolicy Bypass -File build.ps1
```

The built exe will appear in `bin\`. Every push to `main` is also built on [GitHub Actions](https://github.com/NellleT/TrayBin/actions/workflows/build.yml).

## Code signing policy

Releases are **not signed yet**: the project is applying to SignPath Foundation. Once it is accepted, this will apply:

Free code signing provided by [SignPath.io](https://about.signpath.io), certificate by [SignPath Foundation](https://signpath.org).

- Committers and reviewers: [NellleT](https://github.com/NellleT)
- Approvers: [NellleT](https://github.com/NellleT)

Only files built from this repository by GitHub Actions are signed, and each release is approved manually.

**Privacy policy:** This program will not transfer any information to other networked systems unless specifically requested by the user or the person installing or operating it. TrayBin makes no network connections of its own.

**System changes:** TrayBin changes Windows settings only when you turn on the matching option: start with Windows, and the Recycle Bin icon on the desktop.

## License

[MIT](LICENSE)
