using System.Diagnostics.CodeAnalysis;

[assembly: SuppressMessage(
    "Naming",
    "CA1707:Identifiers should not contain underscores",
    Justification = "Enum member names map directly to Inkscape CLI values (--export-png-color-mode=RGBA_8, --export-pdf-version=1.5).",
    Scope = "type",
    Target = "~T:Gufel.QrRender.Providers.Export.Inkscape.InkscapePngColorMode")]

[assembly: SuppressMessage(
    "Naming",
    "CA1707:Identifiers should not contain underscores",
    Justification = "Enum member names map directly to Inkscape CLI values (--export-png-color-mode=RGBA_8, --export-pdf-version=1.5).",
    Scope = "type",
    Target = "~T:Gufel.QrRender.Providers.Export.Inkscape.InkscapePdfVersion")]
