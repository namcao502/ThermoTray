# Third-party notices

ThermoTray is built from the components below. Each keeps its own license.

## PawnIO and PawnIO.Modules

- `IntelMSR.bin` and `AMDFamily17.bin` come from PawnIO.Modules 0.2.12 by namazso, licensed under LGPL-2.1-or-later. They are embedded unmodified; the license text ships as `COPYING` next to the exe.
- Source and signed release: https://github.com/namazso/PawnIO.Modules (tag 0.2.12)
- The PawnIO driver and `PawnIOLib.dll` are not bundled. ThermoTray downloads the official installer from https://github.com/namazso/PawnIO.Setup after checking its SHA256 and signature.

## Slint

- The UI uses Slint (https://slint.dev) under the Slint Royalty-free license 2.0, which requires attribution: this product uses Slint.
- Slint is also available under GPL-3.0-only and a commercial license.

## Rust crates

| Crate | License |
|-------|---------|
| ab_glyph | Apache-2.0 |
| nvml-wrapper | MIT OR Apache-2.0 |
| raw-window-handle | MIT OR Apache-2.0 OR Zlib |
| serde, serde_json | MIT OR Apache-2.0 |
| sha2 | MIT OR Apache-2.0 |
| tiny-skia | BSD-3-Clause |
| tray-icon | MIT OR Apache-2.0 |
| ureq | MIT OR Apache-2.0 |
| windows | MIT OR Apache-2.0 |
| embed-resource (build) | MIT |

Transitive dependencies carry their own licenses; see `Cargo.lock` for the full list.
