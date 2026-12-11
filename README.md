# RBXCACHE v0.1.0

A Windows desktop starter app built with C# / WPF (.NET 8).

## Included
- Dark black/purple desktop UI
- Manual FFlags list with per-flag ON/OFF controls
- Add and delete flags
- Automatic local JSON save
- JSON import/export
- Timestamped backups and reset
- Local Texture Packs and Custom Skies libraries
- Built-in guide and settings page

## Important scope note
This starter app stores FFlags in its own local configuration at:
`%LOCALAPPDATA%\RBXCache\flags.json`

It does **not** inject flags, modify Roblox installation files, or guarantee Roblox will accept any flag. Roblox may ignore unsupported or restricted flags. Texture packs and skies are currently organized in local libraries; automatic application to Roblox is not implemented.

## Build on Windows
1. Install the .NET 8 SDK from Microsoft.
2. Extract this folder.
3. Open PowerShell in this folder.
4. Run:

```powershell
dotnet build -c Release
dotnet run
```

To publish a self-contained Windows x64 app:

```powershell
dotnet publish -c Release -r win-x64 --self-contained true /p:PublishSingleFile=true
```

The executable will be in:
`bin\Release\net8.0-windows\win-x64\publish\RBXCache.exe`

You can right-click the EXE and choose **Pin to taskbar**.
