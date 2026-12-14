use raw_window_handle::{HasWindowHandle, RawWindowHandle};
use windows::Win32::Foundation::HWND;
use windows::Win32::UI::WindowsAndMessaging::{SetForegroundWindow, ShowWindow, SW_RESTORE};

/// The Win32 handle behind a shown Slint window; None before it has a native window.
pub fn hwnd_of(window: &slint::Window) -> Option<HWND> {
    let slint_handle = window.window_handle();
    match HasWindowHandle::window_handle(&slint_handle).ok()?.as_raw() {
        RawWindowHandle::Win32(handle) => Some(HWND(handle.hwnd.get() as *mut _)),
        _ => None,
    }
}

/// Shows an already-open window again: restores it if minimized and takes the foreground.
pub fn bring_to_front(window: &slint::Window) {
    let _ = window.show();
    if let Some(hwnd) = hwnd_of(window) {
        // SAFETY: hwnd belongs to a live window of this process.
        unsafe {
            let _ = ShowWindow(hwnd, SW_RESTORE);
            let _ = SetForegroundWindow(hwnd);
        }
    }
}
