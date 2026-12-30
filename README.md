# WidePeek

A lightweight, clean Windows desktop utility (C# WinForms, `.NET 8.0`) to quickly switch display resolutions using curated FPS presets (Valorant / CS2), with **True Stretched** automation, **Refresh Rate Control**, **One-Click Revert**, **System Tray**, and **Valorant Auto-Disable / Auto-Revert**.

## Features

- **Curated FPS Presets, Auto Native Detection (1080p / 2K / 4K), & Refresh Rate Control:**
  - **Auto Native Resolution:** Automatically detects your monitor's true physical native resolution (e.g. `1920x1080`, `2560x1440`, `3440x1440`, `3840x2160`) and pins it at the top on first launch.
  - **Stretched Presets:** `1680x1050`, `1568x1080`, `1440x1080`, `1280x1024`, `1280x960` (plus pin any 2K/4K stretched resolution via **`Manage Presets`**).
  - **Auto Max Hz & Hz Selector:** Automatically picks the highest supported refresh rate (`Max (Auto)`), or lock a preferred refresh rate via the top-bar **`Hz:`** dropdown, **`Max Hz`** quick button, or right-clicking any preset button.
- **Custom Pinning & Smart Auto-Sizing (`Manage Presets`):**
  - Unified pinned resolution grid — preloaded with 6 FPS defaults, and **any** preset (including defaults) can be unpinned via right-click (`Unpin`) or inside **`Manage Presets`**.
  - The main window automatically adapts its grid columns (2-column balanced layout for 2 or 4 presets) and compacts its height to fit your pinned list, with one-click **`Reset Defaults`** anytime.
- **True Stretched Mode (`Disable monitor detection`):**
  - Check **`Disable monitor detection`** to automatically back up your original resolution (`state.json`) and temporarily disable the monitor PnP device via `pnputil /disable-device`.
  - Original settings in `state.json` are never overwritten while stretched, and WidePeek automatically reconciles state on startup if the monitor was manually re-enabled in Device Manager.
- **One-Click Revert:** Click **`Revert`** (top bar or system tray menu) or uncheck **`Disable monitor detection`** to re-enable the monitor via `pnputil /enable-device` and restore your original resolution and refresh rate.
- **System Tray & Single-Instance Protection:**
  - Optional **`Minimize to tray on close`** (unchecked by default — clicking `X` exits normally unless enabled). Launching `WidePeek.exe` again while running automatically brings the existing window to the front.
  - Left-click the tray icon to reopen; right-click to quick-switch presets, **Revert**, or **Exit**.
  - Toggle **`Show tray notifications`** to mute or enable tray balloon alerts.
- **Valorant Automation (Optional):**
  - **`Auto-disable main monitor on Valorant launch`**: Automatically backs up your resolution and disables the primary monitor PnP device when `VALORANT-Win64-Shipping` starts.
  - **`Auto-revert when Valorant exits`**: Automatically runs **Revert** when `VALORANT-Win64-Shipping` closes.
  - *Note:* Auto options only work while WidePeek is open or minimized to the system tray — exiting WidePeek completely stops background detection.
- **Confirmation & Auto-close:** Optional **`Confirm before switching (Yes/No)`** and **`Auto-close after switching`** (hides to tray if **`Minimize to tray on close`** is enabled; otherwise exits WidePeek completely) persisted in `config.json`.

## Note on Custom Resolutions, Admin (UAC), & SmartScreen

- **Custom Resolutions:** Resolutions like `1568x1080` must be created **once** in **NVIDIA Control Panel** or **AMD Adrenalin** first. Unsupported presets show `(Not supported)` with the tooltip `"Not created in NVIDIA/AMD"`.
- **Administrator Prompt (UAC):** WidePeek v2.0 requests Administrator privileges (`requireAdministrator`) once on launch so `pnputil` can disable/enable your monitor silently during True Stretched and Auto-Revert without repeated UAC popups.
- **Windows SmartScreen:** When sharing a freshly built standalone `WidePeek.exe`, Windows SmartScreen may show *"Windows protected your PC"* because the binary is not code-signed. Click **More info → Run anyway** if you trust the build.

## Build & Publish

Requires .NET 8 SDK or newer:

```bat
dotnet build -c Release
```

To package a standalone single-file `WidePeek.exe` (no .NET runtime required):

```bat
publish.bat
```

or run directly:

```bat
dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o ./publish
```
