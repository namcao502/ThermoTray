# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Commands

```powershell
# Run (debug)
dotnet run --project TempOverlay.csproj

# Build
dotnet build overlay.sln

# Test (full suite)
dotnet test overlay.sln

# Run a single test class or method
dotnet test overlay.sln --filter "FullyQualifiedName~TrayIconPresentationTests"
dotnet test overlay.sln --filter "FullyQualifiedName=TempOverlay.Tests.AppSettingsTests.Load_returns_defaults_when_no_file"

# Publish single-file exe
dotnet publish TempOverlay.csproj -c Release -r win-x64 --self-contained -p:PublishSingleFile=true
# Output: bin\Release\net8.0-windows\win-x64\publish\TempOverlay.exe

# Register auto-start with Windows (run once as admin)
schtasks /create /tn "TempOverlay" /tr "`"<path-to-exe>`"" /sc onlogon /rl highest /f

# Remove auto-start
schtasks /delete /tn "TempOverlay" /f
```

Always kill the running process before building (a single-instance mutex blocks a second copy, and the tray icon keeps file locks):
```powershell
taskkill /IM TempOverlay.exe /F
```

The app has a UAC manifest (`app.manifest`) requiring admin elevation - always run as Administrator.

## Architecture

**Entry point** - `Program.cs`: wires `Application.ThreadException` and `AppDomain.UnhandledException` to `AppLogger.Error` (full `Exception.ToString()` including stack) before doing anything else - any uncaught fault from a timer tick, `NotifyIcon` handler, or background task lands in `app.log` instead of vanishing. Then acquires a global single-instance mutex (`Global\TempOverlay_SingleInstance`); a second launch returns immediately. Then runs a driver-check loop: opens a LibreHardwareMonitor `Computer`, probes any temperature sensor for a value, and starts `TrayApp` if found. The probe's catch logs the exception (so a transient failure no longer looks like "PawnIO missing"). If not, closes the `Computer`, shows `DriverMissingDialog`, and on `Recheck` loops back to re-probe in-process (no restart needed after a successful PawnIO install).

**PawnIoInstaller** (`PawnIoInstaller.cs`): downloads PawnIO 2.2.0 from `https://github.com/namazso/PawnIO.Setup/releases/download/2.2.0/PawnIO_setup.exe` into `%TEMP%\TempOverlay`, verifies SHA256 `1F519A22E47187F70A1379A48CA604981C4FCF694F4E65B734AAA74A9FBA3032`, verifies signer thumbprint `F380DCC9F706E2756A5047B832FFE719E1BC35F5`, then runs the installer. Exit code `0` or `3010` is treated as success. The pinned tag is watched by `.github/workflows/pawnio-watch.yml`, which opens a tracking issue (with the new SHA256 pre-computed) when upstream ships a newer release - never auto-bump the pin from a script; follow the issue's checklist by hand and ship a release.

**TrayApp** (`TrayApp.cs`) extends `ApplicationContext` (no main window). Holds the shared `Computer` instance, two `NotifyIcon`s (CPU and GPU), and a 1s `Timer`. The timer tick is async: `OnTickAsync` offloads `HardwareTemperatureReader.Read(_computer)` to a thread-pool task so the UI thread is never blocked by `hw.Update()` (LibreHardwareMonitor can stall for tens of ms on busy machines). An `Interlocked` `_readInFlight` flag drops piled-up ticks when a read is still running (steady cadence beats burst-then-pause). A `SemaphoreSlim _sensorLock` serializes access to `_computer` so `OnTickAsync` and `OpenDiagnostics` (also async and reads `_computer`) never race on `Hardware.Update()`. When the awaited read returns, the continuation lands back on the UI thread, `TrayIconPresentation.Resolve` maps the readings, and `ApplyIconSlot` redraws - but only when the value or color actually changes (last-rendered cache fields avoid the GDI cost of a no-op redraw). The initial read in the constructor is synchronous so icons populate immediately at startup; subsequent reads are background. `ExitApp` sets `_disposed`, stops the timer, then `_sensorLock.Wait()`s before `_computer.Close()` to avoid disposing the `Computer` from under an in-flight read. Double-click or right-click > Settings opens `SettingsForm`. Right-click > Diagnostics opens `DiagnosticsForm`. Right-click > Exit calls `ExitApp()`.

**HardwareTemperatureReader** (`HardwareTemperatureReader.cs`): shared sensor traversal used by both the tray loop and Diagnostics. Returns a `HardwareTemperatureReadings` record with CPU temp (prefers a "Package" sensor, falls back to first temp, then deep into sub-hardware), GPU temp (Nvidia/AMD/Intel hardware types), and the human-readable sensor lines used by Diagnostics.

**TrayIconPresentation** (`TrayIconPresentation.cs` + `TrayIconModes.cs`): pure mapping from `(AppSettings, cpu?, gpu?)` to a `(Primary, Secondary)` pair of `TrayIconSlot`s. Modes live in `TrayIconModes` as constants (`CpuAndGpu`, `Hottest`, `CpuOnly`, `GpuOnly`) with `Normalize`/`ToDisplayName`/`FromDisplayName` helpers - never hard-code mode strings.

