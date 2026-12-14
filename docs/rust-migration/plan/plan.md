# TrayTemps Rust Migration + Installer Implementation Plan

> **For agentic workers:** Use impl-write to execute this plan task-by-task.

**Ticket:** side project, manual git

**Frontend repo:** none -- desktop app

**Goal:** Chuyển dần TrayTemps từ C# WinForms sang Rust, có bản cài một dòng `irm https://github.com/namcao502/TrayTemps/releases/latest/download/install.ps1 | iex` (đóng gói bằng GitHub Actions) và mục "Check for updates" trong menu tray.

**Expected outcome (acceptance criteria):**
- [ ] Đẩy tag `v*` lên GitHub thì workflow `release` chạy test, tạo release có 3 asset: `install.ps1`, `TrayTemps-win-x64.zip`, `SHA256SUMS.txt`.
- [ ] Chạy lệnh `irm ... | iex` trên máy chưa cài: hỏi UAC 1 lần, cài vào `%ProgramFiles%\TrayTemps`, app có trong "Apps & features" kèm đúng phiên bản, app tự chạy sau khi cài.
- [ ] Chạy lại lệnh khi app đang chạy: bản cũ bị tắt, file được thay, task "Start with Windows" (nếu có) trỏ sang exe đã cài, app chạy lại.
- [ ] Zip tải về sai SHA256 thì installer dừng, không đụng gì tới bản đang cài.
- [ ] Uninstall từ "Apps & features": tắt app, xoá task `TrayTemps`, xoá thư mục cài + key uninstall; `%AppData%\TrayTemps` (settings, log) vẫn còn.
- [ ] Menu tray có "Check for updates": có bản mới thì hỏi Yes/No rồi chạy installer trong một cửa sổ PowerShell hiện lên; đã mới nhất thì báo "up to date"; lỗi mạng thì báo lỗi, không crash.
- [ ] `cargo run --example probe` (terminal admin) trên máy dev (Intel i-7xxx + HD 630) in ra nhiệt package CPU lệch không quá 2 C so với app C# chạy cùng lúc, cùng CPU load, CPU power, RAM; GPU là `None`, không lỗi.
- [ ] Bản Rust đọc được `settings.json` do bản C# ghi (cùng đường dẫn, cùng tên field) và ghi lại theo định dạng bản C# vẫn đọc được.
- [ ] Bản Rust có đủ tính năng của bản C#: 2 icon tray vẽ số nhiệt, 4 chế độ hiển thị, màu warning/danger, cache render, Settings, Diagnostics (tự làm mới 1s), dialog thiếu driver + cài PawnIO (kiểm SHA256 + chữ ký), Start with Windows, single instance, log lỗi vào `app.log`.
- [ ] Exe Rust bản release nhỏ hơn 15 MB và tự xin quyền admin (manifest `requireAdministrator`).
- [ ] Sau Task 7: release build từ Rust, project C# bị xoá khỏi repo, README và CLAUDE.md mô tả bản Rust.

**Architecture:** Chuyển theo từng bước, bản C# vẫn được build và phát hành cho tới khi bản Rust đủ tính năng. Crate Rust nằm ở gốc repo, cạnh csproj (Task 2-6), rồi Task 7 đổi workflow release sang Rust và xoá C#. Đọc cảm biến: gọi FFI `PawnIOLib.dll` (bộ cài PawnIO đặt vào `%ProgramFiles%\PawnIO`), nạp module `.bin` có chữ ký của namazso/PawnIO.Modules, gọi `ioctl_read_msr` / `ioctl_read_smn`. GPU Nvidia dùng NVML. UI dùng Slint (backend winit) và crate `tray-icon`, chạy chung một event loop.

**Assumptions:**
- Slug là `rust-migration`.
- Installer cài cho cả máy vào `%ProgramFiles%\TrayTemps`, không cài vào `%LOCALAPPDATA%` như mini-player: app luôn chạy admin lúc đăng nhập, nên exe không được nằm ở chỗ user ghi đè được.
- GPU AMD (ADLX) và GPU Intel tích hợp chưa đọc được nhiệt trong bản Rust; Intel tích hợp hiện ở bản C# cũng là `--`. GPU load/power chỉ có trên Nvidia.
- CPU AMD chỉ hỗ trợ Zen (family 17h/19h/1Ah); không có máy AMD để test nên phần đó chỉ có unit test cho hàm giải mã.
- Kết quả "Check for updates" hiện bằng `MessageBox` / `MessageBoxW`, không dựng dialog riêng.
- Phiên bản: bản C# đầu tiên phát hành là `v1.0.0`, bản Rust đầu tiên là `v2.0.0`.
- Không push, không tạo tag; user tự commit/push và đẩy tag.

**Tech Stack:** .NET 8 WinForms (giai đoạn chuyển tiếp), Rust stable 1.100, `windows`, `slint`, `tray-icon`, `serde`/`serde_json`, `ureq`, `sha2`, `ab_glyph`, `tiny-skia`, `nvml-wrapper`, `embed-resource`, GitHub Actions (`windows-latest`), PowerShell 5.1.

---

### Task 1: Release pipeline, installer, Check for updates (bản C#)

Có installer ngay bằng bản C#. Layout zip và thư mục cài giữ nguyên khi chuyển sang Rust, nên người dùng bản C# tự lên bản Rust qua "Check for updates".

**Files:**
- Create: `.github/workflows/build-and-test.yml` -- push/PR vào `main`: `dotnet build` + `dotnet test` (từ Task 2 có thêm `cargo test`).
- Create: `.github/workflows/release.yml` -- tag `v*`: test, publish, đóng gói, `gh release create`.
- Create: `scripts/install.ps1` -- tải, kiểm hash, bước cài cần admin, đăng ký uninstall.
- Create: `scripts/uninstall.ps1` -- tự xin admin rồi gỡ.
- Create: `Update/UpdateChecker.cs` -- parse tag release, so phiên bản, gọi HEAD, chạy installer.
- Modify: `App/TrayApp.cs` -- thêm mục menu "Check for updates" trước dấu phân cách của "Exit".
- Modify: `TrayTemps.csproj` -- `<Version>1.0.0</Version>`.
- Modify: `README.md`, `CLAUDE.md` -- mục Install / Update / Uninstall / Release, và thêm `Update/` vào danh sách thư mục.
- Test: `tests/TrayTemps.Tests/Update/UpdateCheckerTests.cs`

