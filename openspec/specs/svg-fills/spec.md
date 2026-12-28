# svg-fills Specification

## Purpose

Define which QR fill options produce well-formed SVG and how callers learn that a gradient is incomplete.

## Requirements

### Requirement: Missing second color
The renderer SHALL reject linear and radial fills without a second color before drawing.

#### Scenario: Incomplete gradient
- **WHEN** a caller selects either gradient type with `Colors.Gradient` unset and either value of `Eyes.HasGradient`
- **THEN** rendering throws an `ArgumentException` for `option` that identifies `Colors.Gradient`

### Requirement: Valid SVG fills
The renderer SHALL return well-formed SVG with the requested fill and eye coverage.

#### Scenario: Complete gradient
- **WHEN** a caller supplies a second color for a linear or radial fill
- **THEN** the SVG uses the requested gradient and one mask covering the body
- **AND** the mask includes the eyes exactly when `Eyes.HasGradient` is true

#### Scenario: Solid fill
- **WHEN** a caller selects a solid fill with either eye setting and with or without a second color
- **THEN** the SVG uses the body color without a gradient or mask
