## Task 1: Move production files into domain folders
- **Lệch:** Không lệch so với plan -- 21 `git mv` chạy đúng thứ tự, build 0 error/0 warning.
- **Quyết định:** Xóa file rác `nul` (debris từ redirect lỗi trên Windows, có từ trước Task 1, không nằm trong git) sau khi 2 review độc lập đều flag.
- **Đánh đổi:** Không có.

## Task 2: Move test files into mirrored folders -- không lệch
- 10 `git mv` chạy đúng, `dotnet test` 26/26 pass, cả 2 review đều APPROVED không lỗi.

## Task 3: Migrate TrayTemps.sln to TrayTemps.slnx -- không lệch
- `dotnet solution migrate` sinh đúng cấu trúc (TrayTemps.csproj top-level, TrayTemps.Tests.csproj trong folder "tests"), build 0 error, test 26/26 pass, cả 2 review đều APPROVED.

## Task 4: Update CLAUDE.md and README.md -- không lệch
- Đổi đúng 4+2 dòng sln->slnx, chèn File layout đúng vị trí, bảng README khớp 15 file. Cả 2 review đều APPROVED.
- **Ghi chú (không phải lỗi của task này):** bảng File/Purpose trong README.md vốn đã thiếu 6 file từ trước (StyledDropDown, TemperatureInput, DiagnosticsService, DiagnosticsSnapshot, AppPaths, TrayIconModes) -- ngoài phạm vi plan, không sửa.

## Deploy todo
- Không có bước deploy nào (side project, không có DB/migration/CI).

