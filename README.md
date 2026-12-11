# RBXCACHE v0.2.0

A Windows WPF utility for managing supported local Roblox Player settings and organizing creator asset libraries.

## Features
- Dark black/purple Windows desktop UI
- FFlags list with per-flag ON/OFF, JSON import/export and backups
- Apply only Roblox-published allowlisted Player flags to `ClientAppSettings.json`
- Detect the standard local Roblox Player installation
- Back up an existing Player settings file before writing
- Import and organize complete texture/sky asset folders locally
- Organize assets for use in your own Roblox Studio projects

## Important compatibility and policy notes
Roblox Player only recognizes locally configured FastFlags on Roblox's allowlist. RBXCACHE intentionally refuses to write non-allowlisted flags. Roblox may change the allowlist at any time; verify it against the official announcement before relying on a setting.

Roblox's third-party program rules prohibit changing Roblox Player files or replacing in-app textures, sounds, fonts, cursors, themes, or other client content. Therefore RBXCACHE does not install custom textures or skies into the live Roblox Player. The asset library is for organizing your own assets and importing them into experiences you create in Roblox Studio using supported Studio workflows.

Official references:
- https://devforum.roblox.com/t/allowlist-for-local-client-configuration-via-fast-flags/3966569
- https://en.help.roblox.com/hc/en-us/articles/56300668614548-Third-Party-Programs-and-Your-Roblox-Account

## Build
Use .NET 8 SDK on Windows with WPF support, or the included GitHub Actions workflow to build a self-contained Windows x64 executable.
