#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub struct Rgb {
    pub r: u8,
    pub g: u8,
    pub b: u8,
}

impl Rgb {
    pub const fn new(r: u8, g: u8, b: u8) -> Rgb {
        Rgb { r, g, b }
    }
}

fn lerp_channel(a: u8, b: u8, t: f32) -> u8 {
    // round_ties_even matches C# Math.Round.
    (a as f32 + (b as f32 - a as f32) * t).round_ties_even() as u8
}

pub fn resolve_color(
    base: Rgb,
    temp_c: Option<f32>,
    warning: Rgb,
    danger: Rgb,
    warning_c: f32,
    danger_c: f32,
) -> Rgb {
    let danger_c = if danger_c <= warning_c { warning_c + 1.0 } else { danger_c };
    let temp = match temp_c {
        Some(t) if t > warning_c => t,
        _ => return base,
    };
    if temp >= danger_c {
        return danger;
    }
    let t = (temp - warning_c) / (danger_c - warning_c);
    Rgb::new(
        lerp_channel(base.r, warning.r, t),
        lerp_channel(base.g, warning.g, t),
        lerp_channel(base.b, warning.b, t),
    )
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn resolve_color_returns_base_at_or_below_warning() {
        let base = Rgb::new(10, 20, 30);
        let warning = Rgb::new(200, 120, 0);
        let danger = Rgb::new(255, 0, 0);
        assert_eq!(resolve_color(base, None, warning, danger, 60.0, 80.0), base);
        assert_eq!(resolve_color(base, Some(59.9), warning, danger, 60.0, 80.0), base);
        assert_eq!(resolve_color(base, Some(60.0), warning, danger, 60.0, 80.0), base);
    }

    #[test]
    fn resolve_color_returns_danger_at_or_above_danger() {
        let base = Rgb::new(0, 0, 0);
        let warning = Rgb::new(100, 50, 200);
        let danger = Rgb::new(255, 40, 40);
        assert_eq!(resolve_color(base, Some(80.0), warning, danger, 60.0, 80.0), danger);
        assert_eq!(resolve_color(base, Some(100.0), warning, danger, 60.0, 80.0), danger);
    }

    #[test]
    fn resolve_color_blends_between_thresholds() {
        let base = Rgb::new(0, 0, 0);
        let warning = Rgb::new(100, 50, 200);
        let danger = Rgb::new(255, 0, 0);
        assert_eq!(
            resolve_color(base, Some(70.0), warning, danger, 60.0, 80.0),
            Rgb::new(50, 25, 100)
        );
    }
}
