use super::{format_information, format_sensors, DiagnosticsSnapshot};
use crate::app::native_window::bring_to_front;
use crate::common::{logger, paths};
use crate::hardware::HardwareReadings;
use crate::ui::DiagnosticsWindow;
use slint::{ComponentHandle, Timer, TimerMode};
use std::cell::RefCell;
use std::rc::Rc;
use std::time::Duration;

const REFRESH_INTERVAL: Duration = Duration::from_millis(1000);

thread_local! {
    // Kept after closing (hidden, timer stopped; the close handlers own the timer) so a close handler never drops its own window.
    static OPEN: RefCell<Option<DiagnosticsWindow>> = const { RefCell::new(None) };
}

fn snapshot_of(readings: HardwareReadings) -> DiagnosticsSnapshot {
    DiagnosticsSnapshot {
        app_version: env!("CARGO_PKG_VERSION").to_string(),
        settings_path: paths::settings_path().display().to_string(),
        log_path: paths::log_path().display().to_string(),
        readings,
    }
}

/// Opens Diagnostics, or brings the open one to the front. `latest` returns the sensor thread's readings.
pub fn open(latest: impl Fn() -> Option<HardwareReadings> + 'static) {
    let existing = OPEN.with(|cell| cell.borrow().as_ref().map(|w| w.clone_strong()));
    if let Some(window) = existing {
        if window.window().is_visible() {
            bring_to_front(window.window());
            return;
        }
    }

    let window = match DiagnosticsWindow::new() {
        Ok(window) => window,
        Err(e) => {
            logger::error(&format!("Diagnostics window failed to build: {e}"));
            return;
        }
    };
    let first = snapshot_of(latest().unwrap_or_default());
    window.set_information_text(format_information(&first).into());
    window.set_sensors_text(format_sensors(&first).into());

    let timer = Rc::new(Timer::default());
    let weak = window.as_weak();
    timer.start(TimerMode::Repeated, REFRESH_INTERVAL, move || {
        let Some(window) = weak.upgrade() else { return };
        let snapshot = snapshot_of(latest().unwrap_or_default());
        // Assign only on change so the selection and scroll position survive a refresh.
        let information = format_information(&snapshot);
        if information.as_str() != window.get_information_text().as_str() {
            window.set_information_text(information.into());
        }
        let sensors = format_sensors(&snapshot);
        if sensors.as_str() != window.get_sensors_text().as_str() {
            window.set_sensors_text(sensors.into());
        }
    });

    let weak = window.as_weak();
    let close_timer = timer.clone();
    window.on_close_clicked(move || {
        close_timer.stop();
        if let Some(window) = weak.upgrade() {
            let _ = window.hide();
        }
    });
    let close_timer = timer.clone();
    window.window().on_close_requested(move || {
        close_timer.stop();
        slint::CloseRequestResponse::HideWindow
    });

    OPEN.with(|cell| *cell.borrow_mut() = Some(window.clone_strong()));
    if let Err(e) = window.show() {
        logger::error(&format!("Diagnostics window failed to show: {e}"));
    }
}