**Shape:**
```csharp
internal static class UpdateChecker
{
    internal const string LatestReleaseUrl = "https://github.com/namcao502/TrayTemps/releases/latest";
    internal const string InstallCommand = "irm " + LatestReleaseUrl + "/download/install.ps1 | iex";
    internal static Version? ParseReleaseVersion(string? location);
    internal static bool IsNewerRelease(Version latest, Version current);
    internal static Task<Version> FetchLatestVersionAsync(CancellationToken cancellationToken);
    internal static void StartInstaller();
}
```

**Logic:**
- `ParseReleaseVersion`: lấy phần sau `/tag/` cuối cùng, bỏ tiền tố `v`/`V`, `Version.TryParse`, rồi pad thành 4 phần (`Math.Max(part, 0)`). Không có `/tag/` hoặc không parse được thì trả `null`.
- `FetchLatestVersionAsync`: `HttpClient` với `AllowAutoRedirect = false`, request `HEAD` tới `LatestReleaseUrl`, header `User-Agent: TrayTemps-UpdateCheck`, timeout 10s. Parse `response.Headers.Location`; `null` thì throw `InvalidOperationException($"No release found (HTTP {code}).")`. Không gọi GitHub API, không parse JSON.
- Phiên bản hiện tại: `Assembly.GetName().Version`.
- Menu click: tắt mục menu trong lúc chạy, bật lại ở `finally`. Lỗi thì `AppLogger.Error` + MessageBox Warning. Không có bản mới thì MessageBox "TrayTemps {x.y.z} is up to date.". Có bản mới thì hỏi YesNo "TrayTemps {latest} is available (you have {current}). Install it now?", chọn Yes thì `StartInstaller`.
- `StartInstaller`: chạy `powershell.exe -NoProfile -NoExit -ExecutionPolicy Bypass -Command "<InstallCommand>"` với `UseShellExecute = true`, cửa sổ hiện lên. Tiến trình con kế thừa quyền admin nên không hỏi UAC; installer sẽ tự tắt app.
- `release.yml`, theo mẫu repo mini-player-taskbar:
  - `version = github.ref_name.TrimStart('v')`.
  - `dotnet publish TrayTemps.csproj -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:Version=$version -o dist/stage`.
  - Xoá `*.pdb`, chép `scripts/uninstall.ps1`, ghi `VERSION.txt` (ascii), `Compress-Archive` thành `dist/TrayTemps-win-x64.zip`.
  - `SHA256SUMS.txt` theo dạng `"<HASH>  TrayTemps-win-x64.zip"`, chép `scripts/install.ps1` vào `dist/`.
  - Dùng `permissions: contents: write`, rồi `gh release create <tag> <3 file> --title <tag> --generate-notes`.
- `install.ps1`:
  - Chỉ dùng ASCII. Toàn bộ bọc trong `& { ... }`. `$ErrorActionPreference='Stop'`, `$ProgressPreference='SilentlyContinue'`, thêm TLS 1.2.
  - Biến môi trường `TRAYTEMPS_INSTALL_BASE` (thư mục asset local) thay cho URL gốc, để test.
  - Tải zip + SUMS vào thư mục temp riêng, so hash. Sai thì throw "Checksum mismatch ... Nothing was installed."
  - `Expand-Archive`, đọc `VERSION.txt`.
  - Ghi `install-elevated.ps1` vào thư mục temp, chạy bằng `Start-Process powershell.exe -Verb RunAs -Wait -PassThru -WindowStyle Hidden -ArgumentList '-NoProfile','-ExecutionPolicy','Bypass','-File',<script>,<source>,<version>`. `ExitCode != 0` thì throw. `finally` xoá thư mục temp.
- Bước cần admin (`install-elevated.ps1`), theo thứ tự:
  1. `$target = "$env:ProgramFiles\TrayTemps"`.
  2. Dừng mọi tiến trình `TrayTemps` có `Path` nằm trong `$target` (`Stop-Process -Force`, rồi `Wait-Process`, timeout 10s). Còn `TrayTemps` chạy từ chỗ khác thì `Write-Warning`, vì mutex single-instance sẽ chặn bản mới.
  3. Xoá nội dung cũ trong `$target`, chép bản mới vào.
  4. Kiểm task bằng `cmd /c "schtasks /query /tn TrayTemps >nul 2>&1"`. PS 5.1 với `$ErrorActionPreference='Stop'` sẽ throw khi redirect stderr của lệnh native, nên phải chạy qua `cmd`. Exit code 0 thì `schtasks /create /tn TrayTemps /tr "\"$exe\"" /sc onlogon /rl highest /f`.
  5. Ghi key `HKLM:\Software\Microsoft\Windows\CurrentVersion\Uninstall\TrayTemps`: `DisplayName`=`TrayTemps`, `DisplayVersion`, `Publisher`=`namcao502`, `InstallLocation`, `DisplayIcon`=exe, `UninstallString`=`powershell.exe -NoProfile -ExecutionPolicy Bypass -File "<target>\uninstall.ps1"`, `NoModify`=1, `NoRepair`=1 (DWord).
  6. `Start-Process $exe`.
- `uninstall.ps1`:
  - Chưa admin thì `Start-Process powershell -Verb RunAs -ArgumentList ... -File $PSCommandPath` rồi `return`.
  - Dừng `TrayTemps` trong thư mục cài, `cmd /c "schtasks /delete /tn TrayTemps /f >nul 2>&1"`, xoá key uninstall và thư mục cài.
  - In ra rằng settings/log trong `%AppData%\TrayTemps` được giữ lại. Không gỡ PawnIO (PawnIO có mục uninstall riêng).

**Tests:**
- `ParseReleaseVersion_ReturnsVersion_FromTagRedirect` -- `.../releases/tag/v1.2.3` ra `1.2.3.0`.
- `ParseReleaseVersion_ReturnsVersion_WhenTagHasNoVPrefix` -- `.../tag/2.0` ra `2.0.0.0`.
- `ParseReleaseVersion_ReturnsNull_WhenNoVersionTag` (Theory: `null`, `""`, `.../releases`, `.../tag/nightly`).
- `IsNewerRelease_ComparesVersions` (Theory: 1.0.1>1.0.0 true; 1.1.0>1.0.9 true; bằng nhau false; cũ hơn false).
- Script: parse không lỗi cả hai `.ps1` bằng `[System.Management.Automation.Language.Parser]::ParseFile`, và `grep -nP '[^\x00-\x7F]'` không ra dòng nào.
- Live test (user làm, vì cần bấm UAC): chạy lệnh publish/đóng gói như trong `release.yml` vào `dist/`, rồi `$env:TRAYTEMPS_INSTALL_BASE='<repo>\dist'; & .\dist\install.ps1`. Kiểm tra cài mới, cài đè khi app đang chạy, sửa 1 byte trong zip thì bị chặn vì sai hash, và uninstall.

