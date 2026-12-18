use crate::common::logger;
use std::os::windows::process::CommandExt;
use std::process::Command;

const TASK_NAME: &str = "ThermoTray";
const CREATE_NO_WINDOW: u32 = 0x0800_0000;

pub trait StartupControl {
    fn is_enabled(&self) -> bool;
    fn try_set(&self, enable: bool) -> Result<(), String>;
}

/// "Start with Windows" through a Task Scheduler logon task, like the C# `StartupService`.
pub struct SchtasksStartup;

/// First non-empty line of stderr, else stdout, else the exit code; capped at 200 characters.
pub fn extract_message(stderr: &str, stdout: &str, exit_code: i32) -> String {
    let first_line = |text: &str| text.lines().map(str::trim).find(|l| !l.is_empty()).map(str::to_string);
    let line = first_line(stderr)
        .or_else(|| first_line(stdout))
        .unwrap_or_else(|| format!("schtasks returned exit code {exit_code}."));
    if line.chars().count() > 200 {
        let kept: String = line.chars().take(197).collect();
        format!("{kept}...")
    } else {
        line
    }
}

struct SchtasksOutput {
    exit_code: i32,
    stdout: String,
    stderr: String,
}

fn run_schtasks(args: &[&str]) -> std::io::Result<SchtasksOutput> {
    let output = Command::new("schtasks").args(args).creation_flags(CREATE_NO_WINDOW).output()?;
    Ok(SchtasksOutput {
        exit_code: output.status.code().unwrap_or(-1),
        stdout: String::from_utf8_lossy(&output.stdout).into_owned(),
        stderr: String::from_utf8_lossy(&output.stderr).into_owned(),
    })
}

fn failure(enable: bool, message: &str) -> String {
    let verb = if enable { "register" } else { "remove" };
    logger::error(&format!("StartupService.TrySet({enable}) failed: {message}"));
    format!("Could not {verb} startup task: {message}")
}

impl StartupControl for SchtasksStartup {
    fn is_enabled(&self) -> bool {
        match run_schtasks(&["/query", "/tn", TASK_NAME]) {
            Ok(output) => output.exit_code == 0,
            Err(e) => {
                logger::error(&format!("StartupService.IsEnabled failed: {e}"));
                false
            }
        }
    }

    fn try_set(&self, enable: bool) -> Result<(), String> {
        if !enable && !self.is_enabled() {
            return Ok(());
        }
        let result = if enable {
            let exe = std::env::current_exe().map_err(|e| failure(true, &e.to_string()))?;
            let command = format!("\"{}\"", exe.display());
            run_schtasks(&["/create", "/tn", TASK_NAME, "/tr", &command, "/sc", "onlogon", "/rl", "highest", "/f"])
        } else {
            run_schtasks(&["/delete", "/tn", TASK_NAME, "/f"])
        };
        match result {
            Ok(output) if output.exit_code == 0 => {
                logger::info(if enable { "Startup task registered." } else { "Startup task removed." });
                Ok(())
            }
            Ok(output) => Err(failure(enable, &extract_message(&output.stderr, &output.stdout, output.exit_code))),
            Err(e) => Err(failure(enable, &e.to_string())),
        }
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn extract_message_prefers_stderr_first_line() {
        let message = extract_message("ERROR: Access denied\r\nsecond\r\n", "out line", 1);
        assert_eq!(message, "ERROR: Access denied");
    }

    #[test]
    fn extract_message_falls_back_to_exit_code() {
        assert_eq!(extract_message("  \r\n", "", 5), "schtasks returned exit code 5.");
        assert_eq!(extract_message("", "\nfrom stdout\n", 1), "from stdout");
    }

    #[test]
    fn extract_message_truncates_long_line() {
        let message = extract_message(&"x".repeat(300), "", 1);
        assert_eq!(message.chars().count(), 200);
        assert!(message.ends_with("..."));
    }
}
