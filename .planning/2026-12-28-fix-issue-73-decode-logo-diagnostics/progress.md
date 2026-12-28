# Progress Log

## Session: 2026-12-28

### Current Status
- **Phase:** 5 - Delivery
- **Started:** 2026-12-28

### Actions Taken
- Selected lowest open issue #73 (bug): fix remaining template decode failures + scannability diagnostics.
- Investigated renderer, templates, logo loading, template regression, catalog API, EF migrations, versioning.
- Ran baseline `TemplateDecodeTests` on master: 176 total, 173 passed, 3 skipped (allowlisted dense failures).
- Ran temp probes outside repo (`%TEMP%/opencode/qrprobe`) to identify root causes:
  - T5 dense 560 fails for light blue #55ACEE body style 6 even without logo; darker blue (#1A91DA) decodes all payloads.
  - T7 dense 200/560 fails only with Instagram logo; padding 2 modules inside white 20% plate decodes both.

### Test Results
| Test | Expected | Actual | Status |
|------|----------|--------|--------|
| Baseline TemplateDecodeTests | 174 decode cases, 3 allowlisted skips | 173 passed, 3 skipped | baseline |

### Errors
| Error | Resolution |
|-------|------------|
| Probe nested SVG regex matched inner `</g>` | Replaced exact logo transform tag instead. |

Checkpoint 1 (2026-12-28): Done discovery + root cause probes; plan written; next action: clear allowlist and write red tests, run to confirm failure.

Checkpoint 2 (2026-12-28): Red confirmed. With `known-decode-failures.json` emptied, TemplateDecodeTests failed exactly 3 cases (T5 dense 560, T7 dense 200, T7 dense 560); new logo/diagnostic tests failed to compile against missing API. Next action: implement.

Checkpoint 3 (2026-12-28): Implemented:
- `QrRenderOption`: `DefaultLogoBoxRatio` 0.20, `LogoBoxRatio`, `LogoPadding` (modules), `LogoBackground` (Color?), validation with finite/non-negative checks.
- `SvgQrCode.CreateLogo`: module-based padding shrinks artwork inside footprint; optional backing plate rect; default output unchanged; throws when padding leaves no room.
- `QrRenderDiagnostics.Check` in Providers with `QrScannabilityIssue` / `QrScannabilityDiagnostic`: low contrast (<3:1, incl. gradient stops), logo ratio >20%, logo with ECC <H, quiet zone <4 modules (explicit pixels resolved with moduleCount), BoxSize <128.
- Templates: T5 colors + twitter.svg to #1A91DA; T7 LogoBackground #FFFFFF + LogoPadding 2; known-decode-failures.json empty.
- Catalog API: TemplateDataItem/TemplateEntity mappings, contracts, validation, response mapper, replace handler copy, RenderCatalogLoader, EF migrations for SQLite and PostgreSQL (`AddTemplateLogoOptions`), integration test class.
- README logo + ECC H guidance, Asset/template.md, docs/catalog-management.md, docs/template-regression-tests.md, CHANGELOG 2.3.0, version 2.3.0.
- Updated reviewed visual baselines for templates 5 and 7 + manifest hashes.

Checkpoint 4 (2026-12-28): Verification results:
- `TemplateDecodeTests`: 176 passed, 0 failed, 0 skipped (174 decode cases pass; allowlist empty).
- New unit tests `LogoOptionsTests` + `QrRenderDiagnosticsTests`: 45 passed.
- Full unit project (`Gufel.QrRender.Tests`): 607 passed, 0 failed.
- Full integration project SQLite/facts (`--filter-not-display-name "*PostgreSql*"`): 220 passed, 0 failed. PostgreSQL provider tests require `QRRENDER_TEST_POSTGRES` and fail-fast locally without it (pre-existing behavior; CI provides service).
- Full solution Release build: succeeded (analyzers/warnings as errors).
- Coverage (unit + integration SQLite): line 98.01% (2457/2507), branch 96.59% (1446/1497), thresholds satisfied (>=90%).
- Visual baselines updated only for templates 5 and 7; full unit run verifies manifest hashes and pixel comparison.
Next action: final review and report.

Checkpoint 5 (2026-12-28): Final review complete. Acceptance criteria met: known-decode-failures.json empty, 174/174 decode cases pass, all new diagnostics unit tested, default logo output unchanged (default vs explicit defaults test + unchanged baselines for other 27 templates), catalog API template logo options round-trip and render with integration tests, version 2.3.0 minor bump + CHANGELOG. Working tree contains implementation plus local `.planning/` files (untracked). No commit made.