### Task 2: Rust crate skeleton + hardware sensors (PawnIO, NVML, system)

Làm phần rủi ro nhất trước: nếu Rust không đọc được nhiệt qua PawnIO trên máy dev thì dừng migration ở đây và báo user.

**Files:**
- Create: `Cargo.toml` -- package `traytemps`, `version = "2.0.0"`, edition 2021. `[[bin]] name = "TrayTemps"`, `path = "src/main.rs"`. Release profile: `lto = true`, `opt-level = "z"`, `strip = true`, `panic = "unwind"` (panic hook ở Task 4 cần ghi log).
- Create: `build.rs` -- `embed-resource` biên dịch `resources/app.rc` (gồm `app.ico` và `app.manifest` ở gốc repo, kèm `VERSIONINFO` lấy từ `CARGO_PKG_VERSION`). Slint-build thêm vào ở Task 5.
- Create: `resources/app.rc`
- Create: `resources/pawnio/IntelMSR.bin`, `resources/pawnio/AMDFamily17.bin`, `resources/pawnio/COPYING`, `resources/pawnio/README.md` -- lấy nguyên từ `https://github.com/namazso/PawnIO.Modules/releases/download/0.2.12/release_0_2_12.zip`. README ghi nguồn, phiên bản, SHA256 từng file, license LGPL-2.1.
- Create: `src/lib.rs` -- `pub mod hardware;`. Các task sau thêm module vào đây; `examples/probe.rs` và `main.rs` dùng `traytemps::...`, vì example không import được module của một crate chỉ có bin.
- Create: `src/main.rs` -- có `#![windows_subsystem = "windows"]`; tạm thời `fn main() {}`, Task 4 viết phần thật.
- Create: `src/hardware/mod.rs` -- `HardwareReadings`, `SensorReader`.
- Create: `src/hardware/pawnio.rs` -- FFI tới `PawnIOLib.dll` + `PawnIoModule` (RAII).
- Create: `src/hardware/cpu.rs` -- nhận vendor/family/tên CPU qua CPUID, giải mã nhiệt + RAPL cho Intel và AMD Zen.
- Create: `src/hardware/gpu.rs` -- NVML qua `nvml-wrapper`.
- Create: `src/hardware/system.rs` -- CPU load (`GetSystemTimes`), RAM (`GlobalMemoryStatusEx`).
- Create: `examples/probe.rs` -- đọc 5 lần, cách nhau 1s, in `{:?}` của readings ra stdout.
- Modify: `.gitignore` -- thêm `target/`.
- Modify: `TrayTemps.csproj` -- `<Compile Remove="target\**\*.cs" />` để glob của C# không quét vào `target/`.
- Modify: `.github/workflows/build-and-test.yml` -- thêm bước `cargo test --locked`. Commit `Cargo.lock`.

**Shape:**
```rust
#[derive(Debug, Clone, Default, PartialEq)]
pub struct HardwareReadings {
    pub cpu_temp_c: Option<f32>,
    pub gpu_temp_c: Option<f32>,
    pub cpu_load_percent: Option<f32>,
    pub gpu_load_percent: Option<f32>,
    pub cpu_power_watts: Option<f32>,
    pub gpu_power_watts: Option<f32>,
    pub memory_used_gb: Option<f32>,
    pub memory_total_gb: Option<f32>,
    pub hardware_lines: Vec<String>, // "Cpu: <brand> / Package = 54.0 C"
    pub pawnio_available: bool,
}

pub struct SensorReader { /* PawnIO module, NVML, previous RAPL/system-times samples */ }
impl SensorReader {
    pub fn open() -> SensorReader;              // never fails: each missing source yields None
    pub fn read(&mut self) -> HardwareReadings; // owned by one thread, no lock
}

// Pure decoders, unit tested
pub(crate) fn intel_package_temp(package_therm_status: u64, temperature_target: u64) -> f32;
pub(crate) fn amd_zen_tctl_temp(thm_tcon_cur_tmp: u32) -> f32;
pub(crate) fn amd_tctl_offset(brand: &str) -> f32;
pub(crate) fn rapl_watts(previous: u32, current: u32, energy_unit_raw: u64, elapsed_secs: f64) -> Option<f32>;
pub(crate) fn cpu_load_percent(previous: SystemTimes, current: SystemTimes) -> Option<f32>;
```

**Logic:**
- Nạp DLL lúc chạy bằng `LoadLibraryW("%ProgramFiles%\PawnIO\PawnIOLib.dll")` + `GetProcAddress`, cho `pawnio_open`, `pawnio_load`, `pawnio_execute`, `pawnio_close` (kiểu trả `HRESULT`, `stdcall`). Không link lúc build vì máy chưa cài PawnIO thì exe vẫn phải chạy được.
- `pawnio_available` = nạp được DLL và `pawnio_open` thành công (driver có mặt), không phụ thuộc module. Thiếu DLL hoặc open lỗi thì `false`. Module không hỗ trợ CPU hoặc `pawnio_load` lỗi thì vẫn `true`, nhưng nhiệt CPU là `None`. Mỗi lỗi chỉ ghi log một lần, không ghi mỗi giây.
- Chọn module theo CPUID leaf 0:
  - `GenuineIntel` -> `IntelMSR.bin`.
  - `AuthenticAMD` có family (cộng extended family) `0x17`, `0x19` hoặc `0x1A` -> `AMDFamily17.bin`.
  - Còn lại: không nạp module.
- Blob nhúng vào exe bằng `include_bytes!`.
- Intel:
  - `ioctl_read_msr` với `in=[0x1A2]` và `in=[0x1B1]`, mỗi lần `out` 1 phần tử.
  - `tjmax = (target >> 16) & 0xFF`; bằng 0 thì dùng 100.
  - `temp = tjmax - ((status >> 16) & 0x7F)`.
  - Chỉ đọc khi CPUID leaf 6 EAX bit 6 (PTM) bật; không bật thì `None`.
