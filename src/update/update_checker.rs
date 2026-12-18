use std::io;
use std::time::Duration;
use windows::core::{w, HSTRING, PCWSTR};
use windows::Win32::UI::Shell::ShellExecuteW;
use windows::Win32::UI::WindowsAndMessaging::SW_SHOWNORMAL;

pub const LATEST_RELEASE_URL: &str = "https://github.com/namcao502/ThermoTray/releases/latest";

const TAG_SEGMENT: &str = "/tag/";

/// Reads `major.minor[.patch[.revision]]` from the `/tag/` redirect, like C# `Version.TryParse`.
pub fn parse_release_version(location: Option<&str>) -> Option<(u64, u64, u64)> {
    let location = location?;
    let tag_index = location.rfind(TAG_SEGMENT)?;
    let tag = location[tag_index + TAG_SEGMENT.len()..].trim_start_matches(['v', 'V']);
    let parts: Vec<u64> = tag.split('.').map(|p| p.parse::<u64>().ok()).collect::<Option<_>>()?;
    if parts.len() < 2 || parts.len() > 4 {
        return None;
    }
    Some((parts[0], parts[1], parts.get(2).copied().unwrap_or(0)))
}

pub fn is_newer_release(latest: (u64, u64, u64), current: (u64, u64, u64)) -> bool {
    latest > current
}

pub fn current_version() -> (u64, u64, u64) {
    let parse = |s: &str| s.parse::<u64>().unwrap_or(0);
    (
        parse(env!("CARGO_PKG_VERSION_MAJOR")),
        parse(env!("CARGO_PKG_VERSION_MINOR")),
        parse(env!("CARGO_PKG_VERSION_PATCH")),
    )
}

pub fn format_version(version: (u64, u64, u64)) -> String {
    format!("{}.{}.{}", version.0, version.1, version.2)
}

/// The redirect target of /releases/latest carries the tag, so no GitHub API or JSON is needed.
pub fn fetch_latest_version() -> Result<(u64, u64, u64), String> {
    let agent: ureq::Agent = ureq::Agent::config_builder()
        .max_redirects(0)
        .http_status_as_error(false)
        .timeout_global(Some(Duration::from_secs(10)))
        .user_agent("ThermoTray-UpdateCheck")
        .build()
        .into();
    let response = agent.head(LATEST_RELEASE_URL).call().map_err(|e| e.to_string())?;
    let location = response.headers().get("location").and_then(|v| v.to_str().ok());
    parse_release_version(location).ok_or_else(|| format!("No release found (HTTP {}).", response.status().as_u16()))
}

/// Opens a visible PowerShell window running the one-line installer.
pub fn start_installer() -> io::Result<()> {
    // The child inherits this process's admin token, so no second UAC prompt appears.
    let parameters = HSTRING::from(format!(
        "-NoProfile -NoExit -ExecutionPolicy Bypass -Command \"irm {LATEST_RELEASE_URL}/download/install.ps1 | iex\""
    ));
    // SAFETY: every string argument is a live, NUL-terminated HSTRING for the duration of the call.
    let result = unsafe { ShellExecuteW(None, w!("open"), w!("powershell.exe"), &parameters, PCWSTR::null(), SW_SHOWNORMAL) };
    // ShellExecuteW reports success with a value greater than 32.
    if result.0 as isize > 32 {
        Ok(())
    } else {
        Err(io::Error::last_os_error())
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn parse_release_version_from_tag_redirect() {
        let v = parse_release_version(Some("https://github.com/namcao502/ThermoTray/releases/tag/v1.2.3"));
        assert_eq!(v, Some((1, 2, 3)));
    }

    #[test]
    fn parse_release_version_without_v_prefix() {
        let v = parse_release_version(Some("https://github.com/namcao502/ThermoTray/releases/tag/2.0"));
        assert_eq!(v, Some((2, 0, 0)));
    }

    #[test]
    fn parse_release_version_none_without_tag() {
        assert_eq!(parse_release_version(None), None);
        assert_eq!(parse_release_version(Some("")), None);
        assert_eq!(parse_release_version(Some("https://github.com/namcao502/ThermoTray/releases")), None);
        assert_eq!(parse_release_version(Some("https://github.com/namcao502/ThermoTray/releases/tag/nightly")), None);
    }

    #[test]
    fn is_newer_release_compares_versions() {
        assert!(is_newer_release((1, 0, 1), (1, 0, 0)));
        assert!(is_newer_release((1, 1, 0), (1, 0, 9)));
        assert!(!is_newer_release((1, 0, 0), (1, 0, 0)));
        assert!(!is_newer_release((1, 0, 0), (1, 0, 1)));
    }

    #[test]
    fn current_version_matches_package() {
        let tag = concat!("x/tag/v", env!("CARGO_PKG_VERSION"));
        assert_eq!(Some(current_version()), parse_release_version(Some(tag)));
    }
}
