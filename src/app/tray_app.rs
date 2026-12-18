use super::{message_box, SensorThread};
use crate::common::{logger, paths};
use crate::diagnostics::diagnostics_window;
use crate::hardware::{HardwareReadings, SensorReader};
use crate::settings::AppSettings;
use crate::startup::{SchtasksStartup, StartupControl};
use crate::tray::{load_system_font, render_icon_rgba, Rgb, TrayIconMode, TrayIconPresentation, TrayIconSlot, ICON_SIZE};
use crate::update::update_checker::{self, format_version};
use ab_glyph::FontVec;
use std::cell::RefCell;
use std::sync::Arc;
use tray_icon::menu::{CheckMenuItem, Menu, MenuEvent, MenuId, MenuItem, PredefinedMenuItem, Submenu};
use tray_icon::{Icon, TrayIcon, TrayIconBuilder, TrayIconEvent};
use windows::Win32::UI::WindowsAndMessaging::{
    IDYES, MB_ICONINFORMATION, MB_ICONQUESTION, MB_ICONWARNING, MB_OK, MB_YESNO,
};

thread_local! {
    // TrayIcon and Menu are !Send, so the app lives on the UI thread only.
    static APP: RefCell<Option<TrayApp>> = const { RefCell::new(None) };
}

/// Runs `f` on the UI-thread app; a re-entrant call (from a modal loop) is skipped rather than panicking.
fn with_app<R>(f: impl FnOnce(&mut TrayApp) -> R) -> Option<R> {
    APP.with(|cell| match cell.try_borrow_mut() {
        Ok(mut guard) => guard.as_mut().map(f),
        Err(_) => None,
    })
}

/// Last rendered value and color of one icon, like the C# `_lastCpuStr` / `_lastCpuRenderColor`.
#[derive(Default)]
struct RenderCache {
    visible: Option<bool>,
    drawn: Option<(String, Rgb)>,
}

pub struct TrayApp {
    settings: AppSettings,
    font: Option<FontVec>,
    primary: TrayIcon,
    secondary: TrayIcon,
    mode_items: Vec<(TrayIconMode, CheckMenuItem)>,
    startup_item: CheckMenuItem,
    diagnostics_item: MenuItem,
    update_item: MenuItem,
    exit_item: MenuItem,
    sensor: Option<SensorThread>,
    primary_cache: RenderCache,
    secondary_cache: RenderCache,
    last_tooltip: String,
}

impl TrayApp {
    /// Queues creation on the event loop: tray-icon must not build icons before the loop runs.
    /// The Slint platform must already be selected.
    pub fn start(reader: SensorReader) -> Result<(), String> {
        slint::invoke_from_event_loop(move || match TrayApp::new(reader) {
            Ok(app) => APP.with(|cell| *cell.borrow_mut() = Some(app)),
            Err(e) => {
                logger::error(&format!("Tray icon creation failed: {e}"));
                let _ = slint::quit_event_loop();
            }
        })
        .map_err(|e| e.to_string())
    }

    fn new(reader: SensorReader) -> Result<TrayApp, String> {
        let font = load_system_font();
        if font.is_none() {
            logger::error("No system font found (segoeuib, seguisb, arialbd); tray icons stay blank.");
        }

        let settings = AppSettings::load();
        let mode_items: Vec<(TrayIconMode, CheckMenuItem)> = TrayIconMode::ALL
            .iter()
            .map(|mode| (*mode, CheckMenuItem::new(mode.display_name(), true, *mode == settings.tray_mode(), None)))
            .collect();
        let mode_menu = Submenu::new("Icon display", true);
        for (_, item) in &mode_items {
            mode_menu.append(item).map_err(|e| e.to_string())?;
        }
        let start_enabled = settings.start_with_windows.unwrap_or_else(|| SchtasksStartup.is_enabled());
        let startup_item = CheckMenuItem::new("Start with Windows", true, start_enabled, None);
        let diagnostics_item = MenuItem::new("Diagnostics", true, None);
        let update_item = MenuItem::new("Check for updates", true, None);
        let exit_item = MenuItem::new("Exit", true, None);
        let menu = Menu::with_items(&[
            &mode_menu,
            &startup_item,
            &diagnostics_item,
            &update_item,
            &PredefinedMenuItem::separator(),
            &exit_item,
        ])
        .map_err(|e| e.to_string())?;

        let primary = build_icon(&menu)?;
        let secondary = build_icon(&menu)?;
        install_event_handlers();

        let sensor = SensorThread::start(reader, |readings| {
            let _ = slint::invoke_from_event_loop(move || {
                with_app(|app| app.apply_readings(&readings));
            });
        });

        Ok(TrayApp {
            settings,
            font,
            primary,
            secondary,
            mode_items,
            startup_item,
            diagnostics_item,
            update_item,
            exit_item,
            sensor: Some(sensor),
            primary_cache: RenderCache::default(),
            secondary_cache: RenderCache::default(),
            last_tooltip: String::new(),
        })
    }
}

