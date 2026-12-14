use super::color_scale::Rgb;
use ab_glyph::{Font, FontVec, OutlineCurve, Point};
use tiny_skia::{FillRule, Paint, PathBuilder, Pixmap, Transform};

/// Supersampled source; Windows downscales it to the tray's DPI-dependent size.
pub const ICON_SIZE: u32 = 64;
const ICON_PADDING: f32 = 2.0;

const FONT_CANDIDATES: [&str; 3] = [
    r"C:\Windows\Fonts\segoeuib.ttf",
    r"C:\Windows\Fonts\seguisb.ttf",
    r"C:\Windows\Fonts\arialbd.ttf",
];

/// First readable system bold font; None when none of the candidates loads.
pub fn load_system_font() -> Option<FontVec> {
    FONT_CANDIDATES
        .iter()
        .filter_map(|path| std::fs::read(path).ok())
        .find_map(|data| FontVec::try_from_vec(data).ok())
}

/// Draws `value` as straight, non-premultiplied RGBA. Scale comes from a same-length "8" reference box so digit size stays constant.
pub fn render_icon_rgba(font: &FontVec, value: &str, color: Rgb) -> Vec<u8> {
    let Some(mut pixmap) = Pixmap::new(ICON_SIZE, ICON_SIZE) else {
        return vec![0; (ICON_SIZE * ICON_SIZE * 4) as usize];
    };
    let reference_text = "8".repeat(value.chars().count());
    let reference = build_text_path(font, &reference_text);
    let actual = build_text_path(font, value);
    if let (Some((ref_path, ref_advance)), Some((path, advance))) = (reference, actual) {
        let bounds = ref_path.bounds();
        if bounds.width() > 0.0 && bounds.height() > 0.0 {
            let target = ICON_SIZE as f32 - ICON_PADDING * 2.0;
            let center = ICON_SIZE as f32 / 2.0;
            // Independent X/Y scale distorts the glyphs on purpose: legibility at 16px wins.
            let sx = target / bounds.width();
            let sy = target / bounds.height();
            let ref_cx = bounds.left() + bounds.width() / 2.0;
            let ref_cy = bounds.top() + bounds.height() / 2.0;
            // Align the actual advance-width center with the reference's, so "88" fills the box exactly.
            let shift_x = ref_advance / 2.0 - ref_cx - advance / 2.0;
            let transform = Transform::from_row(
                sx,
                0.0,
                0.0,
                sy,
                center + shift_x * sx,
                center - ref_cy * sy,
            );
            let mut paint = Paint::default();
            paint.set_color_rgba8(color.r, color.g, color.b, 255);
            paint.anti_alias = true;
            pixmap.fill_path(&path, &paint, FillRule::Winding, transform, None);
        }
    }
    pixmap
        .pixels()
        .iter()
        .flat_map(|p| {
            let c = p.demultiply();
            [c.red(), c.green(), c.blue(), c.alpha()]
        })
        .collect()
}

/// Lays the glyph outlines side by side in font units (y flipped down); also returns the total advance width.
fn build_text_path(font: &FontVec, value: &str) -> Option<(tiny_skia::Path, f32)> {
    let mut builder = PathBuilder::new();
    let mut pen_x = 0.0f32;
    let mut previous = None;
    for c in value.chars() {
        let id = font.glyph_id(c);
        if let Some(prev) = previous {
            pen_x += font.kern_unscaled(prev, id);
        }
        if let Some(outline) = font.outline(id) {
            append_curves(&mut builder, &outline.curves, pen_x);
        }
        pen_x += font.h_advance_unscaled(id);
        previous = Some(id);
    }
    builder.finish().map(|path| (path, pen_x))
}

