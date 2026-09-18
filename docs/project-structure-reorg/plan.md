# TrayTemps: Reorganize Project File Structure Implementation Plan

> **For agentic workers:** Use s3-implement to execute this plan task-by-task.

**Ticket:** side project, manual git

**Frontend repo:** none -- backend only

**Goal:** Sắp xếp lại 21 file .cs đang nằm phẳng ở root của TrayTemps.csproj và 10 file test tương ứng trong tests/TrayTemps.Tests/ vào các thư mục theo domain/feature (App, Hardware, TrayIcon, Settings, Diagnostics, Startup, Core), đồng thời chuyển TrayTemps.sln sang định dạng .slnx mới, giúp code dễ tìm và dễ bảo trì hơn mà không đổi logic hay hành vi ứng dụng.

**Expected outcome (acceptance criteria):**
- [ ] Tất cả 21 file .cs của TrayTemps.csproj nằm trong 7 thư mục: App/, Hardware/, TrayIcon/, Settings/, Diagnostics/, Startup/, Core/ -- không còn file .cs nào ở root
- [ ] Tất cả 10 file trong tests/TrayTemps.Tests/ nằm trong thư mục con tương ứng (App/, Core/, Settings/, Diagnostics/, Startup/, TrayIcon/)
- [ ] Mỗi file giữ nguyên namespace hiện có (`TrayTemps` cho 21 file production, `TrayTemps.Tests` cho 10 file test), không đổi theo thư mục
- [ ] TrayTemps.sln được thay bằng TrayTemps.slnx (định dạng XML mới), TrayTemps.sln bị xoá
- [ ] `dotnet build TrayTemps.slnx` build thành công 0 error, không sửa TrayTemps.csproj hay TrayTemps.Tests.csproj
- [ ] `dotnet test TrayTemps.slnx` tất cả test pass với số lượng test giống hệt trước khi đổi (không sửa logic test nào)
- [ ] CLAUDE.md: mục Commands đổi mọi `TrayTemps.sln` thành `TrayTemps.slnx`, và có thêm mục "File Layout" liệt kê thư mục -> file; các đoạn mô tả kiến trúc hiện có giữ nguyên
- [ ] README.md: mọi `TrayTemps.sln` đổi thành `TrayTemps.slnx`, và bảng File/Purpose trong mục Architecture được thêm tiền tố thư mục mới (vd `App/Program.cs`) thay vì đường dẫn phẳng cũ

**Architecture:** Đây là thao tác di chuyển file thuần tuý bằng `git mv` cộng với đổi định dạng solution file bằng lệnh SDK có sẵn (`dotnet solution migrate`), không đổi logic. Cả hai .csproj đều dùng implicit glob (không có `<Compile Include>` tường minh cho source) -- riêng `TrayTemps.csproj` còn có sẵn `<Compile Remove="tests\**\*.cs" />` để loại test khỏi build chính -- và namespace `TrayTemps` giống nhau ở mọi file, nên đổi vị trí file trong cùng project directory không cần sửa .csproj hay using statement nào. `git mv` cập nhật index ngay lập tức nên `git checkout -- .` không hoàn tác được; nếu bước build/test nào FAIL, chạy `git reset --hard HEAD` để hoàn tác toàn bộ thay đổi chưa commit từ đầu Task 1 (không có commit trung gian giữa các task).

**Tech Stack:** .NET 8 WinForms, .NET SDK 10 (dotnet solution migrate), git, xUnit

---

### Task 1: Move production files into domain folders

**Files:**
- Move (git mv): 21 file dưới root TrayTemps.csproj vào 7 thư mục con

