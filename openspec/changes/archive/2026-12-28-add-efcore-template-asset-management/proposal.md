# Proposal

## Why

The API reads templates, graphics and logos from embedded resources. Operators need to change designs without rebuilding the image and have both existing QR endpoints use those changes immediately.

## What Changes

- Add list, detail, create, replace and delete operations under `/api/templates` and `/api/assets`. Treat frames, balls, complete body styles and logos as assets.
- Replace the API's static repositories with EF Core storage. Select SQLite or PostgreSQL through configuration and support persistent Docker deployments for either provider.
- Import the current 29 templates, 389 graphics and seven logos once. Preserve existing identifiers and allow edits and deletions to survive restarts.
- Keep `GET /QrCode` and `POST /QrCode` compatible, resolve resources from the same database as CRUD and return validation errors for invalid render inputs.
- Organize API operations as vertical slices. Validate uploaded content, protect references and test both providers through HTTP, including rendering and Docker restart checks.

## Capabilities

### New Capabilities

- `catalog-storage` — provider selection, migrations, initial data and persistence in Docker.
- `template-management` — template CRUD and validation of render settings and references.
- `asset-management` — asset CRUD, SVG validation, body style integrity and deletion rules.
- `catalog-rendering` — compatibility of existing render requests and outputs with the live catalog.

### Modified Capabilities

## Impact

Changes affect the API host, rendering integration, package versions, Docker configuration, tests, CI and documentation. EF Core SQLite and Npgsql dependencies stay with the API. The proposed compatibility boundary keeps the standalone NuGet library, design packs and samples usable without a database. Operators must provision writable storage and limit who can change the catalog.
