# Implementation notes: rust-migration

## Task 2: Rust crate skeleton + hardware sensors
- **Lệch:** `[[bin]] test = false` -- test harness của bin dính manifest admin, `cargo test` thường bị os error 740; test để ở lib.
- **Lệch:** `log_once` tạm ghi `eprintln!` vì chưa có logger (Task 3/4 nối vào `common::logger`).
- **Quyết định:** `windows` 0.101, `nvml-wrapper` 0.13, `embed-resource` 3.0.12; thêm `codegen-units = 1`. `cpu_load_percent` nằm trong `system.rs`.
- **Verify:** 8/8 test PASS. Probe admin trên i7-7700: package 60-65 C, power ~7-8 W, RAM 17.5/31.9 GB, `pawnio_available: true`. Chưa so cùng lúc với bản C# (bản C# không chạy). Exe rỗng ~155 KB.
- Còn nợ (controller làm khi Task 1 xong): `<Compile Remove="target\**\*.cs" />` trong csproj, bước `cargo test --locked` trong build-and-test.yml.

## Task 1: Release pipeline, installer, Check for updates (C#)
- **Quyết định:** workflow dùng `dotnet-version: 8.0.x` (project là net8.0); thêm kiểm `$LASTEXITCODE` sau `dotnet publish`. `CheckForUpdatesAsync` là method private static nhận menu item.
- **Quyết định:** controller thêm `dist/` vào `.gitignore`, `<Compile Remove="target\**\*.cs" />` vào csproj, bước `cargo test --locked` vào build-and-test.yml (phần dời từ Task 2).
- **Verify:** Build PASS, 10/10 UpdateChecker test PASS (36 toàn suite), lint 0/0, 2 script parse sạch, ASCII sạch. Đã chạy thử bước đóng gói (zip ~64 MB). Chưa test thật: HEAD GitHub, luồng UAC, re-point schtasks, uninstall tự xoá thư mục -- để user live test.

## Task 3: Core logic port
- **Lệch:** viết code và test cùng lúc, không có bước test đỏ riêng.
- **Quyết định:** slot ẩn có màu `Rgb(0,0,0)` (không có transparent); `AppSettings` impl `Default`; `save` log "Settings saved." như C#, `save_to` thì không; `data_dir()` đọc env `APPDATA`.
- **Đánh đổi:** test JSON hỏng ghi 1 dòng lỗi vào `app.log` thật -- chấp nhận, không đổi chữ ký `load_from`.
- **Verify:** 23/23 test PASS, release build 0 warning.

## Task 4: Tray runtime
- **Lệch:** menu Settings/Diagnostics và double-click tạm chỉ log (Task 5 nối window). Thêm `unsafe impl Send for PawnIoModule` để chuyển `SensorReader` sang thread cảm biến (chỉ một thread dùng tại một thời điểm).
- **Quyết định:** `main` chọn backend Slint `winit` trước, vì `invoke_from_event_loop` lỗi khi chưa có platform. MessageBox luôn gọi ngoài mọi borrow của `TrayApp` (`try_borrow_mut`). Mục "Check for updates" bị disable tới khi đóng hộp kết quả. Click trái không mở menu, giống NotifyIcon. Tag phải có 2-4 phần số, giống `Version.TryParse`.
- **Quyết định:** tray-icon 0.28, slint 1.19.1 (`std`, `compat-1-2`, `backend-winit`, `renderer-software`), ureq 3.6 (rustls), ab_glyph 0.2.33, tiny-skia 0.12.
- **Đánh đổi (review MINOR, để lại):** MessageBox lồng trong callback làm icon đứng trong lúc hộp mở. Panic trong thread update làm mục menu disable luôn. Panic trong `read()` dừng thread cảm biến (panic hook vẫn ghi log). `--` bị kéo giãn thành thanh dày, giống C#.
- **Verify:** 31/31 test PASS, release build 0 warning, exe 9.7 MB. task-reviewer PASS. Chạy thật (UAC): log "PawnIO driver detected; starting tray app.". Chưa nhìn thấy icon vì Windows đưa icon mới vào khu ẩn -- user cần kiểm bằng mắt.

