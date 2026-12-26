# Changelog

## 1.0.2

### Fixed

- [#2](https://github.com/mahdiit/Gufel.QrRender/issues/2) — QR codes now fit the requested `BoxSize` with equal margins, including when module widths are fractional. `GetGraphic` returns the requested size, excluding the quiet zone. SVG coordinates use a decimal point in every culture.
- Centered the raster logo area at one quarter of the QR width and declared the image link namespace so XML readers can parse its bounds.

## 1.0.1

### Fixed

- [#1](https://github.com/mahdiit/Gufel.QrRender/issues/1) — `SvgQrCode.GetGraphic` now throws `ArgumentException` before drawing when a linear or radial fill lacks a second color. Set `Colors.Gradient` to the second color or choose `QrColorType.Solid` for a single color.
