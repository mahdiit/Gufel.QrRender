# Gufel Advanced QrCode Svg Render
[![NuGet Version](https://img.shields.io/nuget/vpre/Gufel.QrRender)](https://www.nuget.org/packages/Gufel.QrRender)
[![Test coverage](https://raw.githubusercontent.com/mahdiit/Gufel.QrRender/badges/badge_linecoverage.svg)](https://github.com/mahdiit/Gufel.QrRender/actions/workflows/ci.yml)


Based on [`QRCoder`](https://github.com/Shane32/QRCoder) [`nuget`](https://www.nuget.org/packages/QRCoder) package, this package exports qrcode as high quality vector svg format with customization and templates. SVG rendering and its embedded resources live in the core `Gufel.QrRender` package; PNG and PDF export are provided by optional `Gufel.QrRender.SkiaSharp`, `Gufel.QrRender.MagickNet`, and `Gufel.QrRender.Inkscape` packages.

Choose from [29 predefined templates](https://github.com/mahdiit/Gufel.QrRender/blob/master/Asset/template.md) to render an SVG QR code.

The packages require .NET 10 (since version 2.0.0). SVG logos load with the core package. Raster logos (PNG, JPEG, GIF, BMP, WebP or TIFF) require the optional `Gufel.QrRender.MagickNet` package and its `MagickRasterLogoLoader`. Raster logos are resized to fit within 512 pixels on their longest side when embedded, and source images larger than 8192 pixels on either side are rejected.

| ![13](https://raw.githubusercontent.com/mahdiit/Gufel.QrRender/master/Asset/template/13.png)  | ![15](https://raw.githubusercontent.com/mahdiit/Gufel.QrRender/master/Asset/template/15.png) |
|:---:|:--:|

## Installation

```sh
dotnet add package Gufel.QrRender
```

PNG and PDF export are optional, and each converter is a separate package:

```sh
dotnet add package Gufel.QrRender.SkiaSharp   # SkiaSharp exporter (default in the sample API)
dotnet add package Gufel.QrRender.MagickNet   # Magick.NET exporter and raster logo loader
dotnet add package Gufel.QrRender.Inkscape    # Inkscape CLI exporter
```

Export namespaces are unchanged (`Gufel.QrRender.Providers.Export.Skia`, `.Magick`, `.Inkscape`). See [docs/package-split.md](https://github.com/mahdiit/Gufel.QrRender/blob/master/docs/package-split.md) for what moved, migration steps for existing consumers, and the before/after restored dependency and package-size comparison.

The packages are also mirrored to GitHub Packages, and the sample API is published as a container image to GitHub Container Registry:

```sh
docker pull ghcr.io/mahdiit/gufel.qrrender:latest
```

See [docs/releasing.md](https://github.com/mahdiit/Gufel.QrRender/blob/master/docs/releasing.md) for feed configuration, image tags, and the release process.

## Features:

1. ⭐ Customization of eye color, eye frame and eye
2. ⭐ Gradient customization
3. ⭐ Ability to define and rotate eye graphics based on placement
4. ⭐ Ability to customize all graphics by defining dedicated storage
5. ⭐ Template definition to simplify production
6. ⭐ Optional PDF and PNG output helper packages
7. ⭐ Sample and Dockerized project
8. ⭐ Outputs work on all operating systems: Linux, Mac and Windows

| ![Vectorized](https://raw.githubusercontent.com/mahdiit/Gufel.QrRender/master/Asset/diff/Vectorized.png)  | ![Rasterisation](https://raw.githubusercontent.com/mahdiit/Gufel.QrRender/master/Asset/diff/Rasterisation.png)
|:---:|:--:|
| Vectorized | Rasterized |

## Build and test

Run these commands from the repository root with the .NET 10 SDK and Docker installed.

Provider tests run against isolated SQLite files and isolated PostgreSQL databases. Set `QRRENDER_TEST_POSTGRES` to an admin connection string for a PostgreSQL 18 test server (tests create and drop uniquely named `qrrender_test_*` databases and never target an operator database):

```sh
export QRRENDER_TEST_POSTGRES="Host=127.0.0.1;Port=5432;Username=postgres;Password=postgres"
dotnet build Gufel.QrRender.slnx -c Release
dotnet test --solution Gufel.QrRender.slnx -c Release --no-build
docker build -f Gufel.QrRender.Api/Dockerfile -t gufel-qrrender .
docker run --rm -p 127.0.0.1:8080:8080 gufel-qrrender
```

The template regression suite (174 decode cases across all 29 templates plus reviewed visual baselines) runs as part
of the normal test command. Run only that suite locally or in a focused CI job with:

```sh
dotnet test --project tests/Gufel.QrRender.Tests/Gufel.QrRender.Tests.csproj -c Release --filter-trait "Category=TemplateRegression"
```

See [docs/template-regression-tests.md](docs/template-regression-tests.md) for the payload matrix, tracked known
failures, failure artifacts, and the review flow for updating visual baselines.

The API reads its license from the `LICENSE_TYPE` and `LICENSE_KEY` environment variables. `LICENSE_TYPE` defaults to `OpenSource`; for commercial use pass `-e LICENSE_TYPE=Commercial -e LICENSE_KEY=<your-license-key>`.

Open [Swagger UI](http://127.0.0.1:8080/swagger) to try the sample API. The container includes Inkscape, Magick.NET and SkiaSharp.

### Sample API export services

`GET /QrCode` and `POST /QrCode` return SVG directly. For PNG and PDF conversions, `SkiaSharp` is the default and runs in memory without writing temporary files:

```text
GET /QrCode?templateId=1&exportType=Png&payload=sample&level=M
```

Omit `serviceType` (or send `"serviceType": null` in the POST body) to use the default. To select another backend explicitly, pass `serviceType=MagicNet` or `serviceType=Inkscape` in the query string, or `"serviceType": "MagicNet"` / `"serviceType": "Inkscape"` in the POST body. Inkscape requires `INKSCAPE_PATH`; both alternatives use their existing file-based helpers. See [docs/in-memory-export.md](docs/in-memory-export.md) for the cross-backend benchmark and fidelity comparison.

## Catalog storage and management

The sample API stores templates, graphics and logos in a persistent database instead of relying only on embedded resources. On first startup it applies migrations and imports the shipped catalog once (29 templates, 389 graphics in 81 assets and 7 logos) transactionally; subsequent restarts preserve edits, deletions and even an emptied catalog.

Set `Storage:Provider` in [appsettings.json](Gufel.QrRender.Api/appsettings.json) or override it with `Storage__Provider` at startup. Each API instance uses exactly one provider for management and rendering. Restart the API to switch providers. Data stays in its original database.

- **SQLite** is the default. An empty `ConnectionStrings:QrRender` uses `qrrender.db` locally. The Docker image sets `ConnectionStrings__QrRender` to `Data Source=/data/qrrender.db`.
- **PostgreSQL** is selected with `Storage__Provider=PostgreSql` and a connection string in `ConnectionStrings__QrRender`. Missing settings, unknown providers and initialization failures stop startup with redacted diagnostics.

See [docs/catalog-storage.md](docs/catalog-storage.md) for configuration, migration commands, the initial import and backup/rollback procedures.

### Management endpoints

`/api/templates` and `/api/assets` expose JSON CRUD for presets, frame/ball graphics, complete 16-variant body styles and SVG/raster logos. Both existing `GET /QrCode` and `POST /QrCode` routes render from the same live catalog, so committed changes appear on the next request without restarting. There is no authentication scheme; restrict these management routes to a trusted management network at ingress before public deployment. See [docs/catalog-management.md](docs/catalog-management.md) for schemas, validation rules, examples, request limits and status codes.

### Docker configurations

The image supports both providers without rebuilding:

```sh
# SQLite with a persistent named volume mounted at /data
docker compose -f docker-compose.sqlite.yml up --build

# PostgreSQL 18 with external credentials supplied through the environment
POSTGRES_PASSWORD='<secret>' docker compose -f docker-compose.postgresql.yml up --build
```

The PostgreSQL compose file stores no secrets and waits for the `postgres:18-trixie` service health check before starting the API. See [docs/catalog-storage.md](docs/catalog-storage.md) for backup and rollback steps.

## Sample:
web api sample project found under folder: `Gufel.QrRender.Api` (database-backed catalog, Docker compose examples and Inkscape/Magick.NET/SkiaSharp export)

console project found under folder: `Gufel.QrRender.SampleConsoleApp` (standalone embedded-resource library usage)

Before rendering your first QR code, choose and activate the license that matches your use case.
The open-source license is the GNU General Public License v3.0 (GPLv3) only; see [LICENSE](https://github.com/mahdiit/Gufel.QrRender/blob/master/LICENSE) for the full text. A separate [commercial license](https://github.com/mahdiit/Gufel.QrRender/blob/master/COMMERCIAL-LICENSE.md) is available for closed-source or proprietary applications that cannot comply with the GPLv3.
Use `LicenseType.OpenSource` when your project is open-source and distributed under GPLv3-compatible terms, or `LicenseType.Commercial` with your commercial license key for closed-source or proprietary applications.

```csharp
using Gufel.QrRender.Providers.License;

// Open-source mode (GPLv3)
LicenseManager.SetLicense(LicenseType.OpenSource);

// Or commercial mode (replace with your license key)
// LicenseManager.SetLicense(LicenseType.Commercial, "your-license-key");
```

The license must be initialized before the first render call (`GetGraphic`).

To start the creation of qrcode, you need qrcode data that can be generated using payload or simple text. Refer to QRCoder for more information. 

```csharp
using QRCoder;

using var qrCodeData = QRCodeGenerator.GenerateQrCode("https://github.com/mahdiit", QRCodeGenerator.ECCLevel.M);
```
main class must load resources and svg graphics for creating qrcode, so we need to register default implementation and static content for resource:
```csharp
using Gufel.QrRender.Models.Storage;
using Gufel.QrRender.Providers.Storage;

services.AddSingleton<ILogoRepository, StaticLogoRepository>();
services.AddSingleton<ILogoLoader, LogoLoader>();
services.AddSingleton<IResourceRepository, StaticResourceRepository>();
```
> note: the default resource manager uses static resources that are embedded in the assembly

When rendering raster logos, add the `Gufel.QrRender.MagickNet` package and register its loader:

```csharp
using Gufel.QrRender.Models.Storage;
using Gufel.QrRender.Providers.Storage;

services.AddSingleton<IRasterLogoLoader, MagickRasterLogoLoader>();
```

`LogoLoader` takes the optional `IRasterLogoLoader` constructor argument, so the existing registration above picks it up. When constructing directly, pass the loader as the second argument: `new LogoLoader(repo, new MagickRasterLogoLoader())`. SVG logos still work with the core package alone; raster logos without a loader throw `NotSupportedException` with migration guidance.

next pass `qrCodeData` to main svg creator:
```csharp
using Gufel.QrRender.Providers;

using var svgRenderer = new SvgQrCode(app.GetRequiredService<IResourceRepository>());
svgRenderer.SetQRCodeData(qrCodeData);
```
> note: `SvgQrCode` takes ownership of the data passed to `SetQRCodeData`: disposing the renderer also disposes the `QRCodeData`. Use one `SvgQrCode` per QR code, do not share it between threads, and do not reuse its `QRCodeData` after the renderer is disposed. `StaticResourceRepository` and `LogoLoader` can be registered as singletons, as above.

to complete creation of high quality vector qrcode you need to pass [options](https://github.com/mahdiit/Gufel.QrRender/blob/master/Asset/graphics.md) or template. simple way is predefined template. 
see [template list](https://github.com/mahdiit/Gufel.QrRender/blob/master/Asset/template.md)
```csharp
svgRenderer.GetGraphic(templateId: 1).SvgContent
```

## Resource catalog and design packs

`StaticResourceRepository` also implements `IResourceCatalog`, so you can enumerate available templates and supported graphic IDs instead of hardcoding them:

```csharp
using Gufel.QrRender.Models;
using Gufel.QrRender.Models.Storage;

var catalog = app.GetRequiredService<IResourceCatalog>();
foreach (var template in catalog.Templates)
    Console.WriteLine($"{template.Code}: {template.Name}");

var templateExists = catalog.ContainsTemplate(6);
var frameExists = catalog.ContainsGraphic("12", QrGraphicType.Frame);
```

The embedded 29 presets and graphics are always available. A version 1 design pack can add entries with arbitrary, nonconsecutive IDs, for example:

```json
{
  "Version": 1,
  "Templates": [
    { "Code": 105, "Name": "Custom Preset", "Body": 6, "Frame": 12, "Ball": 13 }
  ]
}
```

```csharp
using Gufel.QrRender.Models.Storage.Model;

var pack = DesignPack.FromJson(File.ReadAllText("design-pack.json"));
var repository = new StaticResourceRepository(
    app.GetRequiredService<ILogoLoader>(), pack);
```

Pack templates must use unique codes (built-in presets cannot be replaced) and must reference existing frame, ball, and body graphic IDs. Unsupported pack versions throw `NotSupportedException` with the supported version, and templates that reference missing IDs throw `InvalidDataException`; the built-in catalog is not modified.

## Quiet zones

`QrRenderOption` resolves the quiet zone from the final module grid by default. `QuietZoneModules` defaults to `4` (the QR specification margin), so the same number of modules surrounds short and dense payloads at any `BoxSize`; the SVG viewport, background and layer placement all use that resolved margin.

```csharp
var option = new QrRenderOption(512)
{
    QuietZoneModules = 4 // optional; 4 is the default
};
```

To keep an explicit pixel margin (including zero), set `QuietZone`. Explicit pixel values always take precedence over `QuietZoneModules`, so callers that need the previous 7% pixel margin can retain their existing dimensions:

```csharp
var boxSize = 512;
var legacyMargin = Convert.ToInt32(Math.Floor(boxSize * 0.07)); // 35 px
var option = new QrRenderOption(boxSize) { QuietZone = legacyMargin };
```

`GetGraphic` still returns the requested `BoxSize` (excluding the quiet zone), while the SVG `width`, `height` and `viewBox` include both resolved margins. Use `ResolveQuietZone(moduleCount)` and `ResolveViewWidth(moduleCount)` to predict the geometry after encoding. Templates use `QuietZonePixel` for explicit pixel margins (all built-in presets set it) or `QuietZoneModules` for a module-based margin; see [Asset/template.md](Asset/template.md).

## Logos and scannability

A logo covers data modules in the center of the QR code, so pair every logo with error correction level `H` (`QRCodeGenerator.ECCLevel.H`) to leave enough recovery capacity for scanners:

```csharp
using Gufel.QrRender.Models;
using Gufel.QrRender.Providers;
using QRCoder;

using var qrCodeData = QRCodeGenerator.GenerateQrCode(payload, QRCodeGenerator.ECCLevel.H);
```

Logo placement is unchanged by default: the logo footprint is centered at 20% of `BoxSize` (`LogoBoxRatio = 0.20`) with no backing plate. To improve contrast around the logo, opt into a backing plate and module-based padding. Padding shrinks the artwork inside the same footprint, and the plate fills the full footprint behind it:

```csharp
var option = new QrRenderOption(512)
{
    Logo = logo,
    LogoBoxRatio = 0.20,            // default; keep at or below 20%
    LogoPadding = 1,                // opt-in padding per side, in modules
    LogoBackground = Color.White    // opt-in backing plate
};
```

When `LogoPadding` is `0` and `LogoBackground` is `null`, the rendered SVG is identical to previous versions. Built-in templates 5 (Twitter) and 7 (VK) opt into an accessible blue and a white logo plate with 2-module padding so dense payloads decode reliably at ECC `M` as well.

Use `QrRenderDiagnostics.Check` to audit a configuration before rendering. Diagnostics are warnings only; they never throw for aesthetic choices or alter the SVG:

```csharp
var moduleCount = qrCodeData.ModuleMatrix.Count - 8; // pass when QuietZone is set in pixels
var diagnostics = QrRenderDiagnostics.Check(option, QRCodeGenerator.ECCLevel.H, moduleCount);
foreach (var diagnostic in diagnostics)
    Console.WriteLine($"{diagnostic.Issue}: {diagnostic.Message}");
```

The diagnostics report:

- module contrast below `3:1` against the background (including gradient stops),
- a logo footprint above `20%` of `BoxSize` (`LogoBoxRatio > 0.20`),
- a logo combined with error correction below `H`,
- a quiet zone below `4` modules (module count is needed to resolve an explicit pixel `QuietZone`),
- a `BoxSize` below `128` pixels.

## Convert Helper
there are 3 helpers for converting svg content to pdf or png and each of them has pros and cons and there is a commercial library that can help. in this library use a free/open source and fast solution. Each helper lives in its optional package: `Gufel.QrRender.SkiaSharp` (`SkiaSharpExport`), `Gufel.QrRender.MagickNet` (`MagickNetExport`), and `Gufel.QrRender.Inkscape` (`InkscapeExportBuilder`). Install the package for the backend you use; the namespaces shown below are unchanged. See [docs/package-split.md](docs/package-split.md) for the migration guide.

| Method       | Platform           | Free | Quality    |
| ------------ | ------------------ | ---- | ---------- |
| ⭐ Svg.Skia     | Cross-platform     | ✅    | Excellent  |
| ⭐ Magick.NET   | Cross-platform     | ✅    | Excellent  |
| ⭐ Inkscape CLI | Any OS w/ Inkscape | ✅    | Very high  |
| Aspose.SVG   | Any                | ❌    | Enterprise |

| Method         | Vector PDF | Cross-Platform | Free | Dependencies         |
| -------------- | ---------- | -------------- | ---- | -------------------- |
| Svg.Skia       | ✅          | ✅              | ✅    | SkiaSharp + Svg.Skia |
| Aspose.SVG     | ✅          | ✅              | ❌    | Paid library         |
| Magick.NET     | ❌ (raster) | ✅              | ✅    | ImageMagick core     |
| Inkscape CLI   | ✅          | ✅              | ✅    | Inkscape installed   |


### Inkscape Cli
for setting inkscape parameters see [official inkscape documentation](https://inkscape.org/doc/inkscape-man.html)

for working with inkscape, first install Inkscape in os or docker image and then pass the executable file to the helper service:
```csharp
// Windows 
// C:\Program Files\Inkscape\bin\inkscape.exe
// Linux
// usr/bin/inkscape
var inkscape = new InkscapeExportBuilder(path);
inkscape.ExportType([InkscapeExportTypes.pdf, InkscapeExportTypes.png]);
inkscape.InputFile(svgPath);

// default output path is input folder
await inkscape.Execute();
```
install docker file sample:
```bash
USER root
# Install Inkscape
RUN apt-get update && \
    apt-get install -y inkscape && \
    apt-get clean && \
    rm -rf /var/lib/apt/lists/*

# Print Inkscape path and set environment variable
RUN which inkscape
ENV INKSCAPE_PATH=/usr/bin/inkscape
```
### SkiaSharp
```csharp
SkiaSharpExport.SvgToPdf(svgPath, svgPath + "-skia.pdf");
SkiaSharpExport.SvgToPng(svgPath, svgPath + "-skia.png");
```

Stream overloads convert existing SVG content without temporary files:

```csharp
using var input = new MemoryStream(Encoding.UTF8.GetBytes(svgContent));
using var output = new MemoryStream();
SkiaSharpExport.SvgToPng(input, output, "qr.svg");
```

### MagickNet
```csharp
MagickNetExport.SvgToPdf(svgPath, svgPath + "-magick.pdf");
MagickNetExport.SvgToPng(svgPath, svgPath + "-magick.png");
```
## License

Gufel.QrRender is available under two separate, independent licenses:

- **Open-source license:** [GNU General Public License v3.0](https://github.com/mahdiit/Gufel.QrRender/blob/master/LICENSE) (GPLv3 only). See [LICENSE](https://github.com/mahdiit/Gufel.QrRender/blob/master/LICENSE) for the full text.
- **Commercial license:** separate terms for closed-source, proprietary, or otherwise GPLv3-incompatible use. See [COMMERCIAL-LICENSE.md](https://github.com/mahdiit/Gufel.QrRender/blob/master/COMMERCIAL-LICENSE.md).

The commercial license is an alternative to the GPLv3 and does not restrict the rights granted by the GPLv3.

