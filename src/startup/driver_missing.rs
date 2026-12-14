use super::pawnio_installer::{install_pawnio, PAWNIO_FALLBACK_URL};
use crate::common::logger;
use crate::ui::DriverMissingWindow;
use slint::ComponentHandle;
use std::cell::RefCell;
use std::rc::Rc;
use windows::core::{w, HSTRING};
use windows::Win32::UI::Shell::ShellExecuteW;
use windows::Win32::UI::WindowsAndMessaging::SW_SHOWNORMAL;

const MAX_MESSAGE_CHARS: usize = 82;

thread_local! {
    // Keeps the dialog alive while it is shown; cleared when it closes.
    static OPEN: RefCell<Option<DriverMissingWindow>> = const { RefCell::new(None) };
    // Not Send, so the worker thread's result handler reads it here instead of capturing it.
    static RECHECK: RefCell<Option<Rc<dyn Fn()>>> = const { RefCell::new(None) };
}

/// Cuts a message to the dialog's width budget, ending in "...".
pub(crate) fn shorten(message: &str) -> String {
    if message.chars().count() <= MAX_MESSAGE_CHARS {
        return message.to_string();
    }
    let kept: String = message.chars().take(MAX_MESSAGE_CHARS - 3).collect();
    format!("{kept}...")
}

fn open_fallback_page() {
    // SAFETY: both strings are live NUL-terminated wide strings for the call.
    unsafe {
        ShellExecuteW(None, w!("open"), &HSTRING::from(PAWNIO_FALLBACK_URL), None, None, SW_SHOWNORMAL);
    }
}

/// Shows the dialog without a nested loop. `on_recheck` runs after a successful install, `on_closed` after Close or X.
pub fn show(on_recheck: impl Fn() + 'static, on_closed: impl Fn() + 'static) {
    let window = match DriverMissingWindow::new() {
        Ok(window) => window,
        Err(e) => {
            logger::error(&format!("Driver dialog failed to build: {e}"));
            on_closed();
            return;
        }
    };
    RECHECK.with(|cell| *cell.borrow_mut() = Some(Rc::new(on_recheck)));
    let on_closed = Rc::new(on_closed);

    let weak = window.as_weak();
    window.on_install_clicked(move || {
        let Some(window) = weak.upgrade() else { return };
        window.set_busy(true);
        window.set_install_label("Installing...".into());
        window.set_message("Downloading PawnIO installer.\nFollow the installer prompts when\nit opens.".into());
        let weak = weak.clone();
        std::thread::spawn(move || {
            let result = install_pawnio();
            let _ = slint::invoke_from_event_loop(move || {
                let Some(window) = weak.upgrade() else { return };
                if result.success {
                    logger::info("PawnIO installer finished; requesting driver recheck.");
                    close(&window);
                    let on_recheck = RECHECK.with(|cell| cell.borrow_mut().take());
                    if let Some(on_recheck) = on_recheck {
                        on_recheck();
                    }
                    return;
                }
                window.set_busy(false);
                window.set_install_label("Try Again".into());
                window.set_message(format!("Automatic install failed.\n{}", shorten(&result.message)).into());
                window.set_show_fallback(true);
            });
        });
    });

    window.on_fallback_clicked(open_fallback_page);

    let weak = window.as_weak();
    let closed = on_closed.clone();
    window.on_close_clicked(move || {
        if let Some(window) = weak.upgrade() {
            close(&window);
        }
        closed();
    });
    window.window().on_close_requested(move || {
        OPEN.with(|cell| cell.borrow_mut().take());
        on_closed();
        slint::CloseRequestResponse::HideWindow
    });

    OPEN.with(|cell| *cell.borrow_mut() = Some(window.clone_strong()));
    if let Err(e) = window.show() {
        logger::error(&format!("Driver dialog failed to show: {e}"));
    }
}

fn close(window: &DriverMissingWindow) {
    let _ = window.hide();
    OPEN.with(|cell| cell.borrow_mut().take());
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn shorten_keeps_short_messages() {
        assert_eq!(shorten("short"), "short");
    }

    #[test]
    fn shorten_cuts_long_messages_to_82_chars() {
        let cut = shorten(&"x".repeat(200));
        assert_eq!(cut.chars().count(), 82);
        assert!(cut.ends_with("..."));
    }
}
