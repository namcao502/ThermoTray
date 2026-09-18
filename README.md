# TrayTemps

A lightweight Windows system tray app that displays CPU and GPU temperatures as live tray icons.

![Platform](https://img.shields.io/badge/platform-Windows-blue)
![.NET](https://img.shields.io/badge/.NET-8.0-purple)

## Preview

Two tray icons sit in the notification area: CPU temperature in Intel blue, GPU in NVIDIA green, updating every second.

Right-click either icon to open **Settings** or **Exit**.  
Double-click to open **Settings**.
Use **Diagnostics** from the tray menu to inspect detected sensors, settings path, log path, and PawnIO status.

## Requirements

- Windows 10 or later
- [PawnIO driver](https://pawnio.eu/) required for hardware sensor access; the app can download and run the official installer when the driver is missing
- Run as Administrator; the app requests elevation via UAC manifest

## Getting Started

1. Build and publish:
   ```powershell
   cd C:\path\to\overlay
   dotnet publish TrayTemps.csproj -c Release -r win-x64 --self-contained -p:PublishSingleFile=true
   ```
2. Run `bin\Release\net8.0-windows\win-x64\publish\TrayTemps.exe` as Administrator
3. If PawnIO is missing, click **Install PawnIO** and complete the installer. TrayTemps re-checks the driver and starts automatically when sensors become available.

## Auto-start with Windows

Open Settings from the tray icon and check **Start with Windows**. This registers a Task Scheduler task that runs the app at login with admin rights.

To register manually:
```powershell
schtasks /create /tn "TrayTemps" /tr "`"<path-to-exe>`"" /sc onlogon /rl highest /f
```

To remove:
```powershell
schtasks /delete /tn "TrayTemps" /f
```

## Settings

| Option | Description |
|--------|-------------|
| Icon display | Show CPU+GPU, hottest temperature, CPU only, or GPU only |
| CPU color | Color of the CPU temperature tray icon |
| GPU color | Color of the GPU temperature tray icon |
| Warning temp | Temperature where the icon begins blending away from the CPU/GPU color |
| Danger temp | Temperature where the icon switches to the danger color |
| Warning color | Intermediate temperature color |
| Danger color | High temperature color |
| Start with Windows | Register/remove the Task Scheduler startup task |

Settings are saved to `%AppData%\TrayTemps\settings.json`.
Logs are written to `%AppData%\TrayTemps\logs\app.log`.

## Architecture

| File | Purpose |
|------|---------|
| `App/Program.cs` | Entry point; checks PawnIO driver and starts the tray app |
| `Startup/DriverMissingDialog.cs` | Driver-required dialog; starts PawnIO install, fallback website, and auto re-check flow |
| `Startup/PawnIoInstaller.cs` | Downloads the pinned PawnIO installer, verifies SHA256 and signer thumbprint, and runs it |
| `App/TrayApp.cs` | `TrayApp`; tray icons, 1s refresh timer, sensor reading |
| `Diagnostics/DiagnosticsForm.cs` | Diagnostics window for sensor, path, version, and PawnIO status |
| `Hardware/HardwareTemperatureReader.cs` | Shared temperature sensor traversal for tray and diagnostics |
| `TrayIcon/TrayIconPresentation.cs` | Maps CPU/GPU readings and display mode to tray icon slots |
| `Settings/SettingsForm.cs` | Settings GUI; color pickers, startup toggle, live icon preview |
| `Core/SettingsLayout.cs` | Shared dark-theme palette and WinForms control factories used by `SettingsForm` |
| `Startup/StartupService.cs` | `schtasks` wrapper for "Start with Windows"; returns success/error for inline reporting |
| `Settings/AppSettings.cs` | JSON settings persistence to `%AppData%\TrayTemps\` |
| `Core/AppLogger.cs` | App log writer |
| `TrayIcon/TemperatureColorScale.cs` | Maps temperatures to configured normal, warning, and danger colors |
| `Core/AppFonts.cs` | Shared iOS-like font stack resolver |
| `Core/AppIcon.cs` | Generates the thermometer app icon at runtime via GDI+ |
| `app.ico` | Embedded application icon |
| `app.manifest` | UAC manifest requesting `requireAdministrator` |

## Build

```powershell
# Debug
dotnet run --project TrayTemps.csproj

# Build the solution
dotnet build TrayTemps.slnx

# Run tests
dotnet test TrayTemps.slnx

# Release single-file exe
dotnet publish TrayTemps.csproj -c Release -r win-x64 --self-contained -p:PublishSingleFile=true
```

Always kill the running process before building:
```powershell
taskkill /IM TrayTemps.exe /F
```
