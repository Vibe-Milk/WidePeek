# WidePeek

A lightweight, clean Windows desktop utility (C# WinForms, `.NET 8.0`) to quickly switch display resolutions using curated FPS presets (Valorant / CS2) without opening Windows Display Settings or requiring Administrator privileges.

## Features

- **No Admin Required** (`asInvoker`): Switches resolutions directly via Win32 Display APIs (`EnumDisplayDevices`, `EnumDisplaySettings`, `ChangeDisplaySettingsEx`).
- **Auto Max-Hz Detection:** Never hardcodes refresh rates — every resolution automatically uses its highest supported refresh rate.
- **Curated FPS Presets:**
  - **Native:** `1920x1080`
  - **Valorant (True Stretched):** `1568x1080`, `1600x1080`, `1680x1050`
  - **CS2 (4:3 / 5:4):** `1280x960`, `1440x1080`, `1280x1024`
- **Custom Pinning (`+ Pin Custom`):** Browse, search, and pin any resolution supported by your monitor (great for 2K/4K displays). Right-click a pinned button to unpin. Saved in `config.json` next to `WidePeek.exe`.
- **Auto-close after switching:** Enabled by default and persisted in `config.json`.
- **Multi-monitor support:** Defaults to the Primary monitor.

## Note on Custom Resolutions

Custom resolutions (such as `1568x1080`) must be created **once** in **NVIDIA Control Panel** or **AMD Adrenalin** first. If a preset isn't supported yet, its button is disabled with the tooltip `"Not created in NVIDIA/AMD"`.

## Build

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