fn blank_icon() -> Result<Icon, String> {
    Icon::from_rgba(vec![0; (ICON_SIZE * ICON_SIZE * 4) as usize], ICON_SIZE, ICON_SIZE).map_err(|e| e.to_string())
}

fn build_icon(menu: &Menu) -> Result<TrayIcon, String> {
    // Both icons share one menu; left click only feeds DoubleClick, like the C# NotifyIcon.
    TrayIconBuilder::new()
        .with_menu(Box::new(menu.clone()))
        .with_menu_on_left_click(false)
        .with_icon(blank_icon()?)
        .with_tooltip(super::APP_TITLE)
        .build()
        .map_err(|e| e.to_string())
}

/// Forwards menu events onto the event loop, where the app lives.
fn install_event_handlers() {
    MenuEvent::set_event_handler(Some(Arc::new(|event: MenuEvent| {
        let _ = slint::invoke_from_event_loop(move || on_menu(event.id));
    })));
}

enum MenuAction {
    SetMode(TrayIconMode),
    StartWithWindows,
    Diagnostics,
    CheckForUpdates,
    Exit,
}

fn on_menu(id: MenuId) {
    let action = with_app(|app| {
        if let Some((mode, _)) = app.mode_items.iter().find(|(_, item)| id == *item.id()) {
            Some(MenuAction::SetMode(*mode))
        } else if id == *app.startup_item.id() {
            Some(MenuAction::StartWithWindows)
        } else if id == *app.diagnostics_item.id() {
            Some(MenuAction::Diagnostics)
        } else if id == *app.update_item.id() {
            Some(MenuAction::CheckForUpdates)
        } else if id == *app.exit_item.id() {
            Some(MenuAction::Exit)
        } else {
            None
        }
    })
    .flatten();
    match action {
        Some(MenuAction::SetMode(mode)) => {
            with_app(|app| app.set_tray_mode(mode));
        }
        Some(MenuAction::StartWithWindows) => toggle_startup(),
        Some(MenuAction::Diagnostics) => {
            with_app(|app| app.open_diagnostics());
        }
        Some(MenuAction::CheckForUpdates) => check_for_updates(),
        Some(MenuAction::Exit) => exit_app(),
        None => {}
    }
}

/// Runs schtasks on the UI thread (about 100 ms); on failure the check reverts and the error is shown.
fn toggle_startup() {
    // muda already toggled the item, so its state is the wanted one.
    let Some(target) = with_app(|app| app.startup_item.is_checked()) else { return };
    match SchtasksStartup.try_set(target) {
        Ok(()) => {
            if let Err(e) = AppSettings::save_start_with_windows_to(&paths::settings_path(), target) {
                logger::error(&format!("Start with Windows save failed: {e}"));
            }
        }
        Err(message) => {
            with_app(|app| app.startup_item.set_checked(!target));
            // Modal box runs outside any TrayApp borrow.
            message_box(&format!("Could not change Start with Windows: {message}"), MB_OK | MB_ICONWARNING);
        }
    }
}

/// Network call off the UI thread; the item stays disabled until the result has been shown.
fn check_for_updates() {
    with_app(|app| app.update_item.set_enabled(false));
    std::thread::spawn(|| {
        let result = update_checker::fetch_latest_version();
        let _ = slint::invoke_from_event_loop(move || {
            // Message boxes run a modal loop, so they are shown outside any TrayApp borrow.
            if let Err(e) = report_update_result(result) {
                logger::error(&format!("Update check failed: {e}"));
                message_box(&format!("Could not check for updates: {e}"), MB_OK | MB_ICONWARNING);
            }
            with_app(|app| app.update_item.set_enabled(true));
        });
    });
}

fn report_update_result(result: Result<(u64, u64, u64), String>) -> Result<(), String> {
    let latest = result?;
    let current = update_checker::current_version();
    let current_text = format_version(current);
    if !update_checker::is_newer_release(latest, current) {
        message_box(&format!("ThermoTray {current_text} is up to date."), MB_OK | MB_ICONINFORMATION);
        return Ok(());
    }
    let prompt = format!(
        "ThermoTray {} is available (you have {current_text}). Install it now?",
        format_version(latest)
    );
    if message_box(&prompt, MB_YESNO | MB_ICONQUESTION) == IDYES {
        update_checker::start_installer().map_err(|e| e.to_string())?;
    }
    Ok(())
}