fn append_curves(builder: &mut PathBuilder, curves: &[OutlineCurve], offset_x: f32) {
    let map = |p: Point| (p.x + offset_x, -p.y);
    let mut last_end: Option<Point> = None;
    for curve in curves {
        let (start, end) = match *curve {
            OutlineCurve::Line(a, b) => (a, b),
            OutlineCurve::Quad(a, _, b) => (a, b),
            OutlineCurve::Cubic(a, _, _, b) => (a, b),
        };
        // Curves are flat segments; a gap from the previous end starts a new contour.
        if last_end != Some(start) {
            if last_end.is_some() {
                builder.close();
            }
            let (x, y) = map(start);
            builder.move_to(x, y);
        }
        match *curve {
            OutlineCurve::Line(_, b) => {
                let (x, y) = map(b);
                builder.line_to(x, y);
            }
            OutlineCurve::Quad(_, c, b) => {
                let ((cx, cy), (x, y)) = (map(c), map(b));
                builder.quad_to(cx, cy, x, y);
            }
            OutlineCurve::Cubic(_, c1, c2, b) => {
                let ((c1x, c1y), (c2x, c2y), (x, y)) = (map(c1), map(c2), map(b));
                builder.cubic_to(c1x, c1y, c2x, c2y, x, y);
            }
        }
        last_end = Some(end);
    }
    if last_end.is_some() {
        builder.close();
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    fn pixel_alpha(buffer: &[u8], x: u32, y: u32) -> u8 {
        buffer[((y * ICON_SIZE + x) * 4 + 3) as usize]
    }

    #[test]
    fn render_icon_rgba_returns_64x64_rgba_buffer() {
        let Some(font) = load_system_font() else { return };
        let buffer = render_icon_rgba(&font, "54", Rgb::new(255, 255, 255));
        assert_eq!(buffer.len(), (ICON_SIZE * ICON_SIZE * 4) as usize);
    }

    #[test]
    fn render_icon_rgba_fills_near_all_edges() {
        // Skipped on a machine without the system fonts.
        let Some(font) = load_system_font() else { return };
        let buffer = render_icon_rgba(&font, "88", Rgb::new(255, 255, 255));
        let near = |range: std::ops::Range<u32>, horizontal: bool| {
            range.into_iter().any(|edge| {
                (0..ICON_SIZE).any(|i| {
                    let (x, y) = if horizontal { (i, edge) } else { (edge, i) };
                    pixel_alpha(&buffer, x, y) > 0
                })
            })
        };
        assert!(near(0..3, true), "top");
        assert!(near(ICON_SIZE - 3..ICON_SIZE, true), "bottom");
        assert!(near(0..3, false), "left");
        assert!(near(ICON_SIZE - 3..ICON_SIZE, false), "right");
    }

    #[test]
    fn render_icon_rgba_uses_requested_color() {
        let Some(font) = load_system_font() else { return };
        let color = Rgb::new(200, 40, 90);
        let buffer = render_icon_rgba(&font, "88", color);
        let opaque: Vec<&[u8]> = buffer.chunks_exact(4).filter(|p| p[3] == 255).collect();
        assert!(!opaque.is_empty());
        assert!(opaque.iter().all(|p| p[0] == 200 && p[1] == 40 && p[2] == 90));
    }

    fn ink_rows(buffer: &[u8]) -> (u32, u32) {
        let rows: Vec<u32> = (0..ICON_SIZE)
            .filter(|&y| (0..ICON_SIZE).any(|x| pixel_alpha(buffer, x, y) > 0))
            .collect();
        (rows[0], rows[rows.len() - 1])
    }

    fn first_ink_column(buffer: &[u8]) -> u32 {
        (0..ICON_SIZE)
            .find(|&x| (0..ICON_SIZE).any(|y| pixel_alpha(buffer, x, y) > 0))
            .unwrap()
    }

    #[test]
    fn render_icon_rgba_scale_is_constant_for_same_length() {
        let Some(font) = load_system_font() else { return };
        let white = Rgb::new(255, 255, 255);
        let a = render_icon_rgba(&font, "61", white);
        let b = render_icon_rgba(&font, "68", white);
        // '6' and '8' differ by under a row in glyph height, so allow 1px; the old stretch moved ~10px.
        let ((ta, ba), (tb, bb)) = (ink_rows(&a), ink_rows(&b));
        assert!(ta.abs_diff(tb) <= 1 && ba.abs_diff(bb) <= 1, "{ta}-{ba} vs {tb}-{bb}");
        // The leftmost ink is the shared '6', so its column must match.
        assert_eq!(first_ink_column(&a), first_ink_column(&b));
    }

    #[test]
    fn render_icon_rgba_dashes_do_not_fill_full_height() {
        let Some(font) = load_system_font() else { return };
        let buffer = render_icon_rgba(&font, "--", Rgb::new(255, 255, 255));
        let (top, bottom) = ink_rows(&buffer);
        assert!(((bottom - top + 1) as f32) < ICON_SIZE as f32 * 0.3);
    }
}