- Intel power: `0x606` (đơn vị năng lượng `1 / 2^((raw >> 8) & 0x1F)` J) và `0x611` (bộ đếm 32 bit).
- AMD Zen:
  - `ioctl_read_smn` với `in=[0x00059800]`.
  - `temp = ((v >> 21) & 0x7FF) as f32 * 0.125`; nếu bit 19 bật thì trừ thêm 49.
  - Sau đó trừ `amd_tctl_offset(brand)`: 20 cho `1600X`/`1700X`/`1800X`, 10 cho `2700X`, 27 cho `Threadripper 19`/`Threadripper 29`, còn lại 0.
- AMD power: MSR `0xC0010299` (đơn vị) và `0xC001029B` (bộ đếm năng lượng package).
- `rapl_watts`: `delta = current.wrapping_sub(previous)`, rồi `delta * unit / elapsed`. Lần đọc đầu hoặc `elapsed <= 0` thì `None`.
- Tên CPU đọc từ chuỗi brand CPUID `0x80000002..4`, trim.
- `hardware_lines` giữ định dạng bản C#: `"{type}: {name} / {sensor} = {v:.1} C"`, hoặc `"no value"`.
- NVML: `Nvml::init()` lỗi (máy không có Nvidia) thì GPU là `None`, không log lỗi. Có Nvidia thì đọc thiết bị 0: nhiệt `TemperatureSensor::Gpu`, `utilization_rates().gpu`, `power_usage()/1000`.
- RAM tính theo GiB = bytes / 1024^3, giống "Memory Used" của LibreHardwareMonitor. `total = used + available`.
- CPU load: `1 - idle_delta / (kernel_delta + user_delta)` (kernel time đã gồm idle). Delta bằng 0 thì `None`.

**Tests** (inline `#[cfg(test)]`, chạy `cargo test`):
- `intel_package_temp_subtracts_readout_from_tjmax` -- target `0x0064_0000`, status readout 46 thì ra 54.0.
- `intel_package_temp_defaults_tjmax_to_100_when_zero`
- `amd_zen_tctl_temp_decodes_raw_value` -- raw 0x1E0 << 21 thì ra 60.0.
- `amd_zen_tctl_temp_subtracts_49_when_range_select_set`
- `amd_tctl_offset_matches_known_models` -- `AMD Ryzen 7 1700X` ra 20, `AMD Ryzen 7 2700X` ra 10, `AMD Ryzen 5 5600X` ra 0.
- `rapl_watts_handles_counter_wraparound` -- previous `0xFFFF_FF00`, current `0x100`.
- `rapl_watts_returns_none_when_no_elapsed_time`
- `cpu_load_percent_from_system_times_delta`
- Verify trên máy dev: `cargo build --release` và `cargo run --release --example probe` trong terminal admin. Ghi readings, so với Diagnostics của bản C# chạy cùng lúc, và ghi kích thước `target/release/TrayTemps.exe` vào impl-notes.

### Task 3: Core logic port (settings, modes, color scale, presentation, paths, logger)

Code thuần, port 1-1 từ C#, kèm unit test lấy từ các test C# tương ứng.

**Files:**
- Create: `src/common/mod.rs`, `src/common/paths.rs` -- `data_dir()` = `%APPDATA%\TrayTemps`, `settings_path()`, `log_path()` = `logs\app.log`. Đặt tên `common` vì tên `core` trùng với `core` của std.
- Create: `src/common/logger.rs` -- `info`, `error`, `write_to(path, level, msg)`. Định dạng dòng `[yyyy-MM-dd HH:mm:ss] [LEVEL] msg\r\n`, giờ local lấy bằng `GetLocalTime`. Mọi lỗi I/O đều nuốt, giống bản C#: logger không được làm sập app.
- Create: `src/settings/mod.rs`, `src/settings/app_settings.rs`
- Create: `src/tray/mod.rs`, `src/tray/modes.rs`, `src/tray/color_scale.rs`, `src/tray/presentation.rs`. Đặt tên `tray`, không dùng `tray_icon` vì trùng tên crate.
- Modify: `src/lib.rs` -- thêm `pub mod common; pub mod settings; pub mod tray;`.

**Shape:**
```rust
#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub struct Rgb { pub r: u8, pub g: u8, pub b: u8 }

#[derive(Serialize, Deserialize, Clone, Debug, PartialEq)]
#[serde(rename_all = "PascalCase", default)]
pub struct AppSettings {
    pub cpu_color: String,
    pub gpu_color: String,
    pub warning_color: String,
    pub danger_color: String,
    pub warning_temperature_c: i32,
    pub danger_temperature_c: i32,
    pub tray_icon_mode: String,
    pub start_with_windows: Option<bool>,
}
impl AppSettings {
    pub fn load() -> AppSettings;                 // settings_path()
    pub fn load_from(path: &Path) -> AppSettings;
    pub fn save(&self) -> io::Result<()>;
    pub fn save_to(&self, path: &Path) -> io::Result<()>;
    pub fn cpu_color_rgb(&self) -> Rgb;          // + gpu/warning/danger
    pub fn warning_temperature(&self) -> i32;    // clamp 0..=149
    pub fn danger_temperature(&self) -> i32;     // clamp warning+1..=150
    pub fn tray_mode(&self) -> TrayIconMode;
    pub fn reset_colors(&mut self);
    pub fn reset_temperatures(&mut self);
}

#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum TrayIconMode { CpuAndGpu, Hottest, CpuOnly, GpuOnly }
impl TrayIconMode {
    pub const ALL: [TrayIconMode; 4];
    pub fn parse(value: &str) -> TrayIconMode;    // case-insensitive, unknown -> CpuAndGpu
    pub fn as_str(self) -> &'static str;          // "CpuAndGpu" ... (settings.json value)
    pub fn display_name(self) -> &'static str;    // "CPU and GPU", "Hottest temperature", "CPU only", "GPU only"
}

pub fn resolve_color(base: Rgb, temp_c: Option<f32>, warning: Rgb, danger: Rgb, warning_c: f32, danger_c: f32) -> Rgb;

#[derive(Clone, Debug, PartialEq)]
pub struct TrayIconSlot { pub visible: bool, pub value: String, pub color: Rgb, pub tooltip: String }
#[derive(Clone, Debug, PartialEq)]
pub struct TrayIconPresentation { pub primary: TrayIconSlot, pub secondary: TrayIconSlot }
impl TrayIconPresentation {
    pub fn resolve(settings: &AppSettings, cpu: Option<f32>, gpu: Option<f32>) -> TrayIconPresentation;
}
```

