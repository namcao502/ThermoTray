use crate::common::{logger, paths};
use crate::tray::TrayIconMode;
use serde::{Deserialize, Serialize};
use std::io;
use std::path::Path;

/// Field names are PascalCase to stay compatible with the C# settings.json.
/// Unknown keys (retired color and temperature settings) are ignored on load.
#[derive(Serialize, Deserialize, Clone, Debug, PartialEq)]
#[serde(rename_all = "PascalCase", default)]
pub struct AppSettings {
    pub tray_icon_mode: String,
    pub start_with_windows: Option<bool>,
}

impl Default for AppSettings {
    fn default() -> AppSettings {
        AppSettings {
            tray_icon_mode: TrayIconMode::CpuAndGpu.as_str().to_string(),
            start_with_windows: None,
        }
    }
}

impl AppSettings {
    pub fn load() -> AppSettings {
        Self::load_from(&paths::settings_path())
    }

    pub fn load_from(path: &Path) -> AppSettings {
        if !path.exists() {
            return AppSettings::default();
        }
        let result = std::fs::read_to_string(path)
            .map_err(|e| e.to_string())
            .and_then(|json| serde_json::from_str::<AppSettings>(&json).map_err(|e| e.to_string()));
        match result {
            Ok(settings) => settings,
            Err(message) => {
                logger::error(&format!("AppSettings.Load failed: {message}"));
                AppSettings::default()
            }
        }
    }

    pub fn save(&self) -> io::Result<()> {
        self.save_to(&paths::settings_path())?;
        logger::info("Settings saved.");
        Ok(())
    }

    pub fn save_to(&self, path: &Path) -> io::Result<()> {
        if let Some(dir) = path.parent() {
            std::fs::create_dir_all(dir)?;
        }
        let json = serde_json::to_string_pretty(self).map_err(io::Error::other)?;
        std::fs::write(path, json)
    }

    /// Re-reads the file, changes only the tray mode and saves, so other keys are never clobbered.
    pub fn save_tray_mode_to(path: &Path, mode: TrayIconMode) -> io::Result<AppSettings> {
        let mut settings = Self::load_from(path);
        settings.tray_icon_mode = mode.as_str().to_string();
        settings.save_to(path)?;
        Ok(settings)
    }

    /// Same load-change-save as the mode, for the startup flag.
    pub fn save_start_with_windows_to(path: &Path, enabled: bool) -> io::Result<AppSettings> {
        let mut settings = Self::load_from(path);
        settings.start_with_windows = Some(enabled);
        settings.save_to(path)?;
        Ok(settings)
    }

    pub fn tray_mode(&self) -> TrayIconMode {
        TrayIconMode::parse(&self.tray_icon_mode)
    }
}

#[cfg(test)]
mod tests {
    use super::*;
    use std::path::PathBuf;

    fn temp_file(name: &str) -> PathBuf {
        let dir = std::env::temp_dir()
            .join("ThermoTrayTests")
            .join(format!("{}-{}-{name}", std::process::id(), line!()));
        let _ = std::fs::remove_dir_all(&dir);
        dir.join("settings.json")
    }

    #[test]
    fn load_from_returns_defaults_when_file_missing() {
        let path = temp_file("missing");
        assert_eq!(AppSettings::load_from(&path), AppSettings::default());
    }

    #[test]
    fn load_from_returns_defaults_when_json_invalid() {
        let path = temp_file("invalid");
        std::fs::create_dir_all(path.parent().unwrap()).unwrap();
        std::fs::write(&path, "{ not json").unwrap();
        assert_eq!(AppSettings::load_from(&path), AppSettings::default());
    }

    #[test]
    fn load_from_reads_csharp_written_file() {
        let path = temp_file("csharp");
        std::fs::create_dir_all(path.parent().unwrap()).unwrap();
        let json = "{
  \"TrayIconMode\": \"Hottest\",
  \"StartWithWindows\": true
}";
        std::fs::write(&path, json).unwrap();
        let s = AppSettings::load_from(&path);
        assert_eq!(s.tray_mode(), TrayIconMode::Hottest);
        assert_eq!(s.start_with_windows, Some(true));
    }

    #[test]
    fn load_from_ignores_legacy_color_keys() {
        let path = temp_file("legacy");
        std::fs::create_dir_all(path.parent().unwrap()).unwrap();
        let json = "{\"CpuColor\": \"#112233\", \"GpuColor\": \"#76B900\", \"WarningColor\": \"#FF8C00\", \"DangerColor\": \"#FF2828\", \"WarningTemperatureC\": 70, \"DangerTemperatureC\": 80, \"TrayIconMode\": \"GpuOnly\"}";
        std::fs::write(&path, json).unwrap();
        let s = AppSettings::load_from(&path);
        assert_eq!(s.tray_mode(), TrayIconMode::GpuOnly);
        assert_eq!(s.start_with_windows, None);
    }

    #[test]
    fn save_to_then_load_from_round_trips() {
        let path = temp_file("roundtrip");
        let settings = AppSettings {
            tray_icon_mode: "GpuOnly".to_string(),
            start_with_windows: Some(true),
            ..AppSettings::default()
        };
        settings.save_to(&path).unwrap();
        assert_eq!(AppSettings::load_from(&path), settings);
    }

    #[test]
    fn save_tray_mode_changes_only_the_mode() {
        let path = temp_file("mode");
        let original = AppSettings { start_with_windows: Some(true), ..AppSettings::default() };
        original.save_to(&path).unwrap();
        let saved = AppSettings::save_tray_mode_to(&path, TrayIconMode::GpuOnly).unwrap();
        assert_eq!(saved, AppSettings { tray_icon_mode: "GpuOnly".to_string(), ..original });
        assert_eq!(AppSettings::load_from(&path), saved);
    }

    #[test]
    fn save_start_with_windows_changes_only_that_field() {
        let path = temp_file("startup");
        let original = AppSettings { tray_icon_mode: "Hottest".to_string(), ..AppSettings::default() };
        original.save_to(&path).unwrap();
        let saved = AppSettings::save_start_with_windows_to(&path, true).unwrap();
        assert_eq!(saved, AppSettings { start_with_windows: Some(true), ..original });
        assert_eq!(AppSettings::load_from(&path), saved);
    }
}