- [ ] **Step 1: Tạo thư mục và di chuyển file**
```bash
cd /c/Project/TrayTemps
mkdir -p App Hardware TrayIcon Settings Diagnostics Startup Core

git mv Program.cs App/Program.cs
git mv TrayApp.cs App/TrayApp.cs

git mv HardwareTemperatureReader.cs Hardware/HardwareTemperatureReader.cs

git mv TrayIconPresentation.cs TrayIcon/TrayIconPresentation.cs
git mv TrayIconModes.cs TrayIcon/TrayIconModes.cs
git mv TemperatureColorScale.cs TrayIcon/TemperatureColorScale.cs

git mv AppSettings.cs Settings/AppSettings.cs
git mv SettingsForm.cs Settings/SettingsForm.cs
git mv StyledDropDown.cs Settings/StyledDropDown.cs
git mv TemperatureInput.cs Settings/TemperatureInput.cs

git mv DiagnosticsService.cs Diagnostics/DiagnosticsService.cs
git mv DiagnosticsSnapshot.cs Diagnostics/DiagnosticsSnapshot.cs
git mv DiagnosticsForm.cs Diagnostics/DiagnosticsForm.cs

git mv StartupService.cs Startup/StartupService.cs
git mv PawnIoInstaller.cs Startup/PawnIoInstaller.cs
git mv DriverMissingDialog.cs Startup/DriverMissingDialog.cs

git mv AppPaths.cs Core/AppPaths.cs
git mv AppLogger.cs Core/AppLogger.cs
git mv AppIcon.cs Core/AppIcon.cs
git mv AppFonts.cs Core/AppFonts.cs
git mv SettingsLayout.cs Core/SettingsLayout.cs
```

- [ ] **Step 2: Build -- kỳ vọng PASS**
Run: `taskkill /IM TrayTemps.exe /F; dotnet build TrayTemps.sln`
Expected: Build succeeded, 0 Error (SDK-style project tự động glob theo thư mục mới, không cần sửa csproj)

### Task 2: Move test files into mirrored folders

**Files:**
- Move (git mv): 10 file dưới tests/TrayTemps.Tests/ vào 6 thư mục con (không có Hardware/ vì chưa có test nào cho HardwareTemperatureReader.cs)

- [ ] **Step 1: Tạo thư mục và di chuyển file**
```bash
cd /c/Project/TrayTemps/tests/TrayTemps.Tests
mkdir -p App TrayIcon Settings Diagnostics Startup Core

git mv TrayIconRenderingTests.cs App/TrayIconRenderingTests.cs

git mv AppLoggerTests.cs Core/AppLoggerTests.cs

git mv AppSettingsTests.cs Settings/AppSettingsTests.cs
git mv SettingsFormTests.cs Settings/SettingsFormTests.cs
git mv TemperatureInputTests.cs Settings/TemperatureInputTests.cs

git mv DiagnosticsFormTests.cs Diagnostics/DiagnosticsFormTests.cs

git mv DriverMissingDialogTests.cs Startup/DriverMissingDialogTests.cs
git mv PawnIoInstallerTests.cs Startup/PawnIoInstallerTests.cs

git mv TemperatureColorScaleTests.cs TrayIcon/TemperatureColorScaleTests.cs
git mv TrayIconPresentationTests.cs TrayIcon/TrayIconPresentationTests.cs
```

- [ ] **Step 2: Chạy full test suite -- kỳ vọng PASS**
Run: `cd /c/Project/TrayTemps && dotnet test TrayTemps.sln`
Expected: Tất cả test pass, tổng số test giống với trước khi di chuyển file (không test nào bị mất hoặc lỗi biên dịch)

### Task 3: Migrate TrayTemps.sln to TrayTemps.slnx

**Files:**
- Create: `TrayTemps.slnx` (sinh ra bởi lệnh SDK)
- Delete: `TrayTemps.sln`

- [ ] **Step 1: Chạy lệnh migrate**
```bash
cd /c/Project/TrayTemps
dotnet solution TrayTemps.sln migrate
```
Expected: tạo ra `TrayTemps.slnx`, giữ `TrayTemps.csproj` ở top-level và `tests/TrayTemps.Tests/TrayTemps.Tests.csproj` trong solution folder "tests" (đúng như cấu trúc `.sln` hiện tại)