## Task 5: Settings + Diagnostics windows (Slint)
- **Lệch:** `apply_save`/`SettingsFormState`/`SaveOutcome` nằm ở file riêng `src/settings/save.rs`. Lỗi I/O khi ghi settings cũng trả `StartupFailed { "Could not save settings: ..." }` để hiện cùng label đỏ. Thêm `pub mod ui { slint::include_modules!(); }` trong lib.rs và file `src/app/native_window.rs` (lấy HWND, đưa cửa sổ lên trước).
- **Quyết định:** HWND lấy qua feature Slint `raw-window-handle-06` + crate `raw-window-handle` 0.6. Thêm feature `software-renderer-systemfonts` (không có thì software renderer không vẽ chữ). Cửa sổ đã đóng được giữ ẩn trong thread-local để handler đóng không tự drop chính nó. PawnIO line trong Diagnostics dựa trên `pawnio_available`.
- **Verify:** 41/41 test PASS, release 0 warning, exe 10.1 MB, lint 0/0. Chưa mở cửa sổ thật (cần admin): layout, dropdown, ChooseColorW, giữ vùng chọn khi refresh, schtasks -- để user live test.

## Task 6: PawnIO installer + driver-missing dialog
- **Lệch:** luôn tải lại installer (bản C# dùng lại file cache nếu hash khớp). Thêm 2 test cho `shorten`. Thêm windows feature `Win32_System_Registry` (bắt buộc cho `SHELLEXECUTEINFOW`) và `sha2` 0.10.
- **Quyết định:** thất bại thì nút đổi thành "Try Again" và hiện "Open Website", giống C#; message cắt còn 82 ký tự. Callback recheck giữ trong thread-local vì `invoke_from_event_loop` cần closure `Send`. `TrayApp::start` sau recheck được gọi từ callback của dialog, trong cùng một event loop.
- **Verify:** 47/47 test PASS, release 0 warning, exe 10.2 MB. Chưa chạy luồng gỡ PawnIO -> cài lại (user làm).

## Task 7: Switch release to Rust, remove C#
- **Lệch:** workflow chạy `cargo test --lib`, vì bin có `test = false`. Bước release cũng đổi version của `traytemps` trong `Cargo.lock`, nếu không `--locked` sẽ fail.
- **Quyết định:** xoá C# bằng `git rm --cached -f` + `rm` (deletion đã staged, phần còn lại chưa). README/CLAUDE.md viết lại cho bản Rust; quy tắc tắt app trước khi build dùng tray Exit hoặc `Stop-Process -Id`.
- **Verify:** 47/47 test PASS, release 0 warning, exe ~9.7 MB. Đã chạy thử bước đóng gói của release.yml với tag giả v2.0.1, sau đó khôi phục lại 2.0.0. Chưa tag/push theo yêu cầu user.

## Follow-up: bỏ cửa sổ Settings (user yêu cầu sau Task 7)
- Icon display thành submenu 4 check item trong menu chuột phải, chọn là lưu ngay. Start with Windows là check item; schtasks lỗi thì trả check về trạng thái cũ và hiện MessageBox.
- Bỏ cấu hình màu và ngưỡng: màu cố định #0071C5/#76B900/#FF8C00/#FF2828, ngưỡng 75/90 C. `AppSettings` chỉ còn `tray_icon_mode` + `start_with_windows`; key cũ bị bỏ qua khi load.
- Xoá cửa sổ Settings, form save, các control slint không dùng; double-click không làm gì.
- Verify: 46/46 test PASS, release 0 warning. Chưa bấm thử menu bằng quyền admin.

## Follow-up: iGPU package temp + icon text scale
- Máy chỉ có iGPU Intel: ô GPU hiện nhiệt CPU package, nhãn "GPU (package)" (tooltip, Diagnostics, hardware_lines). Có Nvidia thì nhiệt Nvidia luôn được ưu tiên. Phát hiện adapter bằng `EnumDisplayDevicesW`.
- Vẽ icon: tỉ lệ co giãn tính cố định theo chuỗi mẫu '8' x số ký tự, nên số không còn đổi kích thước theo giá trị; "--" thành gạch ngang bình thường.
- Verify: 53/53 test PASS, release 0 warning. Đã xem ảnh icon render ra (61/88/--/100) và chạy lại app bằng quyền admin.

