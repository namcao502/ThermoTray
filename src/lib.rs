pub mod app;
pub mod common;
pub mod diagnostics;
pub mod hardware;
pub mod settings;
pub mod startup;
pub mod tray;
pub mod update;

/// Slint components generated from `ui/app.slint`.
pub mod ui {
    slint::include_modules!();
}
