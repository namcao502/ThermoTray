use std::path::{Path, PathBuf};

const DATA_DIR_NAME: &str = "ThermoTray";
/// The app's name before the rename to ThermoTray.
const LEGACY_DATA_DIR_NAME: &str = "TrayTemps";

fn app_data() -> PathBuf {
    std::env::var_os("APPDATA").map(PathBuf::from).unwrap_or_default()
}

/// `%APPDATA%\ThermoTray`.
pub fn data_dir() -> PathBuf {
    app_data().join(DATA_DIR_NAME)
}

pub fn settings_path() -> PathBuf {
    data_dir().join("settings.json")
}

pub fn log_path() -> PathBuf {
    data_dir().join("logs").join("app.log")
}

/// Moves `%APPDATA%\TrayTemps` to `%APPDATA%\ThermoTray` once, so settings survive the rename.
pub fn migrate_legacy_data_dir() -> std::io::Result<bool> {
    migrate_legacy_data_dir_in(&app_data())
}

/// Renames `<base>\TrayTemps` to `<base>\ThermoTray` when only the legacy folder exists.
pub fn migrate_legacy_data_dir_in(base: &Path) -> std::io::Result<bool> {
    let legacy = base.join(LEGACY_DATA_DIR_NAME);
    let current = base.join(DATA_DIR_NAME);
    if current.exists() || !legacy.is_dir() {
        return Ok(false);
    }
    std::fs::rename(&legacy, &current)?;
    Ok(true)
}

#[cfg(test)]
mod tests {
    use super::*;

    fn temp_base(name: &str) -> PathBuf {
        let dir = std::env::temp_dir().join("ThermoTrayTests").join(format!("paths-{name}-{}", std::process::id()));
        let _ = std::fs::remove_dir_all(&dir);
        std::fs::create_dir_all(&dir).unwrap();
        dir
    }

    #[test]
    fn migrate_moves_legacy_folder() {
        let base = temp_base("moves");
        std::fs::create_dir_all(base.join("TrayTemps")).unwrap();
        std::fs::write(base.join("TrayTemps").join("settings.json"), "{}").unwrap();

        assert!(migrate_legacy_data_dir_in(&base).unwrap());
        assert!(!base.join("TrayTemps").exists());
        assert_eq!(std::fs::read_to_string(base.join("ThermoTray").join("settings.json")).unwrap(), "{}");
        let _ = std::fs::remove_dir_all(&base);
    }

    #[test]
    fn migrate_keeps_existing_current_folder() {
        let base = temp_base("keeps");
        std::fs::create_dir_all(base.join("TrayTemps")).unwrap();
        std::fs::create_dir_all(base.join("ThermoTray")).unwrap();

        assert!(!migrate_legacy_data_dir_in(&base).unwrap());
        assert!(base.join("TrayTemps").exists());
        let _ = std::fs::remove_dir_all(&base);
    }

    #[test]
    fn migrate_without_legacy_folder_is_noop() {
        let base = temp_base("noop");

        assert!(!migrate_legacy_data_dir_in(&base).unwrap());
        assert!(!base.join("ThermoTray").exists());
        let _ = std::fs::remove_dir_all(&base);
    }
}
