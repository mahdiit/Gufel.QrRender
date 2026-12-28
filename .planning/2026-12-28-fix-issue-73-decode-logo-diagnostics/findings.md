# Findings & Decisions

## Requirements
- Issue #73 (lowest open issue, label `bug`): Fix remaining template decode failures and add scannability diagnostics.
- Fix templates 5 and 7 `dense` decode failures at 560 / 200 & 560 px and remove all 3 entries from `known-decode-failures.json`; 174/174 template decode cases must pass.
- Add opt-in logo backing plate and module-based logo padding option; default output unchanged when not set.
- Add scannability diagnostics: low contrast, logo width above 20%, logo combined with ECC below H, quiet zone below 4 modules, very small BoxSize.
- Document logo + ECC H guidance in README and near logo API.
- Each new diagnostic needs unit test coverage.
- User extra requirements: red/green test for bug, integration test if API changes, minor/major version assessment and version bump.
- Repo conventions: issue branches `fix/<id>-...`, CHANGELOG entry per release, `Directory.Build.props` version, CI coverage gate >= 90% line and branch.

## Research Findings
- Lowest open issue: #73. Current version: 2.2.0. Recent issue PRs bump version + CHANGELOG; feature/API additions were minor bumps (2.1.0, 2.2.0).
- Baseline decode suite: 176 tests, 173 succeeded, 3 skipped via `known-decode-failures.json` (T5 dense 560; T7 dense 200; T7 dense 560).
- Probe findings with default ZXing reader at ECC M:
  - Template 7 dense fails with Instagram logo only; any other logo or no logo decodes at both 200/560.
  - Shrinking Instagram logo to <= 90% of its 20% box decodes both sizes; white plate with 2-module padding (inner ratio 0.911) decodes both sizes.
  - Template 5 dense 560 fails with light blue #55ACEE even without logo for body styles 6/12; black body decodes; darker blues (#1DA1F2, #1A91DA, #0D8DDC, #1577B5...) decode all payloads. Contrast #55ACEE vs white = 2.46:1; #1A91DA = 3.44:1.
- `SvgQrCode.CreateLogo` fixes logo box at 20% (`LogoBoxRatio = 0.20`), no plate, no padding. SVG logos rendered via `<g transform="translate(x,y) scale(s,s)">` with no id; raster logos via `<g id="Logo-...">`.
- `QrRenderOption` is in Models (no QRCoder dependency); `QrRenderOption.Validate()` validates BoxSize/QuietZone/QuietZoneModules.
- Template pipeline: `TemplateDataItem` (Models) -> `TemplateOptionMapper` -> `QrRenderOption`; embedded JSON `Template.json`; API catalog mirrors fields in `TemplateEntity`, contracts, validator, response mapper, initializer and SQLite/PostgreSQL EF migrations.
- Integration tests live in `tests/Gufel.QrRender.IntegrationTests` (SQLite always, PostgreSQL when env set); existing tests verify all seeded templates render like embedded baseline.
- Template regression supports reviewed visual baseline updates with `QR_RENDER_UPDATE_VISUAL_BASELINES=1`; manifest stores SHA-256 + metadata. Changing templates 5 and 7 requires updating their baselines and manifest.
- `twitter.svg` circle fill is `#55acee`.

## Technical Decisions
| Decision | Rationale |
|----------|-----------|
| Add `QrRenderOption.LogoBoxRatio` (default 0.20), `LogoPadding` (double, modules), `LogoBackground` (`Color?`) | Gives diagnostics a meaningful "logo above 20%" trigger and enables opt-in plate/padding; default values preserve existing output. |
| Padding geometry: logo footprint = `BoxSize * LogoBoxRatio`; plate covers full footprint; visible logo fitted inside `footprint - 2 * LogoPadding * pixelsPerModule`; invalid (non-positive inner box) throws `ArgumentOutOfRangeException`. | Module-based padding consistent with quiet zones; plate isolates logo; preserves 20% footprint default. |
| Plate is a `<rect>` with same fill/opacity formatting helpers, drawn before logo. | Simple SVG, no style regressions, deterministic. |
| `QrRenderDiagnostics.Check(QrRenderOption option, QRCodeGenerator.ECCLevel eccLevel, int? moduleCount = null)` returns ordered `IReadOnlyList<QrScannabilityDiagnostic>` | Prefer warnings over throwing; moduleCount enables accurate explicit-pixel quiet zone check. |
| Diagnostic thresholds: contrast < 3.0:1 (WCAG non-text), logo box ratio > 0.20, ECC < H with logo, quiet zone < 4 modules, BoxSize < 128 px. | Documented constants; standard scannability guidance. |
| Template 5 color change #55ACEE -> #1A91DA for body/frame/ball and `twitter.svg` circle fill | Passes decode and >= 3:1 contrast; still Twitter-like blue. |
| Template 7 `LogoBackground: "#FFFFFF"`, `LogoPadding: 2` | Verified decode fix at both sizes; demonstrates opt-in template options. |
| Extend catalog template schema/API with `LogoBackground` (hex color?) and `LogoPadding` (double?, >= 0) with EF migrations | Keeps database-backed catalog rendering identical to embedded baseline and gives integration-test coverage. |
| Bump version to 2.3.0 (minor) | Backwards-compatible public API additions + bug fixes; no breaking changes. |

## Issues Encountered
| Issue | Resolution |
|-------|------------|
| Temp probe regex matched first inner `</g>` of nested SVG logos | Replaced exact transform tag instead; confirmed template 5 is contrast-driven, template 7 logo-size-driven. |
| Probe padding initially scaled as fraction of logo footprint | Switched to true module-based padding (`LogoPadding * BoxSize / moduleCount`) and verified template 7 decodes at 200 and 560 px with 2-module padding. |

## Resources
- Issue #73: https://github.com/mahdiit/Gufel.QrRender/issues/73
- `BEST-PRACTICES-PLAN.md` Workstream A1
- `tests/Gufel.QrRender.Tests/TemplateRegression/`
- `docs/template-regression-tests.md`
