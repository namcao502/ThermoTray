## S2 Review: plan.md

Review này trải qua 4 vòng (3 vòng NEEDS FIXES, vòng cuối PASS). Nội dung dưới đây là báo cáo của vòng cuối cùng; lịch sử các blocker đã sửa ở vòng 1-3 được tóm tắt trong phần Pros.

### Pros
| # | Điểm tốt |
|---|----------|
| 1 | Đã tự grep lại toàn bộ 21 file production và xác nhận domain hiện tại (App, Hardware, TrayIcon, Settings, Diagnostics, Startup, Core) đều khớp với call site thực tế trong code, không phát hiện thêm file nào bị gán sai như 3 vòng trước. |
| 2 | Đã tự grep lại toàn bộ 10 file test và xác nhận subject-under-test khớp thư mục đích, kể cả `TrayIconRenderingTests.cs` -- xác nhận nó gọi `typeof(TrayApp).GetMethod("DrawIcon", ...)` nên đặt ở App/ là đúng. |
| 3 | Đã chạy thử thực tế `dotnet solution TrayTemps.sln migrate` trên bản sao cô lập của .sln thật -- lệnh tồn tại trên SDK 10.0.301 đang cài, file .slnx sinh ra khớp cấu trúc mà Task 3 Step 1 mô tả. |
| 4 | Đã tự dựng lại kịch bản `git mv` + `git add` rồi chạy `git reset --hard HEAD` -- xác nhận nó hoàn tác đúng, khác với `git checkout -- .` không hoạt động (fix của vòng 3). |
| 5 | Đối chiếu từng dòng: CLAUDE.md có đúng 4 chuỗi `TrayTemps.sln`, README.md có đúng 2 chuỗi, khối "File layout" ở Task 4 Step 2 khớp 100% với `git mv` ở Task 1, bảng File/Purpose README (Task 4 Step 3) khớp đúng 15 file. |
| 6 | Danh sách `mkdir -p` ở Task 1 Step 1 và Task 2 Step 1 khớp chính xác với thư mục thực dùng trong `git mv` của chính task đó. |

### Cons + Fixes (không chặn)
| # | CON | FIX |
|---|-----|-----|
| 1 | Task 3 Step 1 "Expected" dễ đọc nhầm là cả 2 project đều nằm trong solution folder "tests" | Đã sửa câu cho rõ: TrayTemps.csproj ở top-level, chỉ TrayTemps.Tests.csproj nằm trong folder "tests" -- áp dụng |
| 2 | plan.md dài ~170 dòng, vượt ngưỡng 150 khuyến nghị, chủ yếu do liệt kê danh sách file 3 lần (git mv, File layout, bảng README) | Chấp nhận độ dài này -- bản chất là danh mục di chuyển file cơ học, cắt bớt sẽ làm mất tính tường minh cần cho s3-implement |

### Lịch sử các blocker đã sửa (vòng 1-3)
| Vòng | Blocker | Fix đã áp dụng |
|------|---------|-----------------|
| 1 | `AppIcon.cs` xếp vào TrayIcon/ nhưng call site ở Diagnostics/Settings/Startup | Chuyển sang Core/ |
| 1 | `TemperatureColorScale.cs` xếp vào Hardware/ nhưng chỉ được TrayIconPresentation gọi | Chuyển sang TrayIcon/ |
| 1 | README.md có bảng File/Purpose riêng, không được đồng bộ | Thêm Task 4 Step 3 cập nhật bảng README |
| 2 | `AppFonts.cs` xếp vào TrayIcon/ nhưng call site trải khắp App/Diagnostics/Settings/Startup | Chuyển sang Core/ |
| 3 | `SettingsLayout.cs` xếp vào Settings/ nhưng call site trải khắp Diagnostics/Startup/Settings | Chuyển sang Core/ |
| 3 | `TrayIconRenderingTests.cs` xếp vào TrayIcon/ nhưng test `TrayApp.DrawIcon` | Chuyển sang App/ (test mới) |
| 3 | Rollback dùng `git checkout -- .` không hoàn tác được `git mv` (đã update index) | Đổi thành `git reset --hard HEAD` |

### Verdict
PASS
