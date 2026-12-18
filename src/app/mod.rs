pub mod native_window;
pub mod sensor_thread;
pub mod tray_app;

pub use sensor_thread::SensorThread;
pub use tray_app::TrayApp;

use windows::core::HSTRING;
use windows::Win32::UI::WindowsAndMessaging::{MessageBoxW, MESSAGEBOX_RESULT, MESSAGEBOX_STYLE};

pub const APP_TITLE: &str = "ThermoTray";

/// Modal `MessageBoxW` titled "ThermoTray"; never call it while the `TrayApp` is borrowed.
pub fn message_box(text: &str, style: MESSAGEBOX_STYLE) -> MESSAGEBOX_RESULT {
    // SAFETY: both strings are live NUL-terminated HSTRINGs for the duration of the call.
    unsafe { MessageBoxW(None, &HSTRING::from(text), &HSTRING::from(APP_TITLE), style) }
}
