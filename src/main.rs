#![windows_subsystem = "windows"]

use traytemps::app::TrayApp;
use traytemps::common::logger;
use traytemps::hardware::SensorReader;
use traytemps::startup::driver_missing;
use windows::core::w;
use windows::Win32::Foundation::{GetLastError, ERROR_ALREADY_EXISTS};
use windows::Win32::System::Threading::CreateMutexW;

fn main() {
    install_panic_hook();

    // Same name as the C# build, so the two versions never run side by side.
    // SAFETY: the name is a static NUL-terminated wide string; no security attributes.
    let mutex = unsafe { CreateMutexW(None, false, w!("Global\\TrayTemps_SingleInstance")) };
    // SAFETY: GetLastError has no preconditions; it still holds CreateMutexW's code.
    let already_running = unsafe { GetLastError() } == ERROR_ALREADY_EXISTS;
    let _mutex = match mutex {
        Ok(handle) if !already_running => handle,
        Ok(_) => return,
        Err(e) => {
            logger::error(&format!("Single-instance mutex failed: {e}"));
            return;
        }
    };

    logger::info("TrayTemps started.");

    // Selecting the platform first creates the event-loop proxy that TrayApp::start posts to.
    if let Err(e) = slint::BackendSelector::new().backend_name("winit".into()).select() {
        logger::error(&format!("Slint backend selection failed: {e}"));
        return;
    }
    start_or_prompt();
    if let Err(e) = slint::run_event_loop_until_quit() {
        logger::error(&format!("Event loop failed: {e}"));
    }
}

/// Starts the tray app when PawnIO is present; otherwise shows the driver dialog, whose callbacks recheck or quit.
fn start_or_prompt() {
    let mut reader = SensorReader::open();
    if reader.read().pawnio_available {
        logger::info("PawnIO driver detected; starting tray app.");
        if let Err(e) = TrayApp::start(reader) {
            logger::error(&format!("Tray app start failed: {e}"));
            let _ = slint::quit_event_loop();
        }
        return;
    }
    logger::info("PawnIO driver not detected.");
    drop(reader);
    driver_missing::show(start_or_prompt, || {
        let _ = slint::quit_event_loop();
    });
}

fn install_panic_hook() {
    std::panic::set_hook(Box::new(|info| {
        let location = info.location().map(|l| l.to_string()).unwrap_or_else(|| "unknown location".into());
        let payload = info
            .payload()
            .downcast_ref::<&str>()
            .map(|s| s.to_string())
            .or_else(|| info.payload().downcast_ref::<String>().cloned())
            .unwrap_or_else(|| "non-string panic payload".into());
        logger::error(&format!("Unhandled panic at {location}: {payload}"));
    }));
}
