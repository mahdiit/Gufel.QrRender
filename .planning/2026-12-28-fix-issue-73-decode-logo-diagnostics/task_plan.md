# Task Plan: Fix issue #73 — template decode failures, logo options, scannability diagnostics

## Goal
Fix the remaining template decode failures (templates 5 and 7, dense payload), add opt-in module-based logo padding and backing plate options with unchanged defaults, add scannability diagnostics with unit tests, propagate template logo options through the catalog API with integration tests, and bump the minor version to 2.3.0.

## Next Step
None — delivery complete; awaiting review or commit.

## Current Phase
Phase 5

## Phases

### Phase 1: Requirements & Discovery
- [x] Pick the lowest open issue id (#73) and read scope/acceptance criteria
- [x] Inspect renderer, templates, logo loading, template regression suite, catalog API and versioning
- [x] Reproduce root causes (template 5 contrast + template 7 Instagram logo geometry)
- [x] Record findings and decisions
- **Status:** complete

### Phase 2: Red Tests & Reproduction
- [x] Clear `known-decode-failures.json` and confirm the three dense cases fail (red)
- [x] Add failing unit tests for logo backing plate/padding and scannability diagnostics
- [x] Add/plan integration tests for template logo options through the catalog API
- **Status:** complete

### Phase 3: Implementation
- [x] Renderer: LogoBoxRatio, LogoPadding (modules), LogoBackground plate; preserve default SVG output
- [x] Diagnostics: `QrRenderDiagnostics.Check` reports low contrast, logo > 20%, logo with ECC below H, quiet zone < 4 modules, small BoxSize
- [x] Templates: fix template 5 contrast color and template 7 logo padding/backing plate; remove allowlist entries
- [x] Catalog/API: template fields `LogoBackground`/`LogoPadding`, validation, EF migrations (SQLite + PostgreSQL), mapper/contracts
- [x] Docs, CHANGELOG, version bump 2.2.0 -> 2.3.0 (minor: backwards-compatible public API additions + bug fix)
- **Status:** complete

### Phase 4: Verification & Integration Tests
- [x] Run unit tests and new red/green regression cases
- [x] Run integration tests (catalog templates with logo options + rendering parity)
- [x] Update reviewed visual baselines for changed templates 5 and 7 and manifest hashes
- [x] Run full build/test/coverage checks
- **Status:** complete

### Phase 5: Delivery
- [x] Review diff and acceptance criteria
- [x] Report results, version decision and next steps
- **Status:** complete

## Decisions Made
| Decision | Rationale |
|----------|-----------|
| Version 2.3.0 (minor) | New public option properties, diagnostics API and template fields are backwards compatible; semver minor bump with bug fixes. |
| New options on `QrRenderOption`: `LogoBoxRatio` (default 0.20), `LogoPadding` (modules), `LogoBackground` (Color?) | Keeps logo asset immutable; opt-in defaults preserve existing SVG output. |
| Diagnostics in `Gufel.QrRender.Providers.QrRenderDiagnostics` taking QRCoder `ECCLevel` | Models project must not depend on QRCoder; Providers already references it. |
| Template 5 fix: darken template blue (#55ACEE -> #1A91DA, contrast 3.44:1) | Dense body style 6 at 560 px fails with light blue even without the logo; darker blue decodes all payloads. |
| Template 7 fix: `LogoBackground` white + `LogoPadding` 2 modules | Instagram logo covers center; shrinking within a white 20% plate makes dense decode pass at 200 and 560 px. |

## Errors Encountered
| Error | Resolution |
|-------|------------|
| Probe regex matched nested logo `<g>` incorrectly | Switched probe to replace the exact transform tag; confirmed actual root causes. |

