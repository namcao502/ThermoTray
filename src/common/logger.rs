use super::paths::log_path;
use std::fs::{self, OpenOptions};
use std::io::Write;
use std::path::Path;
use windows::Win32::System::SystemInformation::GetLocalTime;

pub fn info(message: &str) {
    write_to(&log_path(), "INFO", message);
}

pub fn error(message: &str) {
    write_to(&log_path(), "ERROR", message);
}

/// Appends `[yyyy-MM-dd HH:mm:ss] [LEVEL] msg\r\n`; every I/O failure is swallowed.
pub fn write_to(path: &Path, level: &str, message: &str) {
    let _ = try_write(path, level, message);
}

fn try_write(path: &Path, level: &str, message: &str) -> std::io::Result<()> {
    if let Some(dir) = path.parent() {
        fs::create_dir_all(dir)?;
    }
    // SAFETY: GetLocalTime has no preconditions and returns the struct by value.
    let t = unsafe { GetLocalTime() };
    let line = format!(
        "[{:04}-{:02}-{:02} {:02}:{:02}:{:02}] [{}] {}\r\n",
        t.wYear, t.wMonth, t.wDay, t.wHour, t.wMinute, t.wSecond, level, message
    );
    let mut file = OpenOptions::new().create(true).append(true).open(path)?;
    file.write_all(line.as_bytes())
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn logger_write_to_appends_timestamped_line() {
        let dir = std::env::temp_dir().join("ThermoTrayTests").join(format!("logger-{}", std::process::id()));
        let path = dir.join("app.log");
        write_to(&path, "INFO", "hello");
        let log = fs::read_to_string(&path).unwrap();
        let _ = fs::remove_dir_all(&dir);
        assert!(log.starts_with('['));
        assert!(log.contains("] [INFO] hello\r\n"));
    }
}
