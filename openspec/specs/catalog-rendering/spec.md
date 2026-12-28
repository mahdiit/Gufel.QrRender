# catalog-rendering Specification

## Purpose

Existing QR clients can render the latest committed designs using their current request formats and export choices.

## Requirements

### Requirement: Render templates from the managed catalog
`GET /QrCode` SHALL preserve the templateId, payload, level, exportType and optional serviceType query contract and use the selected database for all template, graphic and logo lookups.

#### Scenario: Seeded templates
- **WHEN** a client renders any of the 29 original templates with unchanged catalog data
- **THEN** the output preserves its original geometry, colors, gradient, margins and logo appearance

#### Scenario: New or changed design
- **WHEN** a client creates template 105 or updates its settings, referenced graphic or logo and then renders it
- **THEN** the next request reflects the committed design without restarting the API

#### Scenario: Missing or deleted template
- **WHEN** a client renders a missing code, including a deleted built-in code
- **THEN** the API returns 400 validation details for `templateId` with the current available codes

### Requirement: Render custom options from the same assets
`POST /QrCode` SHALL preserve its request body contract, validate body and individual eye selections against the live catalog and render a consistent set of assets per request.

#### Scenario: Newly created options
- **WHEN** a client posts valid options using a new style and distinct frame and ball IDs for the three eyes
- **THEN** the output uses the selected assets, colors and gradient settings
- **AND** an explicit pixel quiet zone including zero takes precedence over a module quiet zone

#### Scenario: Missing options or unavailable graphics
- **WHEN** a client omits the option or references a missing body, frame or ball
- **THEN** the response is 400 with validation details at the corresponding option paths and current supported IDs for invalid selections

#### Scenario: Incomplete gradient
- **WHEN** a linear or radial gradient is requested without a gradient color
- **THEN** the response is 400 identifying `Option.Colors.Gradient` before export

#### Scenario: Concurrent asset replacement
- **WHEN** a client replaces a body style during a render
- **THEN** the output uses either the complete previous style or the complete replacement

### Requirement: Preserve export contracts
Both legacy routes SHALL preserve existing filenames, media types and exporter selection for valid inputs.

#### Scenario: Export choices
- **WHEN** a client requests SVG, PNG or PDF
- **THEN** the response contains the requested file as `output.svg`, `output.png` or `output.pdf` with media type `image/svg+xml`, `image/png` or `application/pdf` respectively
- **AND** SVG is returned directly, PNG and PDF default to SkiaSharp, and explicit supported converters remain selectable

#### Scenario: Missing Inkscape configuration
- **WHEN** a client explicitly requests an Inkscape conversion without a configured executable path
- **THEN** the API preserves the existing 404 response
