# asset-management Specification

## Purpose

Clients can manage reusable QR shapes and logos while preserving the integrity of templates that use them.

## Requirements

### Requirement: Manage assets by kind and key
The API SHALL support JSON CRUD at `/api/assets` for frames, balls, body styles and logos. Each immutable ID SHALL combine its kind and key, such as `frame-0`, `ball-0`, `body-6` or `logo-facebook.svg`.

#### Scenario: Create and list
- **WHEN** a client posts a valid new asset of any supported kind
- **THEN** the response is 201 with the detail URL in Location
- **AND** GET on the collection returns 200 with IDs and kinds in stable ID order without SVG or binary payloads

#### Scenario: Retrieve and replace
- **WHEN** a client sends a valid full PUT to `/api/assets/{id}` for an existing asset
- **THEN** the response is 204 and a subsequent GET returns 200 with the replacement content
- **AND** graphic details include IDs, codes, SVG, sizes and transforms, while logo details include filename, media type and base64 content

#### Scenario: Delete an unreferenced asset
- **WHEN** a client deletes an asset that no template references
- **THEN** the response is 204 and the asset disappears from the list

#### Scenario: Missing asset
- **WHEN** a client requests GET, PUT or DELETE for a missing asset ID
- **THEN** the response is 404 and the catalog is unchanged

#### Scenario: Conflicting writes
- **WHEN** a client posts an existing asset ID or deletes an asset referenced by a template
- **THEN** the response is 409 and existing assets and templates remain intact

#### Scenario: Concurrent delete and reference
- **WHEN** deletion races with saving a template referencing the same asset
- **THEN** at most one conflicting operation succeeds and no stored template contains a dangling reference

### Requirement: Save complete graphic sets
The API SHALL accept one graphic per frame or ball and exactly one variant for each four-bit neighbor pattern per nonzero body style. It SHALL validate the whole asset before committing a change.

#### Scenario: Complete body style
- **WHEN** the client saves style 22 with graphic IDs `22-0000` through `22-1111` covering all 16 binary patterns exactly once
- **THEN** the style becomes available for rendering as a single asset

#### Scenario: Invalid graphic identity or geometry
- **WHEN** a write changes the route identity, uses an out-of-range byte key, defines body zero, repeats or omits a variant, mismatches its style prefix, or supplies a nonpositive size
- **THEN** the response is 400 with field-specific errors and no part of the asset changes

### Requirement: Validate content before use
The API SHALL accept bounded SVG graphics and logos and the existing supported raster logo formats. Invalid content SHALL be rejected before persistence or export.

#### Scenario: Unsafe or malformed SVG
- **WHEN** an upload contains malformed markup, a DTD, script, event handler, external resource, unsafe transform or invalid logo dimensions
- **THEN** the response is 400 and the stored content remains unchanged

#### Scenario: Invalid logo upload
- **WHEN** a logo uses a path instead of a filename, malformed base64, a mismatched media type, unsupported bytes or raster dimensions above 8192 pixels on either axis
- **THEN** the response is 400 and no logo is changed

#### Scenario: Excessive request size
- **WHEN** the upload exceeds the documented request size limit
- **THEN** the response is 413 and no content is stored
