# template-management Specification

## Purpose

Clients can create and maintain named rendering presets and their asset references without redeploying the API.

## Requirements

### Requirement: Manage templates by stable code
The API SHALL support JSON CRUD at `/api/templates` using an immutable positive integer code. Seeded and user-created templates SHALL follow the same rules.

#### Scenario: Create and discover a template
- **WHEN** a client posts a valid template with unused code 105
- **THEN** the response is 201 with a Location pointing to `/api/templates/105`
- **AND** GET on the collection returns 200 with code and name summaries ordered by code, including 105

#### Scenario: Read and replace
- **WHEN** a client sends a valid full PUT to an existing template URL
- **THEN** the response is 204 and the next GET returns 200 with the new name, colors, gradient, quiet zones, frame, ball, body and optional logo settings
- **AND** clearing the logo removes the previous reference

#### Scenario: Delete
- **WHEN** a client deletes an existing template
- **THEN** the response is 204, the template disappears from the list and its assets remain available

#### Scenario: Missing template
- **WHEN** a client issues GET, PUT or DELETE for an absent code
- **THEN** the response is 404 and the catalog is unchanged

#### Scenario: Duplicate code
- **WHEN** a client posts a code that already exists
- **THEN** the response is 409 and the existing template is unchanged

### Requirement: Validate template writes
The API SHALL reject invalid create and replacement requests with HTTP 400 and field-specific validation details before persisting changes.

#### Scenario: Invalid settings
- **WHEN** a write supplies a nonpositive or mismatched code, blank name, malformed color, unsupported gradient type, missing required gradient color or negative quiet zone
- **THEN** the response identifies the invalid fields and no changes are saved

#### Scenario: Invalid asset reference
- **WHEN** a referenced frame, ball, nonzero body style or named logo is missing or of the wrong kind
- **THEN** the response identifies the offending reference and no changes are saved

#### Scenario: Plain body
- **WHEN** a valid template uses body zero and omits the logo
- **THEN** it can be saved without a body asset or logo asset
