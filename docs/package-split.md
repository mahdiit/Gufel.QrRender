# Optional converter package split (#39)

Recorded on 27 December 2026 on Windows 11 Enterprise with .NET SDK 10.0.400 in Release
configuration. Package sizes are the generated `.nupkg` files. Restored sizes come from clean
`dotnet restore` runs into separate package folders using the locally built packages plus
nuget.org.

## What changed

The core `Gufel.QrRender` package (project `Gufel.QrRender.Providers`) now contains only SVG
rendering, the embedded templates and graphics, and their UI-independent logo loading. Its
direct dependencies are `Gufel.QrRender.Models`, `Gufel.EcdKey`, and `QRCoder`. It no longer
brings in any converter library or converter native assets.

| Package | Project | Contents | Converter dependency |
|---|---|---|---|
| `Gufel.QrRender` | `Gufel.QrRender.Providers` | `SvgQrCode`, templates/graphics resources, `StaticResourceRepository`, `StaticLogoRepository`, SVG `LogoLoader`, `LicenseManager` | none |
| `Gufel.QrRender.SkiaSharp` | `Gufel.QrRender.SkiaSharp` | `SkiaSharpExport` (namespace unchanged: `Gufel.QrRender.Providers.Export.Skia`) | `SkiaSharp` 4.159.0, `Svg.Skia` 6.0.0 |
| `Gufel.QrRender.MagickNet` | `Gufel.QrRender.MagickNet` | `MagickNetExport` (`Gufel.QrRender.Providers.Export.Magick`) and `MagickRasterLogoLoader` (`Gufel.QrRender.Providers.Storage`) | `Magick.NET-Q8-AnyCPU` 15.1.2 |
| `Gufel.QrRender.Inkscape` | `Gufel.QrRender.Inkscape` | `InkscapeExportBuilder` and its enums (namespace unchanged: `Gufel.QrRender.Providers.Export.Inkscape`) | `CliWrap` 3.12.0 |

Each optional package depends on `Gufel.QrRender` at the same version, so installing one
converter also brings the SVG renderer.

### Raster logo loading

Raster logo decoding used Magick.NET inside the core `LogoLoader`. It now sits behind the
`IRasterLogoLoader` contract in `Gufel.QrRender.Models`:

- SVG logos still load with the core package only, including the existing DTD/entity
  protections, viewBox parsing, and embedded-logo cache.
- `MagickRasterLogoLoader` in `Gufel.QrRender.MagickNet` implements `IRasterLogoLoader` with the
  same formats (PNG, JPEG, GIF, BMP, WebP, TIFF), maximum input size (8192 pixels per side),
  downscale limit (512 pixels on the longest side), and validation messages as before.
- `LogoLoader` takes an optional `IRasterLogoLoader` constructor argument. When no raster loader
  is configured and a raster logo is requested, `LogoLoader.Load` throws `NotSupportedException`
  with the logo name and migration instructions instead of failing with a missing assembly or
  silently returning a broken logo.
- Microsoft DI resolves the optional constructor argument when `IRasterLogoLoader` is
  registered. `README.md`, the sample API, the sample console app, the benchmarks, and the test
  project are updated accordingly.

The sample API and sample console app reference all three optional packages because they expose
all backends. The new isolated samples under `samples/` reference the core plus one converter
each.

## Migration guide

### Only rendering SVG (including SVG logos)

No source change is needed. Upgrade `Gufel.QrRender`; the core package no longer restores
SkiaSharp, Magick.NET, CliWrap, HarfBuzzSharp, or their native packages. Remove explicit
converter package references you no longer use.

### Calling an export helper

Add the optional package that matches the helper you call. Namespaces and method signatures are
unchanged, so existing `using` directives keep compiling:

```sh
dotnet add package Gufel.QrRender.SkiaSharp   # SkiaSharpExport
dotnet add package Gufel.QrRender.MagickNet   # MagickNetExport
dotnet add package Gufel.QrRender.Inkscape    # InkscapeExportBuilder
```

For example, `SkiaSharpExport.SvgToPng(...)` still resolves from
`Gufel.QrRender.Providers.Export.Skia` once `Gufel.QrRender.SkiaSharp` is referenced. On Linux,
add `SkiaSharp.NativeAssets.Linux.NoDependencies` (or another SkiaSharp native assets package)
alongside it, as the sample API and SkiaSharp sample do.

### Loading raster logos (PNG, JPEG, GIF, BMP, WebP, TIFF)

Add `Gufel.QrRender.MagickNet` and wire `MagickRasterLogoLoader`:

```sh
dotnet add package Gufel.QrRender.MagickNet
```

```csharp
using Gufel.QrRender.Models.Storage;
using Gufel.QrRender.Providers.Storage;

// Microsoft DI: LogoLoader picks up the optional IRasterLogoLoader parameter.
services.AddSingleton<ILogoRepository, StaticLogoRepository>();
services.AddSingleton<IRasterLogoLoader, MagickRasterLogoLoader>();
services.AddSingleton<ILogoLoader, LogoLoader>();

// Or construct directly:
var logoLoader = new LogoLoader(new StaticLogoRepository(), new MagickRasterLogoLoader());
```

Calls that only load SVG logos can keep `new LogoLoader(repo)` or the DI registration without
`IRasterLogoLoader`.

## Isolated samples and tests

