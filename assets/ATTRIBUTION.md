# Asset attributions

## `src/Beam.Tray/Assets/high-beam.svg` and the rasters generated from it

Original artwork for Beam, covered by the repository's MIT license. It draws the standard
dashboard "high beam" symbol (a D-shaped headlamp with straight rays) in the brand cyan,
Pantone 638C (`#00AED8`), with a deep `#0080B4` edge. No third-party artwork is used.

Releases up to 0.3.2 used an adaptation of the "High beam" icon by I Create Stuff from
[The Noun Project](https://thenounproject.com/icon/high-beam-497871/), licensed under
[CC BY 3.0](https://creativecommons.org/licenses/by/3.0/).

The SVG is the single source of truth for every raster asset; nothing is hand-edited in
the rasters:

- `installer/generate-icon.ps1` (via `installer/render-icon.fsx`, Svg.NET) renders it into
  the multi-size `src/Beam.Tray/Assets/app.ico` (exe icon + installer icon), the 512 px
  `src/Beam.Tray/Assets/high-beam.png` (halo included), and `assets/beam-256.png`
  (plain cyan, halo dropped).
- The tray app embeds the pre-coloured `high-beam.png` and draws it for the NotifyIcon
  (`TrayService.DrawBeamIcon`) — the colours are baked into the raster because GDI+
  `ImageAttributes` colour matrices are silently ignored by System.Drawing.Common, so
  runtime tinting does not work.
