# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Commands

```powershell
# Build (output: target/release/ThermoTray.exe)
cargo build --release

# Unit tests (the bin target has test = false, so use --lib)
cargo test --lib

# A single test
cargo test --lib <name>

# Console sensor probe (run from an Administrator terminal)
cargo run --release --example probe
```

Exit ThermoTray before building (tray menu > Exit, or `Stop-Process -Id <pid>`): the running exe locks the output file and a single-instance mutex blocks a second copy. Never kill by process name.

The exe embeds `app.manifest` (`requireAdministrator`), so a test harness built from `src/main.rs` cannot start non-elevated. That is why the bin has `test = false` and all tests live in the `thermotray` lib. Always run the app as Administrator.

## Architecture

Cargo package `thermotray` (lib + `[[bin]] ThermoTray`). `build.rs` embeds `resources/app.rc` (icon `app.ico` + manifest `app.manifest`) and compiles `ui/app.slint`.

- `src/main.rs`: wires a panic hook to `common::logger`, takes the global single-instance mutex `Global\ThermoTray_SingleInstance`, probes for PawnIO and, if missing, shows the driver-missing dialog (re-probe in-process after install), then runs `TrayApp`.
- `src/app/`: `TrayApp` owns the two `tray-icon` icons, the menu (Icon display submenu of four check items, Start with Windows check item, Diagnostics, Check for updates, Exit) and the Slint event loop. Picking a mode saves only that key and redraws at once; Start with Windows runs schtasks on the UI thread, saves on success and reverts the check plus a message box on failure. There is no Settings window. `SensorThread` reads sensors every second on a background thread so the UI thread never blocks. `native_window` brings windows to front.
- `src/hardware/`: `pawnio.rs` loads `PawnIOLib.dll` at runtime (no link-time dependency) and calls `ioctl_read_msr` / `ioctl_read_smn` on the embedded signed modules; `cpu.rs` does CPUID and Intel MSR / AMD Zen SMN decoding; `gpu.rs` reads Nvidia through NVML; `system.rs` reads CPU load and RAM through Win32. `HardwareReadings` is the shared result used by the tray and Diagnostics.
- `src/tray/`: pure mapping from `(AppSettings, cpu, gpu)` to icon slots (`presentation.rs`, `modes.rs` `TrayIconMode` enum, never hard-code mode strings), `color_scale.rs` (base, blend to warning, danger; the four colors and thresholds are constants in `presentation.rs`, not settings), `render.rs` (ab_glyph outlines filled with tiny-skia). `TrayApp` keeps a `RenderCache` per icon and redraws only when value or color changes; when changing render logic, update the cache key too or icons freeze.
- `src/settings/`: `AppSettings` reads and writes `%AppData%\ThermoTray\settings.json` in the same format the C# build used; `AppSettings` keeps only `tray_icon_mode` and `start_with_windows`; `save_tray_mode_to` / `save_start_with_windows_to` re-read the file and change one field. Colors and the 75/90 C thresholds are constants in `tray/presentation.rs`. Legacy color and temperature keys in settings.json are ignored.
- `src/diagnostics/`: `DiagnosticsSnapshot` plus formatting helpers, and the live-refreshing window.
- `src/startup/`: `startup_service.rs` wraps `schtasks` for "Start with Windows" (never swallow its errors; surface the message); `driver_missing.rs` is the dialog; `pawnio_installer.rs` downloads and runs the pinned PawnIO installer.
- `src/update/`: "Check for updates". `fetch_latest_version` sends a `HEAD` to `releases/latest` with redirects off and parses the tag from `Location` (no GitHub API); `start_installer` opens a visible PowerShell running the one-line install command.
- `src/common/`: `paths.rs` is the single source for `%AppData%\ThermoTray` (data dir, settings, logs) and moves the pre-rename `%AppData%\TrayTemps` once at startup, before the first log line; `logger.rs` writes `logs\app.log`.
- `ui/*.slint`: `theme.slint` holds the dark palette (single source of truth), `controls.slint` shared controls, one file per window.
- `examples/probe.rs`: console probe of raw readings.
- `resources/pawnio/`: PawnIO.Modules 0.2.12 `IntelMSR.bin` and `AMDFamily17.bin` (LGPL-2.1, `COPYING`; see `THIRD_PARTY_NOTICES.md`).

**PawnIO pin**: the installer URL, SHA256 and signer thumbprint are constants at the top of `src/startup/pawnio_installer.rs` (PawnIO 2.2.0). Advancing them is a deliberate manual step: never auto-bump from a script; check upstream by hand, recompute the SHA256 with `Get-FileHash`, update the constants, ship a release.

## Install / Release

- `scripts/install.ps1` (release asset, run via `irm | iex`): downloads `ThermoTray-win-x64.zip`, verifies it against `SHA256SUMS.txt`, then one elevated step installs to `%ProgramFiles%\ThermoTray`, stops the running copy, re-points the `ThermoTray` schtasks task if present, writes the HKLM uninstall key, creates the all-users Start Menu shortcut `ThermoTray.lnk`, and starts the app. It also removes an install under the old name TrayTemps (folder, uninstall key, shortcut) and carries its startup task over. `THERMOTRAY_INSTALL_BASE` (local folder) replaces the download URL for testing. Keep both scripts ASCII only.
- `scripts/uninstall.ps1` is copied into the zip and self-elevates.
- `.github/workflows/release.yml`: a `v*` tag runs `cargo test --lib --locked`, builds with the tag version stamped into `Cargo.toml` and `Cargo.lock`, zips (exe, `uninstall.ps1`, `VERSION.txt`, `COPYING`, `THIRD_PARTY_NOTICES.md`), and runs `gh release create`. `build-and-test.yml` runs on push/PR to `main`. The `Cargo.toml` version is only the local default. Release with `git tag vX.Y.Z; git push origin vX.Y.Z`.

## Tests

Unit tests are `#[cfg(test)]` modules inside the lib, run with `cargo test --lib`. Prefer testing pure helpers (decoding, mapping, formatting, settings, update-version parsing) over GUI code.

## Key constraints

- **Driver required**: CPU temps and power come from the PawnIO kernel driver through `PawnIOLib.dll`. Without it every CPU value is `None`. The driver is not bundled; the app downloads the pinned official installer, verifies SHA256 and signer thumbprint, and falls back to https://pawnio.eu/ if that fails.
- **Admin required**: the manifest requests `requireAdministrator`; the Task Scheduler startup task must use `/rl highest`.
- **Single instance**: global named mutex in `main.rs`. Dev runs share it, so exit any running ThermoTray before launching another.
- **Tray icon size**: icons are rendered as 32x32 bitmaps; Windows shows them at 16x16 at 100% DPI, a hard OS limit.
- **Known limits**: no GPU temperature on AMD GPUs; on an Intel CPU with only an Intel iGPU the GPU slot shows the CPU package temp labelled "(package)" (`gpu_temp_is_package`); GPU load/power are Nvidia only; AMD CPU support is Zen only (family 17h/19h/1Ah) and untested on hardware. The dev box has an Intel i-7xxx with HD 630, so GPU shows the package temp.
