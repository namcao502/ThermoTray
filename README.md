# ThermoTray

A lightweight Windows system tray app that displays CPU and GPU temperatures as live tray icons.

![Platform](https://img.shields.io/badge/platform-Windows-blue)
![Rust](https://img.shields.io/badge/Rust-stable-orange)

## Preview

Two tray icons sit in the notification area: CPU temperature in Intel blue, GPU in NVIDIA green, updating every second.

Right-click either icon for **Icon display** (CPU and GPU, Hottest temperature, CPU only, GPU only), **Start with Windows**, **Diagnostics**, **Check for updates** or **Exit**.
Use **Diagnostics** from the tray menu to inspect detected sensors, settings path, log path, and PawnIO status.

## Requirements

- Windows 10 or later
- [PawnIO driver](https://pawnio.eu/) required for hardware sensor access; the app can download and run the official installer when the driver is missing
- Run as Administrator; the app requests elevation via UAC manifest

## Install

In PowerShell:
```powershell
irm https://github.com/namcao502/ThermoTray/releases/latest/download/install.ps1 | iex
```
Installs to `%ProgramFiles%\ThermoTray` after one UAC prompt, adds ThermoTray to "Apps & features" and the Start Menu, and starts it. The zip's SHA256 is checked first; a mismatch installs nothing.

ThermoTray was called TrayTemps before. The installer removes a TrayTemps install and keeps its "Start with Windows" task; the first start moves `%AppData%\TrayTemps` to `%AppData%\ThermoTray`.

**Update:** right-click the tray icon > **Check for updates**, or run the install command again (it stops the running copy and re-points the "Start with Windows" task).

**Uninstall:** "Apps & features" > ThermoTray, or `%ProgramFiles%\ThermoTray\uninstall.ps1`. Settings and logs in `%AppData%\ThermoTray` are kept; PawnIO has its own uninstall entry.

## Release

Push a tag such as `v2.0.0`:
```powershell
git tag v2.0.0
git push origin v2.0.0
```
The `release` workflow runs `cargo test --lib --locked`, stamps the tag version into `Cargo.toml`, builds the release exe, and creates a GitHub release with `install.ps1`, `ThermoTray-win-x64.zip` and `SHA256SUMS.txt`.

## Build from source

Needs the stable Rust toolchain on Windows.
```powershell
cargo build --release          # target/release/ThermoTray.exe
cargo test --lib               # unit tests (the bin has test = false, see below)
cargo test --lib <name>        # a single test
cargo run --release --example probe   # prints raw sensor readings; use an Administrator terminal
```
If PawnIO is missing, the app offers to install it and re-checks the driver automatically.
Exit ThermoTray (tray menu > Exit, or `Stop-Process -Id <pid>`) before building: the running exe is locked.
The exe embeds an admin manifest, so test binaries built from `src/main.rs` would refuse to start non-elevated; the bin target sets `test = false` and tests live in the library.

## Known limits

- No GPU temperature on AMD GPUs. On Intel CPUs whose only GPU is the Intel iGPU, the GPU slot shows the CPU package temperature, labelled "(package)". GPU load and power are Nvidia only (NVML).
- AMD CPUs: only Zen (family 17h, 19h, 1Ah) is supported, and it has not been tested on real hardware.

## Auto-start with Windows

Right-click the tray icon and check **Start with Windows**. This registers a Task Scheduler task that runs the app at login with admin rights.

To register manually:
```powershell
schtasks /create /tn "ThermoTray" /tr "`"<path-to-exe>`"" /sc onlogon /rl highest /f
```

To remove:
```powershell
schtasks /delete /tn "ThermoTray" /f
```

## Options

There is no Settings window. Two options live in the tray right-click menu:

| Option | Description |
|--------|-------------|
| Icon display | Show CPU and GPU, hottest temperature, CPU only, or GPU only |
| Start with Windows | Register/remove the Task Scheduler startup task |

Fixed values: icon colors are CPU blue, GPU green, orange warning and red danger; the icon blends toward orange above 75 C and turns red at 90 C.

Choices are saved to `%AppData%\ThermoTray\settings.json`.
Logs are written to `%AppData%\ThermoTray\logs\app.log`.

## Architecture

| Path | Purpose |
|------|---------|
| `src/main.rs` | Entry point; single-instance mutex, PawnIO driver check, starts the tray app |
| `src/app/` | `TrayApp` (tray icons, menu, event loop), `SensorThread` (1s background reads), native window helpers |
| `src/hardware/` | CPU (CPUID, Intel MSR, AMD Zen SMN) via `pawnio.rs` FFI to `PawnIOLib.dll`, Nvidia GPU via NVML, CPU load and RAM via Win32 |
| `src/tray/` | Display modes, temperature color scale, icon presentation, tiny-skia number rendering |
| `src/settings/` | `AppSettings` JSON persistence, tray menu options |
| `src/diagnostics/` | Diagnostics snapshot formatting and live-refreshing window |
| `src/startup/` | `schtasks` wrapper for "Start with Windows", driver-missing dialog, pinned PawnIO installer |
| `src/update/` | Latest-release check against GitHub and installer launch |
| `src/common/` | `%AppData%\ThermoTray` paths and `app.log` logger |
| `ui/*.slint` | Slint UI for Diagnostics and the driver dialog |
| `resources/` | `app.rc` (icon + manifest), embedded PawnIO modules (`IntelMSR.bin`, `AMDFamily17.bin`) |
| `examples/probe.rs` | Console sensor probe |
| `scripts/install.ps1`, `scripts/uninstall.ps1` | One-line installer and uninstaller (release assets) |
| `app.ico`, `app.manifest` | App icon and UAC manifest requesting `requireAdministrator` |
| `THIRD_PARTY_NOTICES.md` | Licenses of bundled components |
