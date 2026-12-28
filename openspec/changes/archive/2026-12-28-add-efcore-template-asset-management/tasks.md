# Tasks

## 1. Configure and initialize storage

- [x] 1.1 Add centrally pinned EF Core 10 SQLite, Npgsql, design tools and HTTP test dependencies to the relevant projects. Restore and build the solution and verify the core package dependency tests still pass.
- [x] 1.2 Configure scoped provider selection and startup validation in the API. Test SQLite defaults, environment overrides, missing PostgreSQL settings, unknown providers and redacted failure diagnostics.
- [x] 1.3 Add the shared catalog model and both migration sets under API infrastructure. Apply each to a temporary SQLite file and an isolated PostgreSQL 18 database and test unique keys and restrictive foreign keys.
- [x] 1.4 Import the existing JSON and logos once in a transaction. Test parity for 29 templates, 389 graphics and seven logos, interrupted import recovery and restarts after edits, deletions and an emptied catalog on both providers.
- [x] 1.5 Add reusable HTTP test hosts for both providers and a PostgreSQL 18 service in CI. Verify tests fail clearly when the required database is unavailable and never target an operator database.
- [x] 1.6 Document provider configuration, migration commands, initial import and backup procedure. Verify each configuration example starts against a fresh database.

## 2. Implement asset slices

- [x] 2.1 Add list and detail operations under `Features/Assets`. Test 81 ordered seed summaries without content, full JSON details for each kind and 404 for absent IDs on both providers.
- [x] 2.2 Validate IDs, graphic sizes, transforms and complete body variant sets. Test frame and ball zero, body zero, byte limits, wrong prefixes, duplicates and missing variants.
- [x] 2.3 Enforce SVG and raster content rules and upload limits. Test bundled graphics and logos, valid raster formats, invalid dimensions, malformed content, external references, active markup and 413 responses.
- [x] 2.4 Add create and atomic replace operations. Exercise each kind through HTTP on both providers and assert Location, detail round trips, immutable keys, 400, 404, 409 and unchanged data after rejected writes.
- [x] 2.5 Add delete with reference protection. Verify 204 for an unused asset, 404 after deletion and 409 for a referenced asset on both providers.
- [x] 2.6 Document asset schemas, request limits, status codes and trusted ingress requirements. Replay the examples against the API and check the generated OpenAPI paths.

## 3. Implement template slices

- [x] 3.1 Add list and detail operations under `Features/Templates`. Verify ascending summaries, all render settings and 404 responses through HTTP on both providers.
- [x] 3.2 Add create and replace with field and reference validation. Test code 105, duplicate and mismatched codes, gradients, colors, quiet zones, wrong or missing assets, body zero and removal of a logo on both providers.
- [x] 3.3 Add delete and map database conflicts. Verify deleting a template preserves its assets, repeated deletion returns 404 and concurrent reference creation and asset deletion cannot leave a dangling reference.
- [x] 3.4 Document template payloads and errors, then exercise the documented create, read, replace and delete sequence and check OpenAPI.

## 4. Connect existing rendering endpoints

- [x] 4.1 Share template mapping and logo parsing while isolating embedded caching from database reads. Run existing design pack, logo, sample and resource parity tests to verify standalone compatibility.
- [x] 4.2 Replace static API registrations with request-local render lookups. Test query counts against short and dense payloads and verify that concurrent body replacement never mixes variants in one output.
- [x] 4.3 Implement the GET rendering slice using the existing route and export path. Compare normalized SVG output for all 29 presets and test creation, update, logo replacement, deletion and current ID diagnostics on both providers.
- [x] 4.4 Implement the POST rendering slice with live option validation. Test all eye positions, new and deleted styles, gradient errors and explicit zero versus module margins on both providers.
- [x] 4.5 Preserve the existing converter tests and add HTTP assertions for both routes covering filenames, MIME types, file signatures, default SkiaSharp, explicit services and missing Inkscape configuration. Verify README render examples against a changed catalog.

## 5. Verify deployment and integration

- [x] 5.1 Update the non-root Docker image and document runnable SQLite volume and PostgreSQL service configurations, external credentials and rollback. Build the image and verify both documented startup paths.
- [x] 5.2 Automate container smoke tests with the same API image and isolated storage for each provider, using `postgres:18-trixie` for PostgreSQL. Verify CRUD, rendering and persisted changes after container replacement.
- [x] 5.3 Run the Release solution tests including template decoding, visual regressions and both database suites. Confirm the existing CI thresholds of 90% line and branch coverage and record any unavailable checks.