**Logic:**
- Mặc định giống C#: màu `#0071C5`, `#76B900`, `#FF8C00`, `#FF2828`; ngưỡng 75 / 90; mode `CpuAndGpu`; `start_with_windows: None`.
- File JSON hỏng thì `load` log lỗi rồi trả mặc định. Thiếu field thì field đó lấy mặc định (`#[serde(default)]`).
- `save` ghi JSON indent (`to_string_pretty`) và tạo thư mục nếu chưa có.
- Parse màu nhận `#RRGGBB` và `#RGB`, không phân biệt hoa thường. Chuỗi khác thì dùng màu mặc định của field đó. Bản C# còn nhận tên màu kiểu `Red` (`ColorTranslator.FromHtml`), nhưng UI chỉ ghi hex, nên bỏ.
- `resolve_color` port đúng `TemperatureColorScale.Resolve`:
  - `danger <= warning` thì `danger = warning + 1`.
  - `None` hoặc `<= warning` trả `base`; `>= danger` trả `danger`.
  - Còn lại nội suy tuyến tính `base` -> `warning` với `t = (temp - warning) / (danger - warning)`, làm tròn từng kênh. Rust `round()` làm tròn .5 ra xa số 0, còn C# `Math.Round` mặc định làm tròn về số chẵn: dùng `round_ties_even()` để ra giống hệt.
- `resolve` port đúng `TrayIconPresentation.Resolve`:
  - Giá trị hiển thị: `format!("{:.0}", v)` hoặc `"--"`. Tooltip `"CPU 54 C"`.
  - Mode `CpuAndGpu`: cả 2 slot có tooltip `"CPU {c} C  |  GPU {g} C"` (2 dấu cách mỗi bên dấu `|`).
  - Mode `Hottest`: logic y như `SelectHottest`, kể cả tooltip `"No readable temperature"` khi cả hai là `None`.
  - Slot ẩn: `visible = false`, value `"--"`, tooltip rỗng.
  - Lưu ý: `format!("{:.0}")` làm tròn .5 về số chẵn, còn C# `F0` làm tròn ra xa số 0. Dùng `format!("{:.0}", v.round())` để ra giống C#.

**Tests:**
- `load_from_returns_defaults_when_file_missing`
- `load_from_returns_defaults_when_json_invalid`
- `load_from_reads_csharp_written_file` -- JSON mẫu với key PascalCase đúng như bản C# ghi, có `"StartWithWindows": null`.
- `save_to_then_load_from_round_trips`
- `danger_temperature_clamps_above_warning` -- warning 80, danger 70 thì ra 81.
- `parse_color_falls_back_on_invalid_hex`
- `tray_mode_parse_is_case_insensitive_and_defaults`
- `resolve_color_returns_base_at_or_below_warning`, `resolve_color_returns_danger_at_or_above_danger`, `resolve_color_blends_between_thresholds` -- cùng giá trị với `TemperatureColorScaleTests`.
- `presentation_cpu_and_gpu_shares_combined_tooltip`, `presentation_hottest_picks_gpu_when_hotter`, `presentation_hottest_without_readings_says_no_readable_temperature`, `presentation_cpu_only_hides_secondary`.
- `logger_write_to_appends_timestamped_line`

### Task 4: Tray runtime (main, icon rendering, sensor thread, menu, update check)

Sau task này bản Rust chạy được như một app tray hoàn chỉnh. Các mục Settings/Diagnostics trong menu nối vào cửa sổ Slint ở Task 5. Dialog thiếu driver làm ở Task 6; trong lúc chờ, thiếu PawnIO thì hiện `MessageBoxW` "PawnIO driver is not installed..." rồi thoát.

**Files:**
- Modify: `src/main.rs` -- panic hook, mutex single instance, kiểm driver, chạy `TrayApp`.
- Create: `src/app/mod.rs`, `src/app/tray_app.rs` -- 2 `TrayIcon`, menu, cache render, nhận readings.
- Create: `src/app/sensor_thread.rs` -- thread đọc cảm biến 1s/lần, có cờ dừng, giữ readings mới nhất.
- Create: `src/tray/render.rs` -- vẽ chuỗi giá trị ra RGBA 64x64.
- Create: `src/update/mod.rs`, `src/update/update_checker.rs` -- port của `UpdateChecker.cs`.
- Modify: `src/lib.rs` -- thêm `pub mod app; pub mod update;`.
- Modify: `Cargo.toml` -- thêm `tray-icon`, `slint` (`default-features = false`, features `std`, `compat-1-2`, `backend-winit`, `renderer-software`), `ureq`, `ab_glyph`, `tiny-skia`.

**Shape:**
```rust
pub const ICON_SIZE: u32 = 64;
pub fn render_icon_rgba(font: &ab_glyph::FontVec, value: &str, color: Rgb) -> Vec<u8>; // ICON_SIZE*ICON_SIZE*4

pub struct SensorThread { /* JoinHandle, Arc<AtomicBool> stop, Arc<Mutex<HardwareReadings>> latest */ }
impl SensorThread {
    pub fn start(reader: SensorReader, on_readings: impl Fn(HardwareReadings) + Send + 'static) -> SensorThread;
    pub fn latest(&self) -> HardwareReadings;
    pub fn stop(self); // sets flag, joins; the reader (PawnIO handle) is dropped on its own thread
}

// update_checker.rs
pub const LATEST_RELEASE_URL: &str = "https://github.com/namcao502/TrayTemps/releases/latest";
pub fn parse_release_version(location: Option<&str>) -> Option<(u64, u64, u64)>;
pub fn is_newer_release(latest: (u64, u64, u64), current: (u64, u64, u64)) -> bool;
pub fn current_version() -> (u64, u64, u64); // CARGO_PKG_VERSION
pub fn fetch_latest_version() -> Result<(u64, u64, u64), String>;
pub fn start_installer() -> io::Result<()>;
```

**Logic:**
- `main`, theo thứ tự:
  1. `std::panic::set_hook` ghi `logger::error` (kèm location + payload).
  2. `CreateMutexW("Global\TrayTemps_SingleInstance")`; `GetLastError() == ERROR_ALREADY_EXISTS` thì `return`. Giữ cùng tên mutex với bản C# để hai bản không chạy song song.
  3. `logger::info("TrayTemps started.")`.
  4. `SensorReader::open()`. Nếu `read().pawnio_available == false` thì xử lý thiếu driver (tạm thời như mô tả ở đầu task). CPU không hỗ trợ (driver có, module không) vẫn chạy app và hiện `--`.
  5. Còn lại: `TrayApp::new(reader)` rồi `slint::run_event_loop_until_quit()`.