- [ ] **Step 2: Xoá file .sln cũ**
```bash
git rm TrayTemps.sln
git add TrayTemps.slnx
```

- [ ] **Step 3: Build + test bằng .slnx -- kỳ vọng PASS**
Run: `dotnet build TrayTemps.slnx && dotnet test TrayTemps.slnx`
Expected: Build 0 error, test pass với số lượng giống Task 2

### Task 4: Update CLAUDE.md and README.md

**Files:**
- Modify: `CLAUDE.md` (đổi `TrayTemps.sln` -> `TrayTemps.slnx` trong mục Commands; thêm mục "File layout" ngay sau dòng `## Architecture`, trước dòng `**Entry point**`)
- Modify: `README.md` (đổi `TrayTemps.sln` -> `TrayTemps.slnx`; thêm tiền tố thư mục vào bảng File/Purpose, dòng 64-82)

- [ ] **Step 1: Đổi tên solution file trong Commands (CLAUDE.md và README.md)**
Thay 4 dòng `dotnet build TrayTemps.sln` / `dotnet test TrayTemps.sln...` trong CLAUDE.md và 2 dòng tương tự trong README.md thành `TrayTemps.slnx`.

- [ ] **Step 2: Chèn mục File layout vào CLAUDE.md**
Chèn ngay sau dòng `## Architecture` (giữ nguyên phần phía sau `**Entry point**`):
```markdown
**File layout** - production code under `TrayTemps.csproj` is grouped by domain, not flat:
- `App/` - `Program.cs`, `TrayApp.cs`
- `Hardware/` - `HardwareTemperatureReader.cs`
- `TrayIcon/` - `TrayIconPresentation.cs`, `TrayIconModes.cs`, `TemperatureColorScale.cs`
- `Settings/` - `AppSettings.cs`, `SettingsForm.cs`, `StyledDropDown.cs`, `TemperatureInput.cs`
- `Diagnostics/` - `DiagnosticsService.cs`, `DiagnosticsSnapshot.cs`, `DiagnosticsForm.cs`
- `Startup/` - `StartupService.cs`, `PawnIoInstaller.cs`, `DriverMissingDialog.cs`
- `Core/` - `AppPaths.cs`, `AppLogger.cs`, `AppIcon.cs`, `AppFonts.cs`, `SettingsLayout.cs`

All files share a single flat `namespace TrayTemps;` - folders are for navigation only. `tests/TrayTemps.Tests/` mirrors the same folder names.
```

- [ ] **Step 3: Thêm tiền tố thư mục vào bảng File/Purpose trong README.md**
Đổi tên file ở cột `File` (giữ nguyên cột `Purpose`), theo đúng vị trí mới ở Task 1:
```
Program.cs -> App/Program.cs
TrayApp.cs -> App/TrayApp.cs
HardwareTemperatureReader.cs -> Hardware/HardwareTemperatureReader.cs
TrayIconPresentation.cs -> TrayIcon/TrayIconPresentation.cs
TemperatureColorScale.cs -> TrayIcon/TemperatureColorScale.cs
DiagnosticsForm.cs -> Diagnostics/DiagnosticsForm.cs
SettingsForm.cs -> Settings/SettingsForm.cs
SettingsLayout.cs -> Core/SettingsLayout.cs
AppSettings.cs -> Settings/AppSettings.cs
StartupService.cs -> Startup/StartupService.cs
PawnIoInstaller.cs -> Startup/PawnIoInstaller.cs
DriverMissingDialog.cs -> Startup/DriverMissingDialog.cs
AppLogger.cs -> Core/AppLogger.cs
AppIcon.cs -> Core/AppIcon.cs
AppFonts.cs -> Core/AppFonts.cs
```
(`app.ico`, `app.manifest` đứng ở root, không đổi.)

- [ ] **Step 4: Đọc lại 2 file để xác nhận**
Run: đọc `CLAUDE.md` và `README.md`, kiểm tra không còn chuỗi `TrayTemps.sln`, mục "File layout" và bảng File/Purpose khớp đúng vị trí mới.
