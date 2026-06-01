# TempOverlay

A lightweight Windows system tray app that displays CPU and GPU temperatures as live tray icons.

![Platform](https://img.shields.io/badge/platform-Windows-blue)
![.NET](https://img.shields.io/badge/.NET-8.0-purple)

## Preview

Two tray icons sit in the notification area: CPU temperature in Intel blue, GPU in NVIDIA green, updating every second.

Right-click either icon to open **Settings** or **Exit**.  
Double-click to open **Settings**.

## Requirements

- Windows 10 or later
- [Pawnio driver](https://pawnio.eu/) required for hardware sensor access
- Run as Administrator; the app requests elevation via UAC manifest

## Getting Started

1. Install the [Pawnio driver](https://pawnio.eu/)
2. Build and publish:
   ```powershell
   cd C:\path\to\overlay
   dotnet publish TempOverlay.csproj -c Release -r win-x64 --self-contained -p:PublishSingleFile=true
   ```
3. Run `bin\Release\net8.0-windows\win-x64\publish\TempOverlay.exe` as Administrator

## Auto-start with Windows

Open Settings from the tray icon and check **Start with Windows**. This registers a Task Scheduler task that runs the app at login with admin rights.

To register manually:
```powershell
schtasks /create /tn "TempOverlay" /tr "`"<path-to-exe>`"" /sc onlogon /rl highest /f
```

To remove:
```powershell
schtasks /delete /tn "TempOverlay" /f
```

## Settings

| Option | Description |
|--------|-------------|
| CPU color | Color of the CPU temperature tray icon |
| GPU color | Color of the GPU temperature tray icon |
| Warning temp | Temperature where the icon begins blending away from the CPU/GPU color |
| Danger temp | Temperature where the icon switches to the danger color |
| Warning color | Intermediate temperature color |
| Danger color | High temperature color |
| Start with Windows | Register/remove the Task Scheduler startup task |

Settings are saved to `%AppData%\TempOverlay\settings.json`.

## Architecture

| File | Purpose |
|------|---------|
| `Program.cs` | Entry point; checks Pawnio driver and starts the tray app |
| `Form1.cs` | `TrayApp`; tray icons, 1s refresh timer, sensor reading |
| `SettingsForm.cs` | Settings GUI; color pickers, startup toggle, live icon preview |
| `AppSettings.cs` | JSON settings persistence to `%AppData%\TempOverlay\` |
| `TemperatureColorScale.cs` | Maps temperatures to configured normal, warning, and danger colors |
| `AppFonts.cs` | Shared iOS-like font stack resolver |
| `AppIcon.cs` | Generates the thermometer app icon at runtime via GDI+ |
| `app.ico` | Embedded application icon |
| `app.manifest` | UAC manifest requesting `requireAdministrator` |

## Build

```powershell
# Debug
dotnet run --project TempOverlay.csproj

# Build the solution
dotnet build overlay.sln

# Run tests
dotnet test overlay.sln

# Release single-file exe
dotnet publish TempOverlay.csproj -c Release -r win-x64 --self-contained -p:PublishSingleFile=true
```

Always kill the running process before building:
```powershell
taskkill /IM TempOverlay.exe /F
```