**TemperatureColorScale** (`TemperatureColorScale.cs`): maps a temperature to base, warning, or danger color. Below/equal warning stays base, between warning and danger blends toward warning, and danger or above returns danger color.

**SettingsForm** (`SettingsForm.cs`): dark-themed WinForms dialog for picking tray icon display mode, CPU/GPU colors, warning/danger temperature colors, warning/danger thresholds, and toggling "Start with Windows". Composes UI from `SettingsLayout` (color palette + control factories) and delegates the startup toggle to `StartupService`. Uses the custom `TemperatureInput` control (`TemperatureInput.cs`) for clamped numeric entry with +/- buttons. Includes reset buttons for colors, temperature thresholds, and all settings. Save attempts the startup change first; on failure it shows the error inline (small red status label under the checkbox), reverts the checkbox, keeps the form open, and skips persisting. Closing the form (X) does NOT exit the app. On successful save, `TrayApp` reloads settings and clears its render cache.

**SettingsLayout** (`SettingsLayout.cs`): static palette and control factories used by `SettingsForm` (`MakeLabel`, `MakeButton`, `MakePrimaryButton`, `MakeSwatch`, `MakeDivider`, `MakeFlatComboBox`). All dark-theme colors live here as named constants - reuse them when adding new dialogs instead of redefining ARGB values inline.

**StartupService** (`StartupService.cs`): wraps `schtasks` for the "Start with Windows" feature. `IsEnabled()` queries the task; `TrySet(bool)` creates or deletes it and returns a `StartupOperationResult(Success, ErrorMessage)`. Both capture stderr/stdout, log failures via `AppLogger.Error`, and short-circuit no-op disables (already disabled returns success). Never `catch { }` schtasks failures in form code - call `StartupService` and surface the message.

**AppSettings** (`AppSettings.cs`): serializes/deserializes CPU/GPU hex color strings, warning/danger colors, temperature thresholds, tray icon display mode, and startup preference to `%AppData%\TempOverlay\settings.json`. Provides color, threshold, tray mode, and reset helpers with fallback defaults.

**AppPaths** (`AppPaths.cs`): single source of truth for `%AppData%\TempOverlay\` (`DataDirectory`, `SettingsPath`, `LogPath`). Do not rebuild these paths inline elsewhere.

**DiagnosticsService / DiagnosticsSnapshot / DiagnosticsForm**: `DiagnosticsService.Capture(computer)` builds an immutable `DiagnosticsSnapshot` (app version, settings/log paths, PawnIO-detected flag, sensor lines) which `DiagnosticsForm` then displays read-only. Diagnostics also hosts the "Check for update" button that calls `PawnIoVersionChecker.CheckAsync`; on `NewerAvailable` the status `LinkLabel` shows `<tag> available - open release page` linking to the GitHub release notes. No auto-install of newer versions - the hash-pin trust model requires a shipped TempOverlay update to advance the pin.

**PawnIoVersionChecker** (`PawnIoVersionChecker.cs`): parses the pinned tag from `PawnIoInstaller.OfficialInstallerUri` segments (same approach as the CI watch workflow), hits `api.github.com/repos/namazso/PawnIO.Setup/releases/latest`, returns a `PawnIoCheckResult` discriminated union (`UpToDate` / `NewerAvailable` / `Failed`). The HTTP fetcher is injected via constructor for unit tests; the production ctor wires the real `HttpClient`. Sends a `TempOverlay/<version>` User-Agent (GitHub rejects API requests without one).

**AppLogger** (`AppLogger.cs`): writes timestamped app logs to `%AppData%\TempOverlay\logs\app.log`.

## Tests

xUnit project at `tests/TempOverlay.Tests/`, targets `net8.0-windows`, references the main project. `TempOverlay.csproj` declares `InternalsVisibleTo("TempOverlay.Tests")`, so tests can exercise the `internal` classes (`TrayIconPresentation`, `AppSettings`, `HardwareTemperatureReader`, `PawnIoInstaller`, etc.) directly. Prefer adding tests that drive the internal pure helpers over GDI/UI code.

## Key constraints

- **Driver required**: LibreHardwareMonitor reads CPU/GPU temps via the PawnIO/WinRing0 kernel driver. Without it, all sensor values are null. The driver is not bundled; the app downloads the pinned official installer at runtime, verifies checksum and signer thumbprint, and falls back to https://pawnio.eu/ if automatic install fails.
- **Admin required**: The UAC manifest requests `requireAdministrator`. The Task Scheduler startup task must also use `/rl highest`.
- **Single instance**: Enforced via a named mutex in `Program.Main`. Tests/dev runs share this name - kill any existing TempOverlay before launching another.
- **Tray icon size**: Icons are drawn as 32x32 bitmaps with dynamic font sizing (max 28pt, steps down until text fits). Windows renders tray icons at 16x16px at 100% DPI - this is a hard OS limit.
- **Render caching**: `TrayApp` skips `Icon.FromHandle` redraws when the displayed value and color are unchanged. When changing render logic, also update or clear those `_lastCpu*`/`_lastGpu*` fields or icons will appear frozen.
- **No discrete GPU on the dev box**: The test machine has only Intel HD Graphics 630 (integrated). GPU sensor support is included for Nvidia/AMD/Intel GPU hardware types but may show `--` if no temp sensor is readable.