- Event loop: tạo tray icon sau khi loop đã chạy (`slint::invoke_from_event_loop` lúc khởi động), vì doc của `tray-icon` cảnh báo tạo icon trước khi loop chạy. `TrayIconEvent::set_event_handler` và `MenuEvent::set_event_handler` chuyển sự kiện vào loop qua `slint::invoke_from_event_loop`.
- Sự kiện tray:
  - Double-click trái (`TrayIconEvent::DoubleClick`) mở Settings.
  - Menu: `Settings`, `Diagnostics`, `Check for updates`, separator, `Exit`.
  - Hai icon dùng chung một menu.
- Thread cảm biến gọi `on_readings` mỗi giây; closure dùng `slint::invoke_from_event_loop` để `TrayApp::apply_readings` chạy trên thread UI. Chỉ một thread giữ `SensorReader` nên không cần lock như `_sensorLock` của C#. Diagnostics đọc `latest()`.
- `apply_readings`: `TrayIconPresentation::resolve(...)`.
  - `set_visible` theo slot.
  - Tooltip chỉ set khi đổi.
  - Icon chỉ vẽ lại khi `value` hoặc `color` khác lần trước (cache `last_cpu`/`last_gpu`).
  - Sau khi lưu settings thì xoá cache, giống `ResetIconCache`.
- `render_icon_rgba`:
  - Font: thử theo thứ tự `C:\Windows\Fonts\segoeuib.ttf`, `seguisb.ttf`, `arialbd.ttf`. Đọc lúc khởi động, không nhúng font vào exe. Không có file nào thì log lỗi, icon chỉ là chữ trống.
  - Dựng outline glyph bằng `ab_glyph` (`outline_glyph` / `OutlineCurve`) thành `tiny_skia::Path`, lấy bounds.
  - Co giãn X và Y độc lập để lấp đầy `64 - 2*2` px với padding 2, giống `FitPathToIcon`, cố ý làm méo tỷ lệ chữ.
  - Tô bằng `color`, anti-alias. Trả RGBA không premultiplied, đúng định dạng `Icon::from_rgba` cần.
- `fetch_latest_version`: `ureq` agent có `max_redirects(0)` và timeout 10s, request `HEAD LATEST_RELEASE_URL` với UA `TrayTemps-UpdateCheck`, đọc header `location`. Status 3xx không được coi là lỗi (cấu hình `http_status_as_error(false)` hoặc tương đương của bản `ureq` đang dùng; tra Context7 trước khi viết). Thiếu `location` thì `Err("No release found (HTTP {status})")`.
- "Check for updates": gọi mạng trên `std::thread`, kết quả quay về qua `invoke_from_event_loop`. Mục menu bị disable trong lúc chạy. Nội dung `MessageBoxW` giống Task 1. Chọn Yes thì `start_installer` chạy `powershell.exe -NoProfile -NoExit -ExecutionPolicy Bypass -Command "irm <url>/download/install.ps1 | iex"` bằng `ShellExecuteW` (có cửa sổ).
- Exit: `SensorThread::stop()` (dừng và join, reader drop ở thread của nó nên `pawnio_close` chạy ở đó), drop 2 `TrayIcon`, rồi `slint::quit_event_loop()`.

**Tests:**
- `render_icon_rgba_returns_64x64_rgba_buffer`
- `render_icon_rgba_fills_near_all_edges` -- với `"88"`, có pixel alpha > 0 trong vòng 3 px của cả 4 cạnh (chứng minh co giãn lấp đầy). Bỏ qua test nếu máy không có font hệ thống.
- `render_icon_rgba_uses_requested_color` -- pixel có alpha 255 mang đúng RGB đã truyền.
- `parse_release_version_from_tag_redirect`, `parse_release_version_without_v_prefix`, `parse_release_version_none_without_tag` (`None`, `""`, `.../releases`, `.../tag/nightly`), `is_newer_release_compares_versions` -- cùng bộ case với Task 1.
- Verify trên máy dev: `cargo build --release`, tắt bản C#, chạy `target\release\TrayTemps.exe`. Kiểm tra: icon hiện nhiệt CPU, tooltip đúng, GPU `--`; chạy lần hai thì thoát ngay vì mutex; Exit thì tắt hết; "Check for updates" khi repo chưa có release thì báo lỗi "No release found".

### Task 5: Settings + Diagnostics windows (Slint)

Giữ kiểu dark rounded-card như `SettingsLayout` / `DiagnosticsCard`, không dùng control native. Widget `std-widgets` nào trông khác palette thì không dùng; tự vẽ bằng `Rectangle` + `border-radius`.

**Files:**
- Create: `ui/theme.slint` -- global `Theme` mang đúng giá trị ARGB trong `Core/SettingsLayout.cs` (Background, Input, InputHover, Border, Text, Muted, Accent, Error...). Đây là nguồn màu duy nhất cho mọi file `.slint`.
- Create: `ui/controls.slint` -- `CardButton` (thường / primary), `ColorSwatchRow`, `TemperatureStepper` (ô số + nút `-`/`+`), `ModeDropDown` (popup tự vẽ, 4 mục), `ToggleRow`, `Card` (bo góc 12, viền `Theme.border`).
- Create: `ui/settings.slint` -- `SettingsWindow`, bố cục và chữ giống `SettingsForm.BuildSettings`: các mục Tray colors / Temperature / Startup, 3 nút reset (`Reset colors`, `Reset temps`, `Reset all`), nút `Save`.
- Create: `ui/diagnostics.slint` -- `DiagnosticsWindow`: card Information + card Sensors, chữ chọn/copy được (`TextInput` với `read-only: true`).
- Create: `ui/app.slint` -- export cả hai window (Task 6 thêm dialog thiếu driver).
- Create: `src/settings/settings_window.rs` -- nối `AppSettings` với `SettingsWindow`, `ChooseColorW`, logic Save.
- Create: `src/startup/mod.rs`, `src/startup/startup_service.rs` -- trait `StartupControl` + `SchtasksStartup` (Task 6 không phải viết lại).
- Create: `src/diagnostics/mod.rs`, `src/diagnostics/snapshot.rs` -- `DiagnosticsSnapshot` + `format_information` / `format_sensors`.
- Create: `src/diagnostics/diagnostics_window.rs` -- mở cửa sổ, `slint::Timer` 1s lấy `SensorThread::latest()`.
- Modify: `build.rs` -- thêm `slint_build::compile("ui/app.slint")`.
- Modify: `src/lib.rs` -- thêm `pub mod diagnostics; pub mod startup;`.
- Modify: `src/app/tray_app.rs` -- menu Settings/Diagnostics và double-click mở window.
  - Window đang mở thì chỉ `show()` và đưa lên trước, không tạo cái thứ hai.
  - Đóng Settings thì load lại settings và xoá render cache.

