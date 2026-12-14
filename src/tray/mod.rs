pub mod color_scale;
pub mod modes;
pub mod presentation;
pub mod render;

pub use color_scale::{resolve_color, Rgb};
pub use modes::TrayIconMode;
pub use presentation::{TrayIconPresentation, TrayIconSlot};
pub use render::{load_system_font, render_icon_rgba, ICON_SIZE};
