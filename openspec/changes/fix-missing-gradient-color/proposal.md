# Proposal

## Why

[Issue #1](https://github.com/mahdiit/Gufel.QrRender/issues/1) reports that a gradient without a second color produces malformed SVG. XML readers and exporters fail after rendering, obscuring which option the caller needs to fix.

## What Changes

- Reject incomplete linear and radial gradients before drawing.
- Preserve solid fills and the option to include the eyes in a gradient.
- Add regression tests and document the fix in the 1.0.1 release notes and changelog.

## Capabilities

### New Capabilities

- `svg-fills` covers gradient validation and mask placement for solid and gradient QR codes.

### Modified Capabilities

## Impact

Both overloads of `SvgQrCode.GetGraphic` use the same renderer. Callers with incomplete gradients will receive an `ArgumentException`. The new test project adds no runtime dependencies.