**Shape:**
```rust
pub struct DiagnosticsSnapshot {
    pub app_version: String,
    pub settings_path: String,
    pub log_path: String,
    pub readings: HardwareReadings, // readings.pawnio_available drives the "PawnIO:" line
}
pub fn format_information(snapshot: &DiagnosticsSnapshot) -> String;
pub fn format_sensors(snapshot: &DiagnosticsSnapshot) -> String;

pub trait StartupControl {
    fn is_enabled(&self) -> bool;
    fn try_set(&self, enable: bool) -> Result<(), String>;
}
pub struct SchtasksStartup;

pub struct SettingsFormState { pub settings: AppSettings, pub start_with_windows: bool, pub initial_start_with_windows: bool }
pub enum SaveOutcome { Saved, StartupFailed { message: String } }
pub fn apply_save(state: &SettingsFormState, startup: &dyn StartupControl, settings_path: &Path) -> SaveOutcome;
```

**Logic:**
- `format_information` / `format_sensors` cho ra chuỗi giống từng dòng của `DiagnosticsForm.FormatInformation` / `FormatSensors`:
  - Giữ nguyên thứ tự dòng, dòng trống, nhãn.
  - Định dạng: nhiệt `{:.1} C`, load `{:.0} %`, power `{:.1} W`, RAM `"{used:.1} / {total:.1} GB ({pct:.0}%)"`; không có giá trị thì `--`.
  - Không có dòng sensor nào thì là `"No readable temperature sensors."`.
- Diagnostics làm mới mỗi 1s, chỉ gán text khi chuỗi thay đổi, để không làm mất vị trí cuộn và vùng đang chọn.
- Settings:
  - Danger stepper có `min = warning + 1`. Tăng warning làm danger nhỏ hơn min thì đẩy danger lên min, giống handler `ValueChanged` trong C#.
  - Bấm swatch thì mở `ChooseColorW` (`CC_FULLOPEN | CC_RGBINIT`), owner là HWND của cửa sổ Slint. Cách lấy HWND (`window_handle()` / `raw-window-handle`) phải tra Context7 cho đúng bản Slint đang dùng.
  - Preview icon cạnh mỗi hàng màu: `render_icon_rgba` với giá trị mẫu `"88"`, chuyển thành `slint::Image`.
  - Checkbox Start with Windows ban đầu là `settings.start_with_windows.unwrap_or_else(|| startup.is_enabled())`.
- `apply_save`:
  - `start_with_windows != initial_start_with_windows` thì gọi `startup.try_set(start_with_windows)` trước. Lỗi thì trả `StartupFailed` và không lưu gì.
  - Thành công thì lưu settings (có `start_with_windows`) vào `settings_path`.
- UI xử lý `StartupFailed`: label đỏ dưới checkbox, trả checkbox về giá trị cũ, form vẫn mở. `Saved` thì đóng form.
- Đóng Settings bằng X: không lưu, không thoát app.
- `SchtasksStartup`:
  - `is_enabled`: `schtasks /query /tn TrayTemps` có exit 0.
  - `try_set(true)`: `/create /tn TrayTemps /tr "\"<current_exe>\"" /sc onlogon /rl highest /f`.
  - `try_set(false)`: task chưa có thì trả `Ok` ngay, không chạy `/delete`.
  - Chạy `schtasks` với `CREATE_NO_WINDOW` và gom stdout/stderr.
  - Lỗi thì `logger::error` và trả `"Could not register startup task: <msg>"` (hoặc `remove`).
- `extract_message(stderr, stdout, exit_code)`: lấy dòng không rỗng đầu tiên của stderr, không có thì của stdout, vẫn không có thì `"schtasks returned exit code N."`. Dài hơn 200 ký tự thì cắt còn 197 + `...`.

**Tests:**
- `format_information_matches_csharp_layout` -- snapshot có đủ giá trị, so với chuỗi kỳ vọng viết sẵn.
- `format_information_shows_dashes_when_values_missing`
- `format_sensors_shows_placeholder_when_no_lines`
- `apply_save_keeps_settings_unsaved_when_startup_fails` -- fake `StartupControl` trả `Err`; file settings không được tạo.
- `apply_save_skips_startup_call_when_unchanged` -- fake đếm số lần gọi `try_set`.
- `extract_message_prefers_stderr_first_line`, `extract_message_falls_back_to_exit_code`, `extract_message_truncates_long_line`
- Verify tay:
  - Mở Settings, đổi mode/màu/ngưỡng rồi Save; icon tray đổi trong 1s; bản C# đọc lại được `settings.json`.
  - Bật/tắt Start with Windows rồi kiểm bằng `schtasks /query /tn TrayTemps`.
  - Mở Diagnostics: số tự cập nhật, vùng text đang chọn không mất khi refresh.

### Task 6: PawnIO installer + driver-missing dialog

**Files:**
- Create: `src/startup/pawnio_installer.rs` -- tải, kiểm SHA256, kiểm chữ ký, chạy installer.
- Create: `ui/driver_missing.slint`, `src/startup/driver_missing.rs` -- dialog với các nút "Install PawnIO" / "Open website" / "Close" và dòng trạng thái.
- Modify: `ui/app.slint` -- export `DriverMissingWindow`.
- Modify: `src/main.rs` -- thay `MessageBoxW` tạm thời của Task 4 bằng vòng recheck giống `Program.RunWithDriverCheck`.

