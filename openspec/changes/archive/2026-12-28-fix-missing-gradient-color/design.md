# Design

## Context

The two mask-opening branches depend on the second color, while the closing branch checks only the fill type. Eye coverage determines where the mask starts. The solution targets .NET 9 and has no test project.

## Goals / Non-Goals

Preserve the order of the eyes, body and logo. Leave the public option model, license checks and exporters unchanged.

## Decisions

- Validate the gradient in the shared rendering overload before building SVG. Falling back to solid would hide a caller error and could leave white modules on a white background.
- Use one decision for opening and closing the mask. Only eye placement depends on the eye flag.
- Add an xUnit project using the real renderer and embedded resources. Parsing the XML and checking mask membership allows unrelated formatting changes that would break string snapshots.

## Risks / Trade-offs

- Earlier failure for invalid input → document the required second color and exception in the changelog.
- Accidental changes to eye coverage → exercise both eye settings with every fill and color combination.
