# Changelog

## 1.0.1

### Fixed

- [#1](https://github.com/mahdiit/Gufel.QrRender/issues/1) — `SvgQrCode.GetGraphic` now throws `ArgumentException` before drawing when a linear or radial fill lacks a second color. Set `Colors.Gradient` to the second color or choose `QrColorType.Solid` for a single color.
