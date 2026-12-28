# Changelog

## 2.3.0

### Added

- [#73](https://github.com/mahdiit/Gufel.QrRender/issues/73) ? Added opt-in logo options on `QrRenderOption` (`LogoBackground` backing plate, module-based `LogoPadding` and configurable `LogoBoxRatio`), all defaulting to the previous SVG output, plus `QrRenderDiagnostics.Check(option, eccLevel, moduleCount)` warnings for low contrast, logos above 20%, logos with ECC below H, quiet zones below 4 modules, and small `BoxSize`. Templates 5 and 7 now configure the new logo options through the catalog API/EF Core storage, and the README documents logo + ECC H guidance.

### Fixed

- [#73](https://github.com/mahdiit/Gufel.QrRender/issues/73) ? Fixed the remaining dense-payload template decode failures: template 5 (Twitter) uses a contrast-compliant blue and template 7 (VK) renders the Instagram logo inside a white plate with 2-module padding. `known-decode-failures.json` is now empty and all 174 template decode cases pass; reviewed visual baselines for templates 5 and 7 were updated.

## 2.2.0

### Added

- [#71](https://github.com/mahdiit/Gufel.QrRender/issues/71) — Added EF Core catalog storage with SQLite and PostgreSQL provider selection, migrations, and one-time import of the 29 built-in templates, 389 graphics, and 7 logos. Added `/api/templates` and `/api/assets` list, detail, create, replace, and delete endpoints with validation, reference protection, and conflict handling; `GET /QrCode` and `POST /QrCode` now resolve templates and assets from the live catalog while preserving existing render contracts. Added persistent Docker configurations, container smoke tests, catalog management and storage documentation, and moved all API integration tests into the new `Gufel.QrRender.IntegrationTests` project, with SQLite and PostgreSQL test coverage wired into CI and release workflows.

## 2.1.2

### Changed

- [#60](https://github.com/mahdiit/Gufel.QrRender/issues/60) — Enforced code quality and test coverage gates across the solution and CI/CD. `Directory.Build.props` now enables .NET analyzers at `latest-recommended` with `TreatWarningsAsErrors=true` and emits per-project Roslyn SARIF logs, all existing compiler/analyzer warnings are resolved, and `coverage.runsettings` scopes coverage to the library packages and API controller while excluding sample apps, tooling, host bootstrap, and generated code. Added `eng/Check-Coverage.ps1` to fail the build below 90% line or 90% branch coverage, expanded tests across LogoLoader, StaticLogoRepository, DesignPack, StaticResourceRepository, SvgQrCode, SkiaSharpExport, MagickNetExport, MagickRasterLogoLoader, InkscapeExportBuilder, LicenseManager, and QrCodeController, and wired coverage reports, static-analysis reports, and threshold checks into both `ci.yml` and `release.yml`. The rules, exclusions, and the single documented Inkscape naming suppression are recorded in [docs/quality-gates.md](docs/quality-gates.md).

## 2.1.1

### Added

- [#40](https://github.com/mahdiit/Gufel.QrRender/issues/40) — Added a repeatable template regression suite covering all 29 built-in templates at ECC M for a greeting, the sample GitHub URL, and 120 repeated characters at 200 and 560 px (174 decode cases), plus reviewed SkiaSharp visual baselines for corner geometry, gradients, and logos. Failures report the template ID, payload case, dimensions, and exporter and save the generated image and visual diff under `TestResults/template-regression`; existing decode failures are tracked explicitly, visual baseline updates are review-gated, and the single local/CI command is documented in [docs/template-regression-tests.md](docs/template-regression-tests.md).

## 2.1.0

### Changed

- [#39](https://github.com/mahdiit/Gufel.QrRender/issues/39) — The core `Gufel.QrRender` package now contains only SVG rendering and its resources (`Gufel.QrRender.Models`, `Gufel.EcdKey`, and `QRCoder` dependencies). SkiaSharp, Magick.NET, and Inkscape conversion moved to optional `Gufel.QrRender.SkiaSharp`, `Gufel.QrRender.MagickNet`, and `Gufel.QrRender.Inkscape` packages with unchanged export namespaces. Raster logo loading now requires `Gufel.QrRender.MagickNet` and `MagickRasterLogoLoader` (registered as `IRasterLogoLoader`); the core `LogoLoader` throws a migration error for raster logos without it while SVG logos continue to work. Isolated samples for the SVG-only core and each converter, package dependency tests, and before/after restored-dependency and package-size measurements are recorded in [docs/package-split.md](docs/package-split.md).

## 2.0.32

### Changed

- [#38](https://github.com/mahdiit/Gufel.QrRender/issues/38) — `SkiaSharpExport` now provides stream-based `SvgToPng(Stream, Stream)` and `SvgToPdf(Stream, Stream)` overloads, and the sample API defaults `serviceType` to SkiaSharp for PNG/PDF conversions, rendering them in memory without temporary files while SVG still returns directly. `MagicNet` and `Inkscape` remain selectable alternatives. Latency, allocations, dimensions, gradients, logos, decode results, and PDF quality across all three backends are recorded in [docs/in-memory-export.md](docs/in-memory-export.md).

## 2.0.31

### Changed

- [#37](https://github.com/mahdiit/Gufel.QrRender/issues/37) — Quiet zones can now be expressed in modules via `QrRenderOption.QuietZoneModules` (default `4`) and are resolved against the final module size, so the same module margin surrounds short and dense payloads at every `BoxSize`; the viewport, background and layer placement all use that resolved margin. Explicit pixel `QuietZone` values, including `0`, still take precedence over the automatic module margin, and templates accept `QuietZoneModules`; callers that need the previous 7% pixel margin can set `QuietZone` explicitly.

## 2.0.30

### Changed

- [#36](https://github.com/mahdiit/Gufel.QrRender/issues/36) — Styled QR bodies now define each distinct module shape once in `<defs>` and place instances with `<use xlink:href>`, using per-render IDs with fill and opacity inherited from the pixel layer. Short and dense connected/gradient SVGs shrink by 27.7–33.2% and generate 19–24% faster, with identical rendering verified through SkiaSharp, Magick.NET, Inkscape and Chromium; plain square modules stay inline because reuse adds overhead there. Measurements and exporter checks are recorded in [docs/reusable-svg-shapes.md](docs/reusable-svg-shapes.md).

## 2.0.29

### Added

- [#35](https://github.com/mahdiit/Gufel.QrRender/issues/35) — `StaticResourceRepository` now builds templates and graphics from one resource index keyed by code and by `(GraphicTypeCode, GraphicID)`, reuses the built-in index across repository instances, and rejects duplicate template or graphic keys. Added parity tests proving all 29 embedded templates and short/dense plain/styled renders match the previous linear-lookup output and decode to the original payload, plus a benchmark harness recording construction and rendering timings and allocations in [docs/resource-index-benchmark.md](docs/resource-index-benchmark.md).

## 2.0.28

### Added

- [#34](https://github.com/mahdiit/Gufel.QrRender/issues/34) — `StaticResourceRepository` now implements `IResourceCatalog`, exposing the 29 built-in template IDs and names, supported frame, ball, and body graphic IDs, and membership checks for validation. Version 1 design packs can add entries with nonconsecutive IDs without replacing the embedded presets; unsupported pack versions and templates that reference missing graphic IDs fail with actionable errors while the built-in catalog remains usable. The sample console now enumerates the catalog and the sample API validates template, body, frame, and ball IDs against it instead of hardcoded ranges.

## 2.0.27

### Fixed

- [#29](https://github.com/mahdiit/Gufel.QrRender/issues/29) — The template guide now documents the `QuietZonePixel` mapping with worked examples for omitted, explicit zero, positive, and negative values, and the documented outputs are checked against the template mapper in tests. Documentation typos in `Asset/template.md` and `Asset/graphics.md` are also corrected.
- [#32](https://github.com/mahdiit/Gufel.QrRender/issues/32) — `shape-rendering="crispEdges"` moved from the SVG root to the body `PixelLayer`, so curved eye frames, centers, and logos render with normal antialiasing while body modules stay crisp.
- [#33](https://github.com/mahdiit/Gufel.QrRender/issues/33) — Raster logos are now resized to fit within 512 pixels on their longest side while preserving aspect ratio, and source images larger than 8192 pixels on either side are rejected before decoding, keeping embedded SVG output and memory usage bounded.

## 2.0.24

### Fixed

- [#26](https://github.com/mahdiit/Gufel.QrRender/issues/26) — SkiaSharp PNG and PDF exports now validate the loaded SVG picture and its declared dimensions before creating output, throwing `InvalidDataException` with the input path for empty or zero-sized SVGs, checking bitmap, image, and encode results, and avoiding the extra PNG buffer copy.
- [#27](https://github.com/mahdiit/Gufel.QrRender/issues/27) — Inkscape export arguments are built as individual tokens and escaped through CliWrap instead of concatenating a raw command string, so spacing, embedded quotes, and paths in option values stay together as single arguments.
- [#28](https://github.com/mahdiit/Gufel.QrRender/issues/28) — README quick start now activates the license mode before the first render, explains the open-source and commercial options, and links to the license terms.

## 2.0.21

### Fixed

- [#23](https://github.com/mahdiit/Gufel.QrRender/issues/23) — Model string properties now match their nullable contracts: required string fields default to `string.Empty` and optional template/graphic fields are nullable, eliminating the CS8618 warnings on `QrLogo`, `TemplateDataItem` and `GraphicDataItem`.
- [#24](https://github.com/mahdiit/Gufel.QrRender/issues/24) — `SvgQrCode` rejects a null resource repository in its constructor with `ArgumentNullException` instead of failing with `NullReferenceException` during rendering.
- [#25](https://github.com/mahdiit/Gufel.QrRender/issues/25) — Template `GradientType` values are validated before rendering: `0`, `1` and `2` map explicitly, omitted values keep the linear-gradient fallback, and unknown values throw `InvalidDataException` instead of silently rendering as radial gradients. Unsupported `BackgroundType` values are also rejected during rendering.

## 2.0.18

### Fixed

- [#20](https://github.com/mahdiit/Gufel.QrRender/issues/20) — SVG roots keep the quiet-zone-inclusive `viewBox` when the viewport is resized, and now declare `role="img"` with a `<title>` for accessible rendering.
- [#21](https://github.com/mahdiit/Gufel.QrRender/issues/21) — Color alpha is preserved with `fill-opacity` on painted shapes and `stop-opacity` on gradient stops, while opaque output remains unchanged.
- [#22](https://github.com/mahdiit/Gufel.QrRender/issues/22) — Default `QuietZone` is derived from the final `BoxSize`, so constructor and object-initializer construction produce identical margins and viewports while explicit margins, including zero, are preserved.

## 2.0.15

### Fixed

- [#17](https://github.com/mahdiit/Gufel.QrRender/issues/17) — SVG logos with zero, negative, or non-finite dimensions are rejected with an `ArgumentException` instead of emitting an infinite scale.
- [#18](https://github.com/mahdiit/Gufel.QrRender/issues/18) — `QrRenderOption.Validate()` rejects non-positive `BoxSize` and negative `QuietZone` values before rendering, while explicit zero margins remain allowed.
- [#19](https://github.com/mahdiit/Gufel.QrRender/issues/19) — Unknown template and graphic lookups now throw `KeyNotFoundException` with the missing template ID or graphic category and ID instead of generic `Exception`.

## 2.0.12

### Fixed

- [#16](https://github.com/mahdiit/Gufel.QrRender/issues/16) — Each rendered SVG now uses a per-render ID suffix for its gradient, mask, logo, and layer IDs, and gradient/mask references point to the local IDs. Multiple QR codes inlined in one document no longer share ambiguous `grad` or `gmask` IDs.

## 2.0.11

### Fixed

- [#13](https://github.com/mahdiit/Gufel.QrRender/issues/13) — `TemplateDataItem.QuietZonePixel` is now nullable so omitted margins fall back to the automatic box-size default instead of becoming zero. Explicit zero margins are preserved, positive values override the default, and negative values are ignored. The template guide documents the behavior.

## 2.0.10

### Fixed

- [#12](https://github.com/mahdiit/Gufel.QrRender/issues/12) — Embedded logo lookup verifies the resource exists and is a supported SVG logo at the repository boundary, throwing `KeyNotFoundException` containing the requested logo name instead of returning null content or casting unrelated resources.

## 2.0.9

### Fixed

- [#11](https://github.com/mahdiit/Gufel.QrRender/issues/11) — SVG logo `viewBox` parsing accepts comma-separated and repeated-whitespace coordinate lists, and nonzero origins are preserved with a compensating translation so logos render in the intended bounds.

## 2.0.8

### Fixed

- [#10](https://github.com/mahdiit/Gufel.QrRender/issues/10) — SVG logo parsing prohibits DTDs and entity declarations, disables external resolution and rejects documents over 1,000,000 characters with `InvalidDataException` before embedding. The bundled Facebook logo no longer carries a DTD declaration.

## 2.0.7

### Fixed

- [#9](https://github.com/mahdiit/Gufel.QrRender/issues/9) — Successfully parsed embedded logos are cached per loader, so repeated template renders no longer reload and re-parse the same SVG or re-encode the same raster logo. Custom logo repositories are still read on every call so content changes are respected, and each template lookup returns an independent render option.

## 2.0.6

### Fixed

- [#8](https://github.com/mahdiit/Gufel.QrRender/issues/8) — Embedded graphic entries are indexed once by graphic type and ID, so styled rendering no longer scans the full graphics table for every dark module.

## 2.0.5

### Fixed

- [#7](https://github.com/mahdiit/Gufel.QrRender/issues/7) — Expired commercial licenses are rejected on activation and re-checked on each render. Failed activation no longer replaces an existing valid or open-source license, and malformed license payloads throw `InvalidLicenseException` instead of leaking framework exceptions.

## 2.0.4

### Fixed

- [#6](https://github.com/mahdiit/Gufel.QrRender/issues/6) — Default logo footprint is reduced from 25% to 20% of the QR width, so template 6 ("Youtube") and other logo-bearing presets decode reliably at ECC M and H.

## 2.0.3

### Fixed

- [#5](https://github.com/mahdiit/Gufel.QrRender/issues/5) — Body style 2 dots are centered in their module cell with a radius of 25, so they no longer overflow into neighboring modules and template 15 (“Dot”) decodes to its original payload again.

## 2.0.2

### Fixed

- [#4](https://github.com/mahdiit/Gufel.QrRender/issues/4) — SVG coordinates, SVG and raster logo transforms, and fractional Inkscape export arguments use invariant culture, so the same QR renders identically under decimal-comma cultures such as `de-DE`, `fa-IR` and `fr-FR`.

## 2.0.1

### Fixed

- [#3](https://github.com/mahdiit/Gufel.QrRender/issues/3) — Raster logos keep their aspect ratio inside the centered quarter-width logo area, and PNG export renders rectangular logos without stretching.

## 2.0.0

### Breaking changes

- Both NuGet packages now require .NET 10. Upgrade projects that consume `Gufel.QrRender` or `Gufel.QrRender.Models` to `net10.0` before updating.
- Raster logos use Magick.NET and accept PNG, JPEG, GIF, BMP, WebP and TIFF. Other raster formats are rejected. The SVG logo loader is unchanged.

### Security

- [#14](https://github.com/mahdiit/Gufel.QrRender/issues/14) — Updated Magick.NET to 15.1.2 and removed ImageSharp to address NuGet advisories.
- [#31](https://github.com/mahdiit/Gufel.QrRender/issues/31) — The .NET 10 sample API container runs the API and Inkscape as a non-root user.

### Fixed

- [#15](https://github.com/mahdiit/Gufel.QrRender/issues/15) and [#30](https://github.com/mahdiit/Gufel.QrRender/issues/30) — The API returns SVG from memory and removes each conversion's private temporary directory after reading the result or on failure. PNG and PDF downloads use `output.png` and `output.pdf`.
- The sample API ships the Linux native assets for SkiaSharp. The two NuGet packages share the same version and are generated together during a solution build.

## 1.0.2

### Fixed

- [#2](https://github.com/mahdiit/Gufel.QrRender/issues/2) — QR codes now fit the requested `BoxSize` with equal margins, including when module widths are fractional. `GetGraphic` returns the requested size, excluding the quiet zone. SVG coordinates use a decimal point in every culture.
- Centered the raster logo area at one quarter of the QR width and declared the image link namespace so XML readers can parse its bounds.

## 1.0.1

### Fixed

- [#1](https://github.com/mahdiit/Gufel.QrRender/issues/1) — `SvgQrCode.GetGraphic` now throws `ArgumentException` before drawing when a linear or radial fill lacks a second color. Set `Colors.Gradient` to the second color or choose `QrColorType.Solid` for a single color.