fn exit_app() {
    let app = APP.with(|cell| cell.try_borrow_mut().ok().and_then(|mut guard| guard.take()));
    if let Some(app) = app {
        app.shutdown();
    }
    let _ = slint::quit_event_loop();
}

impl TrayApp {
    pub fn apply_readings(&mut self, readings: &HardwareReadings) {
        let presentation = TrayIconPresentation::resolve(
            &self.settings,
            readings.cpu_temp_c,
            readings.gpu_temp_c,
            readings.gpu_temp_is_package,
        );
        self.apply_slot(true, &presentation.primary);
        self.apply_slot(false, &presentation.secondary);
    }

    fn apply_slot(&mut self, is_primary: bool, slot: &TrayIconSlot) {
        let (icon, cache) = if is_primary {
            (&self.primary, &mut self.primary_cache)
        } else {
            (&self.secondary, &mut self.secondary_cache)
        };
        if cache.visible != Some(slot.visible) {
            if let Err(e) = icon.set_visible(slot.visible) {
                logger::error(&format!("Tray icon visibility change failed: {e}"));
            }
            cache.visible = Some(slot.visible);
        }
        if !slot.visible {
            return;
        }

        // Like C#, the visible slot's tooltip goes on both icons.
        if slot.tooltip != self.last_tooltip {
            for target in [&self.primary, &self.secondary] {
                if let Err(e) = target.set_tooltip(Some(&slot.tooltip)) {
                    logger::error(&format!("Tray tooltip change failed: {e}"));
                }
            }
            self.last_tooltip = slot.tooltip.clone();
        }

        let key = (slot.value.clone(), slot.color);
        if cache.drawn.as_ref() == Some(&key) {
            return;
        }
        let rgba = match &self.font {
            Some(font) => render_icon_rgba(font, &slot.value, slot.color),
            None => vec![0; (ICON_SIZE * ICON_SIZE * 4) as usize],
        };
        let result = Icon::from_rgba(rgba, ICON_SIZE, ICON_SIZE)
            .map_err(|e| e.to_string())
            .and_then(|i| icon.set_icon(Some(i)).map_err(|e| e.to_string()));
        match result {
            Ok(()) => cache.drawn = Some(key),
            Err(e) => logger::error(&format!("Tray icon redraw failed: {e}")),
        }
    }

    /// Forces the next readings to redraw both icons, like C# `ResetIconCache`.
    pub fn reset_icon_cache(&mut self) {
        self.primary_cache = RenderCache::default();
        self.secondary_cache = RenderCache::default();
        self.last_tooltip.clear();
    }

    /// Picks up the settings file, syncs the mode checks and redraws.
    pub fn reload_settings(&mut self) {
        self.settings = AppSettings::load();
        // Keep the menu checks in step with the file, e.g. when the mode save failed.
        for (item_mode, item) in &self.mode_items {
            item.set_checked(*item_mode == self.settings.tray_mode());
        }
        self.reset_icon_cache();
    }

    /// Menu pick: persists only the mode, then redraws from the latest readings right away.
    fn set_tray_mode(&mut self, mode: TrayIconMode) {
        // muda toggles the clicked item itself, so force all four to the chosen state.
        for (item_mode, item) in &self.mode_items {
            item.set_checked(*item_mode == mode);
        }
        if let Err(e) = AppSettings::save_tray_mode_to(&paths::settings_path(), mode) {
            logger::error(&format!("Tray mode save failed: {e}"));
        }
        self.reload_settings();
        let readings = self.latest_readings();
        self.apply_readings(&readings);
    }

    /// Readings for Diagnostics, from the sensor thread's latest pass.
    pub fn latest_readings(&self) -> HardwareReadings {
        self.sensor.as_ref().map(SensorThread::latest).unwrap_or_default()
    }

    pub fn open_diagnostics(&mut self) {
        let _ = slint::invoke_from_event_loop(|| diagnostics_window::open(|| with_app(|app| app.latest_readings())));
    }

    /// Stops and joins the sensor thread (PawnIO closes there), then drops both icons.
    fn shutdown(mut self) {
        if let Some(sensor) = self.sensor.take() {
            sensor.stop();
        }
        TrayIconEvent::set_event_handler(None::<fn(TrayIconEvent)>);
        MenuEvent::set_event_handler(None);
        drop(self);
    }
}
