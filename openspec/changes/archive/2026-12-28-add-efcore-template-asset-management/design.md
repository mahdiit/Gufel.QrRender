# Design

## Context

The API registers singleton repositories and a logo loader in `Program.cs`. The two `QrCodeController` actions validate against a catalog and call the synchronous `SvgQrCode` renderer. It resolves graphics inside the module loop. The current design pack constructor merges built-ins and rejects replacement codes, so using it to load database rows would revive deleted entries or reject edits. The core package also ships these public repository types to standalone consumers.

## Goals / Non-Goals

**Goals**

- Keep catalog reads consistent within a render and make committed writes visible on the next request.
- Preserve the renderer's synchronous contract, package boundaries and existing export behavior.
- Keep one model and one set of HTTP contracts across both databases.

**Non-Goals**

- Removing the public .NET repository types, changing design pack semantics, changing the QR algorithm or introducing a web editor.
- Copying data between providers, designing user accounts or exposing unrestricted administration on the public internet.

## Decisions

### Organize by operation

Use the existing ASP.NET Core controller support. Group each operation's request, validation, handler and HTTP mapping under `Features/Templates`, `Features/Assets` or `Features/Rendering`. Keep the old route and operation names explicit when moving handlers. Share the existing export path, template mapping and validation where the same rules apply. Use the scoped EF context directly in handlers. A generic CRUD repository or mediator would add an extra layer around these small operations.

### Store renderable units

Use a positive caller-supplied template code and immutable, typed asset keys. The external asset ID combines kind and canonical key, for example `frame-0`, `ball-0`, `body-6` or `logo-facebook.svg`. Numeric keys match the renderer's byte range. Logo names are case-sensitive simple filenames. Body zero is drawn directly and has no row.

Keep template fields compatible with `TemplateDataItem`, including both quiet zone modes, gradients and the optional logo name. Map frame, ball, nonzero body and optional logo to type-checked asset references with restrictive database foreign keys. A missing reference fails validation. Handle unique and foreign-key races as conflicts and leave unrelated database faults visible.

An asset owns one frame or ball graphic, all 16 variants of one body style, or one logo. Use a single replacement transaction for the whole asset. Preserve each graphic's ID, code, SVG fragment, size and transforms. The 389 graphics become 25 frames, 28 balls and 21 body styles. With seven logos the initial list contains 81 assets. Per-variant writes could leave some payloads impossible to render.

### Keep the write boundary explicit

Use JSON with typed asset contents. Graphic assets carry the corresponding graphic records. Logos carry a filename, media type and base64 content. Validate decoded size and type before storing. Reuse the optional Magick.NET raster loader in the API and retain the existing dimension limits. Validate SVG fragments and logos with bounded XML parsing, disabled DTDs and external resolution, and an allowlist for elements, attributes, paint and transforms. Permit local gradient references used by the bundled logos. Reject scripts, event handlers, external links and malformed dimensions. Serve detail as JSON.

The current host has no configured identity scheme. Assume a trusted management network and document restricting the new routes at ingress before public deployment. Keep legacy render access unchanged. This proposal adds no identity provider.

### Select the database at startup

Use `Storage:Provider` with `Sqlite` as the default or `PostgreSql`, plus `ConnectionStrings:QrRender`. Supply a local SQLite file default only for SQLite. Docker uses `Storage__Provider` and `ConnectionStrings__QrRender`. Fail startup on invalid settings or migration failure without leaking connection strings or changing providers.

Keep EF Core 10, SQLite, Npgsql and design-time tooling in the API project with central version management. Use a shared model and a concrete context per provider with separate migration folders. This allows provider-specific DDL without extra migration assemblies. Enable SQLite foreign keys on every connection. Apply pending migrations before serving traffic. Use a versioned, transactional first import with a durable completion marker. Import the shipped resources directly, including numeric strings in JSON, and record completion in the same transaction. An empty table is a valid result of CRUD and cannot identify first use.

### Load a request-local render snapshot

Load the template and its referenced assets, or the distinct IDs in the posted options, with bounded asynchronous reads in a consistent database snapshot. Build a request-local lookup for the synchronous renderer and finish database work before export. Fetch available IDs for validation errors from the same catalog. Extract reusable template conversion and logo parsing from the existing provider code, keeping embedded lookup and caching outside the API path. This avoids SQL per module and stale singleton data. Keep the existing template size, eye settings, quiet zone precedence and exporter defaults. Validate missing gradient colors before reaching the renderer.

## Risks / Trade-offs

- [Public write exposure] → Restrict management paths to trusted clients at deployment. SVG validation also applies to trusted uploads.
- [Provider drift] → Generate migrations in pairs and run the same HTTP and restart tests on file-backed SQLite and an isolated PostgreSQL 18 database.
- [Body replacement costs more than editing one shape] → Keep each body atomic and omit graphic and logo bytes from list responses.
- [Repeated initialization overwrites edits] → Test a restart after editing and deleting seeded entries, including an emptied catalog.

## Migration Plan

1. Build the existing non-root API image. Provide a writable volume at `/data` for SQLite or configure the PostgreSQL service hostname, credentials and persistent volume. Keep secrets outside the image.
2. Start one instance against the selected database, apply migrations and import defaults. Check catalog counts and render a known template before enabling traffic.
3. Exercise create, update, render and delete, then recreate the API container with the same storage. Verify edits and deletions persist.
4. For rollback, stop writes and back up the database. The previous image renders its embedded catalog only. Keep the database intact for redeployment or restore a compatible backup before running an older database-aware release.
