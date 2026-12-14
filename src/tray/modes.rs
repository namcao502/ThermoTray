#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum TrayIconMode {
    CpuAndGpu,
    Hottest,
    CpuOnly,
    GpuOnly,
}

impl TrayIconMode {
    pub const ALL: [TrayIconMode; 4] = [
        TrayIconMode::CpuAndGpu,
        TrayIconMode::Hottest,
        TrayIconMode::CpuOnly,
        TrayIconMode::GpuOnly,
    ];

    /// Case-insensitive; unknown values fall back to `CpuAndGpu`.
    pub fn parse(value: &str) -> TrayIconMode {
        Self::ALL
            .into_iter()
            .find(|m| m.as_str().eq_ignore_ascii_case(value))
            .unwrap_or(TrayIconMode::CpuAndGpu)
    }

    /// The value stored in settings.json.
    pub fn as_str(self) -> &'static str {
        match self {
            TrayIconMode::CpuAndGpu => "CpuAndGpu",
            TrayIconMode::Hottest => "Hottest",
            TrayIconMode::CpuOnly => "CpuOnly",
            TrayIconMode::GpuOnly => "GpuOnly",
        }
    }

    pub fn display_name(self) -> &'static str {
        match self {
            TrayIconMode::CpuAndGpu => "CPU and GPU",
            TrayIconMode::Hottest => "Hottest temperature",
            TrayIconMode::CpuOnly => "CPU only",
            TrayIconMode::GpuOnly => "GPU only",
        }
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn tray_mode_parse_is_case_insensitive_and_defaults() {
        assert_eq!(TrayIconMode::parse("hottest"), TrayIconMode::Hottest);
        assert_eq!(TrayIconMode::parse("GPUONLY"), TrayIconMode::GpuOnly);
        assert_eq!(TrayIconMode::parse("bogus"), TrayIconMode::CpuAndGpu);
        assert_eq!(TrayIconMode::parse(""), TrayIconMode::CpuAndGpu);
    }
}