**Shape:**
```rust
pub const PAWNIO_INSTALLER_URL: &str = "https://github.com/namazso/PawnIO.Setup/releases/download/2.2.0/PawnIO_setup.exe";
pub const PAWNIO_SHA256: &str = "1F519A22E47187F70A1379A48CA604981C4FCF694F4E65B734AAA74A9FBA3032";
pub const PAWNIO_SIGNER_THUMBPRINT: &str = "F380DCC9F706E2756A5047B832FFE719E1BC35F5";
pub const PAWNIO_FALLBACK_URL: &str = "https://pawnio.eu/";

pub struct PawnIoInstallResult { pub success: bool, pub message: String, pub exit_code: Option<i32> }
pub fn install_pawnio() -> PawnIoInstallResult; // blocking, call from a worker thread
pub(crate) fn sha256_matches(bytes: &[u8], expected_hex: &str) -> bool;
pub(crate) fn is_success_exit_code(code: i32) -> bool; // 0 or 3010
```

**Logic:**
- Ba hằng pin (URL + SHA256 + thumbprint) giữ đúng giá trị của bản C#. Đổi pin là bước làm tay của người bảo trì; CLAUDE.md giữ nguyên câu này.
- `install_pawnio`:
  1. Tải về `%TEMP%\TrayTemps\PawnIO_setup.exe` qua `ureq`, timeout 2 phút.
  2. SHA256 không khớp: xoá file, trả lỗi.
  3. Kiểm chữ ký: chạy `powershell.exe -NoProfile -Command "$s = Get-AuthenticodeSignature -LiteralPath '<path>'; if ($s.Status -eq 'Valid') { $s.SignerCertificate.Thumbprint }"` không hiện cửa sổ, rồi so stdout (đã trim) với thumbprint, không phân biệt hoa thường.
     - Không chọn: gọi thẳng `WinVerifyTrust` + crypt32, vì phải viết nhiều FFI chỉ cho một lần kiểm.
  4. Chạy installer bằng `ShellExecuteExW` + `SEE_MASK_NOCLOSEPROCESS`, chờ xong rồi lấy exit code; 0 hoặc 3010 là thành công.
- Dialog:
  - Bấm Install: disable nút, đổi chữ thành "Installing...", chạy `install_pawnio` trên `std::thread`, kết quả quay về qua `invoke_from_event_loop`.
  - Thành công thì đóng dialog với kết quả `Recheck`. Thất bại thì hiện message và giữ nút "Open website" (mở `PAWNIO_FALLBACK_URL` bằng `ShellExecuteW`).
- `main`:
  - Lặp: `SensorReader::open()` rồi đọc thử. `pawnio_available` thì chạy app. Không có thì hiện dialog: `Recheck` thì lặp lại, `Closed` thì thoát.
  - Dialog chạy trong cùng event loop của Slint (`run_event_loop_until_quit`). Bước kế tiếp được gọi từ callback đóng dialog, không chạy event loop lồng nhau.

**Tests:**
- `sha256_matches_is_case_insensitive`, `sha256_matches_rejects_wrong_hash`
- `is_success_exit_code_accepts_0_and_3010`, `is_success_exit_code_rejects_other_codes`
- Verify tay (user làm, vì phải gỡ PawnIO đang cài): gỡ PawnIO, chạy TrayTemps bản Rust, thấy dialog, bấm Install; cài xong thì app tự chạy và icon có nhiệt.

### Task 7: Switch release to Rust, remove C#

Chỉ làm task này khi user đã chạy thử bản Rust (Task 4-6) và đồng ý bỏ C#.

**Files:**
- Modify: `.github/workflows/release.yml`
  - Toolchain: `dtolnay/rust-toolchain@stable`.
  - Các bước: `cargo test --locked`, rồi `cargo build --release --locked`.
  - Trước khi build, đặt version theo tag: thay dòng `version = "..."` đầu tiên trong khối `[package]` của `Cargo.toml` bằng `$version`, chỉ thay dòng đầu tiên khớp.
  - Zip gồm `target/release/TrayTemps.exe`, `scripts/uninstall.ps1`, `VERSION.txt`, `resources/pawnio/COPYING`, `THIRD_PARTY_NOTICES.md`.
  - Tên asset và `install.ps1` giữ nguyên.
- Modify: `.github/workflows/build-and-test.yml` -- bỏ các bước dotnet, chỉ còn `cargo test --locked` và `cargo build --release --locked`.
- Create: `THIRD_PARTY_NOTICES.md` -- PawnIO.Modules 0.2.12 (LGPL-2.1, kèm link source), Slint (attribution theo license royalty-free của Slint), các crate chính.
- Delete: `TrayTemps.csproj`, `TrayTemps.slnx`, `App/`, `Core/`, `Diagnostics/`, `Hardware/`, `Settings/`, `Startup/`, `TrayIcon/`, `Update/`, `tests/TrayTemps.Tests/`.
  - Giữ `app.ico` và `app.manifest`: bản Rust dùng chúng qua `resources/app.rc`.
- Modify: `.gitignore` -- bỏ dòng `*.csproj.user`, đảm bảo có `target/`.
- Modify: `README.md`, `CLAUDE.md`
  - Commands chuyển sang `cargo build --release`, `cargo test`, `cargo test <name>`, `cargo run --release --example probe`.
  - Viết lại phần Architecture theo các module Rust.
  - Thêm mục Install / Update / Uninstall / Release (`git tag vX.Y.Z` rồi `git push origin vX.Y.Z`).
  - Ghi các giới hạn đã biết: chưa đọc nhiệt GPU AMD và GPU Intel tích hợp, chưa hỗ trợ CPU AMD đời trước Zen.
  - Giữ quy tắc phải tắt TrayTemps trước khi build.

**Logic:**
- Tag Rust đầu tiên là `v2.0.0`, lớn hơn mọi bản C# `1.x`.
  - Vì vậy "Check for updates" trong bản C# sẽ thấy bản này và cài đè bằng cùng `install.ps1`.
  - Hai bản dùng chung thư mục cài, tên exe, mutex và `settings.json`.
- Không đổi URL asset, tên zip hay đường dẫn cài: bản C# đã phát hành đang trỏ tới chúng.

**Tests:**
- `cargo test --locked` pass.
- `cargo build --release --locked` không có warning mới.
- `target/release/TrayTemps.exe` nhỏ hơn 15 MB; ghi kích thước vào impl-notes.
- Live test (user làm):
  - Build zip local giống `release.yml`.
  - Dùng `TRAYTEMPS_INSTALL_BASE` để cài đè lên bản C# 1.0.0.
  - Kiểm tra settings cũ còn nguyên và task Start with Windows vẫn trỏ đúng exe.
  - Uninstall.
