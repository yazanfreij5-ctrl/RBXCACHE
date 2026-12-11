# RBXCACHE 2.0.0

A portable-style Windows WPF desktop utility for browsing local Roblox-related files, managing JSON configuration profiles, and organizing creator-owned texture/sky assets.

## Features

- Large dark/purple cache explorer with search, category chips, type/category filters, sortable table columns, file details and image previews.
- Read-only indexing of common local Roblox cache/content folders. Export creates a copy; it does not replace or modify Roblox client assets.
- Live file-system watcher for new/changed files in detected cache folders.
- JSON config manager: multi-file import, JSON validation/formatting, local library storage, export copies, delete, and open config folder.
- Separate local texture-pack and sky-asset libraries with folder import.
- FFlags utility that only writes names in the hard-coded Roblox Player allowlist included in the source. Roblox can change this list and may ignore flags. Close Roblox before applying.
- Local data stored under `%LOCALAPPDATA%\RBXCache`.

## Build

Requires .NET 8 SDK and Windows Desktop runtime for local development. Users do not need the SDK when downloading the self-contained GitHub Actions artifact.

```powershell
dotnet publish RBXCache.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true
```

## Safety and scope

The cache explorer is read-only. Exporting an entry writes a separate copy. Imported JSON is parsed and stored locally; arbitrary imported configuration is not blindly applied to Roblox. Texture and sky assets are organized for creator workflows and are not injected into live Roblox sessions or used to replace Roblox Player files. No injection, anti-cheat bypass, or client-file replacement is implemented.

## GitHub Actions

The repository workflow at `.github/workflows/build-windows.yml` builds a self-contained x64 Windows app and uploads `RBXCACHE-Windows-x64` as an artifact.