| Sample | References | What it proves |
|---|---|---|
| `samples/Gufel.QrRender.Sample.SvgOnly` | `Gufel.QrRender` only | Renders bundled template 1 to SVG without converter packages. Its dependency manifest contains no SkiaSharp, Svg.Skia, Magick, CliWrap, HarfBuzzSharp, or ImageMagick entries. |
| `samples/Gufel.QrRender.Sample.SkiaSharp` | core + `Gufel.QrRender.SkiaSharp` (plus `SkiaSharp.NativeAssets.Linux.NoDependencies` for Linux runs) | Renders template 1 and exports decodable PNG and PDF files with `SkiaSharpExport`. |
| `samples/Gufel.QrRender.Sample.MagickNet` | core + `Gufel.QrRender.MagickNet` | Exports PNG/PDF and loads a PNG logo through `MagickRasterLogoLoader` into the rendered SVG. |
| `samples/Gufel.QrRender.Sample.Inkscape` | core + `Gufel.QrRender.Inkscape` | Renders template 1, builds the Inkscape command, and runs PNG/PDF exports when Inkscape is available (skips execution with a message otherwise). |

Run them from the repository root:

```sh
dotnet run --project samples/Gufel.QrRender.Sample.SvgOnly/Gufel.QrRender.Sample.SvgOnly.csproj -c Release -- ./out
dotnet run --project samples/Gufel.QrRender.Sample.SkiaSharp/Gufel.QrRender.Sample.SkiaSharp.csproj -c Release -- ./out
dotnet run --project samples/Gufel.QrRender.Sample.MagickNet/Gufel.QrRender.Sample.MagickNet.csproj -c Release -- ./out
dotnet run --project samples/Gufel.QrRender.Sample.Inkscape/Gufel.QrRender.Sample.Inkscape.csproj -c Release -- ./out
```

`tests/Gufel.QrRender.Tests/OptionalPackageSampleTests.cs` runs all four samples as separate
processes and checks their outputs (including ZXing decoding of exported PNGs) plus the SVG-only
dependency manifest. `tests/Gufel.QrRender.Tests/PackageSplitTests.cs` reads the generated
`.nupkg` nuspecs and asserts the core package depends only on the SVG rendering requirements while
each optional package depends on `Gufel.QrRender` and its converter. `LogoLoaderTests` covers the
missing-raster-loader error and DI registration of `MagickRasterLogoLoader`.

## Package sizes and restored dependencies

### Published package sizes

| Package | Version | `.nupkg` bytes | KiB |
|---|---|---:|---:|
| `Gufel.QrRender` before | 2.0.32 | 123,542 | 120.6 |
| `Gufel.QrRender` after | 2.1.0 | 118,039 | 115.3 |
| `Gufel.QrRender.Models` | 2.1.0 | 18,787 | 18.3 |
| `Gufel.QrRender.SkiaSharp` | 2.1.0 | 12,583 | 12.3 |
| `Gufel.QrRender.MagickNet` | 2.1.0 | 11,803 | 11.5 |
| `Gufel.QrRender.Inkscape` | 2.1.0 | 13,103 | 12.8 |

The core package shrank by 5,503 bytes (4.5%) while dropping four direct converter dependencies.
The three optional packages add 37,489 bytes combined, and consumers only download the ones they
reference.

### Clean restore comparison

Each consumer restored a single package reference into its own empty package directory. Sizes
are the full restored package folders (extracted packages plus `.nupkg` files).

| Consumer | Resolved packages (direct + transitive) | Restored size | Converter packages restored |
|---|---:|---:|---|
| `Gufel.QrRender` 2.0.32 (before) | 23 | 1,139.88 MB | CliWrap, Magick.NET-Q8-AnyCPU + Core, SkiaSharp + native assets, HarfBuzzSharp + native assets, Svg.Skia chain, ExCSS, ShimSkiaSharp |
| `Gufel.QrRender` 2.1.0 (after) | 6 | 16.01 MB | none |
| `Gufel.QrRender.SkiaSharp` 2.1.0 | 21 | 780.93 MB | SkiaSharp + native assets, Svg.Skia chain, HarfBuzzSharp + native assets, ExCSS, ShimSkiaSharp |
| `Gufel.QrRender.MagickNet` 2.1.0 | 9 | 360.06 MB | Magick.NET-Q8-AnyCPU + Core |
| `Gufel.QrRender.Inkscape` 2.1.0 | 8 | 31.02 MB | CliWrap |

The SVG-only core restore dropped from 1,139.88 MB to 16.01 MB (98.6% smaller) and from 23
resolved packages to 6: `Gufel.QrRender`, `Gufel.QrRender.Models`, `Gufel.EcdKey`, `QRCoder`,
`System.Drawing.Common`, and `Microsoft.Win32.SystemEvents`. The SkiaSharp-based rows include
both SkiaSharp version folders restored by `Svg.Skia`'s dependency range.

This release is versioned as `2.1.0` rather than `2.0.33` because moving raster logo loading and
converter helpers into optional packages changes existing consumer behavior and dependency graphs.

## Dependency and advisory review

Before release, direct and transitive dependencies were audited for every project with:

```sh
dotnet list <project>.csproj package --vulnerable --include-transitive
dotnet list <project>.csproj package --deprecated --include-transitive
```

On 27 December 2026 all four projects (`Gufel.QrRender.Providers`, `Gufel.QrRender.SkiaSharp`,
`Gufel.QrRender.MagickNet`, `Gufel.QrRender.Inkscape`) reported no vulnerable packages and no
deprecated packages from the configured sources.

Advisory remediation remains tracked against #14: Magick.NET is pinned to 15.1.2, that dependency
is only restored by `Gufel.QrRender.MagickNet`, and the core package no longer pulls Magick.NET,
SkiaSharp, or their transitive native assets into every consumer. The split produces no new
compiler or restore warnings; the only build warnings are the 11 pre-existing nullable warnings
in `Gufel.QrRender.Api/Controllers/QrRenderOptionViewModel.cs` covered by the quality-gate work
in #60.
