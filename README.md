# WidePeek

A lightweight, clean Windows desktop utility (C# WinForms, `.NET 8.0`) to quickly switch display resolutions using curated FPS presets (Valorant / CS2), with **True Stretched** automation, **One-Click Revert**, **System Tray**, and **Valorant Auto-Apply / Auto-Revert**.

## Features

- **Curated FPS Presets & Auto Max-Hz Detection:**
  - **Native:** `1920x1080`
  - **Valorant (True Stretched):** `1568x1080`, `1600x1080`, `1680x1050`
  - **CS2 (4:3 / 5:4):** `1280x960`, `1440x1080`, `1280x1024`
  - Never hardcodes refresh rates — every resolution automatically picks its highest supported refresh rate (Max Hz).
- **Custom Pinning (`+ Pin Custom`):** Browse, search, and pin any resolution supported by your monitor (great for 2K/4K displays). Right-click a pinned button to unpin. Saved in `config.json` next to `WidePeek.exe`.
- **True Stretched Mode (via `pnputil`):**
  - Enable **`Enable True Stretched (disable monitor detection)`** to automatically back up your original resolution (`state.json`) and temporarily disable the monitor PnP device via `pnputil /disable-device` before switching to a stretched preset.
  - Original settings in `state.json` are never overwritten while stretched, so you can freely switch between stretched resolutions and still revert cleanly.
- **One-Click Revert:** Click **`Revert`** (top bar or system tray menu) to re-enable the monitor via `pnputil /enable-device` and restore your original resolution and refresh rate.
- **System Tray & Notifications:**
  - Optional **`Minimize to tray on close`** (unchecked by default — clicking `X` exits normally unless enabled).
  - Left-click the tray icon to reopen; right-click to quick-switch presets, **Revert**, or **Exit**.
  - Toggle **`Show tray notifications`** to mute or enable tray balloon alerts.
- **Valorant Automation (Optional):**
  - **`Auto-apply last preset on Valorant launch`**: Automatically applies your last used stretched preset when `VALORANT-Win64-Shipping` starts.
  - **`Auto-revert when Valorant exits`**: Automatically runs **Revert** when Valorant closes.
- **Confirmation & Auto-close:** Optional **`Confirm before switching (Yes/No)`** and **`Auto-close after switching`** persisted in `config.json`.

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
