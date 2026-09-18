## S4 Review: plan.md

### Requirements

| Requirement | Doc location | Code location | Status |
|-------------|-------------|---------------|--------|
| 21 file .cs của TrayTemps.csproj nằm trong 7 thư mục App/Hardware/TrayIcon/Settings/Diagnostics/Startup/Core, không còn file .cs ở root | plan.md dòng 12, Task 1 | `App/`, `Hardware/`, `TrayIcon/`, `Settings/`, `Diagnostics/`, `Startup/`, `Core/` (21 file, root rỗng) | PASS |
| 10 file test nằm trong thư mục con tương ứng (không có Hardware/) | plan.md dòng 13, Task 2 | `tests/TrayTemps.Tests/{App,Core,Settings,Diagnostics,Startup,TrayIcon}/*.cs` đủ 10 file, root tests rỗng | PASS |
| Namespace giữ nguyên `TrayTemps` (prod) / `TrayTemps.Tests` (test) | plan.md dòng 14 | grep tất cả 31 file, đúng namespace tương ứng | PASS |
| TrayTemps.sln bị xoá, TrayTemps.slnx được tạo đúng cấu trúc | plan.md dòng 15, Task 3 | `.sln` không còn; `.slnx` có csproj top-level + Tests.csproj trong folder "tests" | PASS |
| `dotnet build TrayTemps.slnx` 0 error, không sửa 2 file .csproj | plan.md dòng 16 | Build thực tế 0 Warning/0 Error; diff 2 .csproj rỗng | PASS |
| `dotnet test TrayTemps.slnx` pass toàn bộ | plan.md dòng 17 | 26/26 pass; diff xác nhận 100% pure rename | PASS |
| CLAUDE.md: sln->slnx + mục "File layout" đúng vị trí, phần cũ giữ nguyên | plan.md dòng 18 | Đã đổi 4 dòng, chèn đúng vị trí dòng 41-50 | PASS |
| README.md: sln->slnx + bảng File/Purpose thêm tiền tố thư mục | plan.md dòng 19 | Đã đổi 2 dòng, bảng 15 dòng khớp mapping | PASS |

### Conventions

| Convention | Where | Status |
|------------|-------|--------|
| Vị trí thư mục khớp call-site thực tế (verify độc lập, không tin theo plan) | AppIcon/AppFonts/SettingsLayout/AppPaths/AppLogger dùng xuyên domain nên đúng ở Core/; HardwareTemperatureReader/TrayIconModes/DiagnosticsSnapshot đúng domain riêng | PASS |
| TrayTemps.slnx tồn tại, tham chiếu đúng 2 project | Đã kiểm tra nội dung | PASS |
| Build + test qua .slnx | Chạy thực tế, 0 error, 26/26 pass | PASS |
| CLAUDE.md/README.md khớp cấu trúc thật, hết `TrayTemps.sln` (non-x) | `rg 'TrayTemps\.sln\b'` không còn kết quả | PASS |
| Không còn .cs ở root, không debris lạ | File rác `nul` đã xoá, xác nhận không còn | PASS |
| Không phát sinh ngoài phạm vi plan | `.vscode/settings.json` untracked (chỉ set `dotnet.defaultSolution`) xuất hiện nhưng không ảnh hưởng build/test; bảng README vốn thiếu 6 file từ trước, ngoài phạm vi Task 4 | WARN (cosmetic) |

### Verdict
PASS
