# Gufel.QrRender — Code, Correctness & Performance Review

> **Historical document.** It describes the code as it was on 2026-12-13, before version 1.0.1. Most findings have been
> fixed since then: the *Status* column of the [findings index](#findings-index) says in which version, taken from
> [CHANGELOG.md](CHANGELOG.md). The text below the index was not updated.

> **Review date:** 2026-12-13
> **Scope:** entire repository — `Gufel.QrRender.Models`, `Gufel.QrRender.Providers`, both samples, embedded resources, packaging, documentation.
> **Method:** full source read + build + runtime probes (render, XML parse, Skia/Magick export, ZXing decode, culture matrix, BenchmarkDotNet-style timing).
> **Nothing in the repository was modified to produce this report.** Probe projects were created outside the repo under `%TEMP%\opencode\qrprobe`, `cultureprobe`, `exportprobe`.

---

## 1. Baseline

| Metric | Value |
|---|---|
| Build | **0 errors**, **340 warnings** (≈320 NuGet vulnerability advisories + `CS8618`/`CS8602`) |
| Tests | **none** (no test project in the solution) |
| Templates | 19 (README says 20) |
| Graphics | 336 body (21 styles × 16 neighbour combos), 25 frame, 28 ball entries |
| Scannability (ZXing, 2120 px) | **17 / 19 templates decode**; templates **6** and **15** fail |
| Largest output observed | **2.66 MB SVG** (v40, template 2) |
| Slowest render observed | **~47 ms** (133 modules, template 2) |
| Exports | Skia PNG 2120×2120 / 23 KB; Skia PDF **2120 pt ≈ 29.4 in**; Magick PDF 1590 pt / 160 KB (raster) |

### Severity legend

| Level | Meaning |
|---|---|
| **P0** | Produces invalid output, unscannable QR codes, wrong licence behaviour, or hard failure. Fix before next release. |
| **P1** | Security, correctness edge cases, performance cliffs, dependency/packaging problems. |
| **P2** | API design, maintainability, docs, samples, tooling. |

### Findings index

| ID | Severity | Finding | File | Status in 2.3.0 |
|---|---|---|---|---|
| B01 | P0 | Malformed SVG when gradient type set without gradient colour | `SvgQrCode.cs:61-91` | Fixed in 1.0.1 |
| B02 | P0 | QR content overflows viewport → clipped, unscannable | `SvgQrCode.cs:47-56`, `QrRenderOption.cs:15` | Fixed in 1.0.2 |
| B03 | P0 | Raster logos: undeclared `xlink`, wrong size, stretched | `SvgQrCode.cs:16,100-115` | Fixed in 2.0.1 |
| B04 | P0 | Culture-dependent SVG (logos misplaced/broken on fa-IR, de-DE) | `SvgQrCode.cs:109,113` | Fixed in 2.0.2 |
| B05 | P0 | Body style `2` circle is offset and overflows its cell → template 15 unscannable | `Resources/GraphicData.json` | Fixed in 2.0.3 |
| B06 | P0 | Default 25 % logo breaks scanning (templates 6, 15) | `SvgQrCode.cs:104` | Fixed in 2.0.4 |
| B07 | P0 | Expired commercial licence accepted; expiry never re-checked | `LicenseManager.cs:38,51` | Fixed in 2.0.5 |
| B08 | P1 | O(n) graphic lookup per dark module (369 items × 13,668 modules) | `StaticResourceRepository.cs:24` | Fixed in 2.0.6 |
| B09 | P1 | Template + logo re-parsed/re-encoded on every render | `StaticResourceRepository.cs:43-74`, `LogoLoader.cs:92` | Fixed in 2.0.7 |
| B10 | P1 | XXE/DoS: SVG logo parsing accepts DTD/entities | `LogoLoader.cs:55-56` | Fixed in 2.0.8 |
| B11 | P1 | `viewBox` parsing rejects valid SVGs; non-zero origin offsets logo | `LogoLoader.cs:62-80` | Fixed in 2.0.9 |
| B12 | P1 | `StaticLogoRepository` can return `null`, always claims `IsSvg` | `StaticLogoRepository.cs:7-10` | Fixed in 2.0.10 |
| B13 | P1 | Custom template without `QuietZonePixel` gets quiet zone `0` | `StaticResourceRepository.cs:72` | Fixed in 2.0.11 |
| B14 | P1 | Known vulnerable packages (ImageSharp 3.1.11, Magick.NET 14.9.0) | `Providers.csproj` | Fixed in 2.0.0 |
| B15 | P1 | Core package forces ~100 MB of native dependencies | `Providers.csproj` | Fixed in 2.1.0 |
| B16 | P1 | `System.Drawing.Common` contradicts cross-platform claim; unused deps | `Models.csproj`, `ColorExtenstion.cs:9` | Fixed: `System.Drawing.Common` is no longer referenced |
| B17 | P1 | Sample Web API always throws: `wwwroot/_temp` does not exist | `QrCodeController.cs:90` | Fixed in 2.0.0 |
| B18 | P1 | Duplicate `grad`/`gmask` IDs when multiple QRs are inlined | `SvgQrCode.cs:17-19` | Fixed in 2.0.12 |
| B19 | P1 | `LogoSize = 0` → `scale(Infinity)` | `SvgQrCode.cs:108` | Fixed in 2.0.15 |
| B20 | P1 | `BoxSize <= 0` / negative `QuietZone` not validated | `QrRenderOption.cs:7-9` | Fixed in 2.0.15 |
| B21 | P1 | Generic `Exception` for bad IDs; range validation only in the sample | `StaticResourceRepository.cs:29,38` | Fixed in 2.0.15 |
| B22 | P2 | Missing `viewBox`, `role`, `<title>` | `SvgQrCode.cs:56` | Fixed in 2.0.18 |
| B23 | P2 | `shape-rendering="crispEdges"` on root degrades curved eyes | `SvgQrCode.cs:56` | Fixed in 2.0.27 |
| B24 | P2 | `ColorExtenstion` typo; alpha dropped; no `TryFromHtml` | `ColorExtenstion.cs` | Partly: alpha kept since 2.0.18; class name and `TryFromHtml` open |
| B25 | P2 | Quiet zone is pixels, computed from ctor arg not final `BoxSize` | `QrRenderOption.cs:9` | Fixed in 2.0.18 |
| B26 | P2 | Confusing gradient API (`BackgroundType` is body fill, `HasGradient` is eyes) | Models | Open |
| B27 | P2 | `Body = 0` magic number for "plain square" | Models | Open |
| B28 | P2 | ~20 `CS8618` warnings from non-nullable model properties | Models | Fixed in 2.0.21 |
| B29 | P2 | Redundant `IDisposable`; no null check; undocumented data ownership | `SvgQrCode.cs:11-13` | Partly: null check since 2.0.21; ownership not documented |
| B30 | P2 | JSON deserialization with `!` and generic exceptions | `StaticResourceRepository.cs` | Not checked |
| B31 | P2 | Skia export: null `Picture` dereference, double allocation, PDF page size | `SkiaSharpExport.cs` | Fixed in 2.0.24, except the PDF page size (not checked) |
| B32 | P2 | Inkscape builder: string args, no cancellation, missing enum values | `InkscapeExportBuilder.cs` | Partly: argument tokens since 2.0.24; rest not checked |
| B33 | P2 | Raster logos embedded at full resolution → huge SVGs | `LogoLoader.cs:15-33` | Fixed in 2.0.27 |
| B34 | P2 | Packaging: pack-on-build, no XML docs, no SourceLink, net9.0 only | `Providers.csproj` | Partly: .NET 10 since 2.0.0; still packs on build, no SourceLink |
| B35 | P2 | Stale resx entries shipped (`Name1`, `Color1`, `Bitmap1`, `Icon1`) | `Resources.resx` | Open |
| B36 | P2 | README: 20 vs 19 templates; missing install + licence activation | `README.md` | Fixed in 2.0.24 |
| B37 | P2 | Docs/behaviour mismatch for `QuietZonePixel`; typos | `Asset/*.md` | Fixed in 2.0.27 |
| B38 | P2 | Sample API: temp files never deleted, timestamp collisions, no cancellation, no 400s | `QrCodeController.cs` | Partly: temp files and names since 2.0.0; rest not checked |
| B39 | P2 | Docker final image runs as root; +500 MB Inkscape | `Dockerfile` | Partly: non-root since 2.0.0; image size not checked |
| B40 | P2 | No CI, tests, benchmarks, CHANGELOG, SECURITY, CONTRIBUTING, `.editorconfig` | repo | Partly: CI, tests, benchmarks, CHANGELOG and `.editorconfig` added; SECURITY and CONTRIBUTING open |

---

## 2. P0 — Critical bugs

### B01 — Malformed SVG when a gradient type is set without a gradient colour

**File:** `Gufel.QrRender.Providers/SvgQrCode.cs:61-91`

The `<defs>`/`<mask>` block is only opened when `option.Colors.Gradient.HasValue`, but the closing block is written whenever `BackgroundType != QrColorType.Solid`:

```csharp
if (option.Colors.BackgroundType != QrColorType.Solid)
{
    svgFile.AppendLine("</mask></defs>");   // emitted unconditionally
    svgFile.AppendLine(string.Format(GradientMaskPixel, boxSize, boxSize));
}
```

**Reproduction:** a `QrRenderOption` with `BackgroundType = LinearGradient` and `Gradient = null`:

```
defs open/close = 0/1; mask open/close = 0/1
XmlException: The 'g' start tag on line 2 position 2 does not match the end tag of 'mask'. Line 231, position 3.
```

**Impact:** invalid SVG from a public API; all downstream exporters fail.

**Fix:** validate the invariant and/or track state:

```csharp
if (option.Colors.BackgroundType != QrColorType.Solid)
{
    if (!option.Colors.Gradient.HasValue)
        throw new ArgumentException(
            "Colors.Gradient must be set when BackgroundType is LinearGradient or RadialGradient.",
            nameof(option));
}
```

And only emit `</mask></defs>` when a mask was actually opened (a `bool hasMask` local). Add a unit test for every `BackgroundType` × `Gradient` (set/null) combination.

---

### B02 — QR content can overflow the SVG viewport (clipping → unscannable)

**Files:** `SvgQrCode.cs:47-56`, `QrRenderOption.cs:15`

```csharp
var boxCount = QrCodeData.ModuleMatrix.Count - 8;
var pixelsPerModule = option.BoxSize / (double)boxCount;
var bestModuleSize = Convert.ToInt32(Math.Ceiling(pixelsPerModule)); // rounds UP
var boxSize = bestModuleSize * boxCount;                             // grows
pixelsPerModule = bestModuleSize;
...
$"width=\"{option.ViewWidth}\" height=\"{option.ViewWidth}\""        // stays at BoxSize + 2*QuietZone
```

Content occupies `QuietZone + boxSize`, but the viewport is `BoxSize + 2 * QuietZone`. When `boxSize` is rounded up by more than the quiet zone, the right/bottom rows are clipped.

**Measured:**

| BoxSize | Payload | viewport | content end | Result |
|---|---|---|---|---|
| 128 | short (v2) | 144 | 155 | **clipped 11 px** |
| 128 | 300 chars (v10) | 144 | 191 | **clipped 47 px** |
| 200 | 300 chars (v10) | 228 | 258 | **clipped 30 px** |
| 512 | 300 chars (v10) | 582 | 584 | **clipped 2 px** |
| 512 | 2500 chars (v40) | 582 | 695 | **clipped 113 px** |
| 2000 | 2500 chars (v40) | 2280 | 2285 | **clipped 5 px → ZXing cannot decode** |

Even when it does not clip, the quiet zone is asymmetric (e.g. `BoxSize = 2000`, v2: left/top 140 px, right/bottom ≈ 79 px), and `GetGraphic` returns a `BoxSize` (e.g. 2145) different from `option.BoxSize` (2000), so callers cannot rely on the requested size.

**Fix (minimal breaking change):** keep the requested size and let module pixels be fractional:

```csharp
var pixelsPerModule = option.BoxSize / (double)boxCount; // no ceiling
```

Or, if integer module sizes are required for crisp rendering:

```csharp
var bestModuleSize = Math.Max(1, (int)Math.Ceiling(option.BoxSize / (double)boxCount));
var boxSize = bestModuleSize * boxCount;
var viewWidth = boxSize + option.QuietZone * 2;
// use viewWidth for width/height, add viewBox="0 0 {viewWidth} {viewWidth}"
// and return viewWidth (or a result object) to the caller
```

Use the same computed value for `width`, `height`, `viewBox`, the background rect, and the returned size. Add the Phase 1 geometry test.

---

### B03 — Raster logos produce invalid SVG and the wrong size

**File:** `SvgQrCode.cs:16, 100-115`

```csharp
private const string LogoHolder =
    "<g id=\"Logo\" transform=\"translate({0},{0})\"><image transform=\"\" width=\"{1}\" height=\"{1}\" xlink:href=\"{2}\" /></g>";
...
svgFile.AppendLine(string.Format(LogoHolder, pos, pos, option.Logo.Data));
```

Three defects:

1. **`xlink:href` without `xmlns:xlink`** — the root `<svg>` only declares `xmlns="http://www.w3.org/2000/svg"`.
2. **`width`/`height` use `pos`**, not `logoWidth` — the raster logo is rendered ~1.5× too large.
3. **`LogoSize` is ignored** — non-square logos are stretched to a square.

**Reproduction:** a 120×60 PNG logo at `BoxSize = 512`:

```
output contains xlink:href: True, declares xmlns:xlink: False
<image transform="" width="196.875" height="196.875" xlink:href="data:image/png;base64,..."/>
XmlException: 'xlink' is an undeclared prefix.
SkiaSharpExport.SvgToPng -> XmlException
```

**Impact:** any raster logo cannot be exported to PNG/PDF via Skia (and likely Inkscape). SVG logos are unaffected.

**Fix:**

```csharp
private const string LogoHolder =
    "<g id=\"Logo\" transform=\"translate({0},{1})\">" +
    "<image width=\"{2}\" height=\"{3}\" preserveAspectRatio=\"xMidYMid meet\" " +
    "href=\"data:...\" /></g>";
```

- Compute `logoHeight = logoWidth * LogoSize.Height / LogoSize.Width`.
- Add `xmlns:xlink="http://www.w3.org/1999/xlink"` to the root (or use SVG 2 `href`).
- Remove `transform=""`.
- Optionally emit a white plate behind the logo (see B06).

Add a test that parses every output with `XDocument` and renders a raster-logo QR to PNG.

---

### B04 — Culture-dependent SVG output

**File:** `SvgQrCode.cs:109, 113` (`CreateLogo`)

`string.Format` uses `CultureInfo.CurrentCulture`; only `scaleSize` goes through the invariant `SvgVal()`.

**Reproduction (template 6, payload forcing 33 modules):**

```
invariant: <g transform="translate(754.875,754.875) scale(0.50325, 0.50325)">
fa-IR    : <g transform="translate(754/875,754/875) scale(0.50325, 0.50325)">
de-DE    : <g transform="translate(754,875,754,875) scale(0.50325, 0.50325)">
```

- `translate(754/875, ...)` — invalid numeric token.
- `translate(754,875,754,875)` — 4 arguments; `translate()` accepts 1 or 2 → the transform is invalid, so the logo is drawn at the origin (over the top-left finder) or ignored.
- On the machine used for this review the process default culture is `fa-IR` with `/` as decimal separator; the same defect reproduces in the raster-logo path (`width="196/875"`).

**Fix:** format every number with invariant culture. `SvgVal` already exists — use it consistently, or pass the culture explicitly:

```csharp
svgFile.AppendLine(string.Format(
    CultureInfo.InvariantCulture, GraphicPosScale, SvgVal(pos), SvgVal(pos), SvgVal(scaleSize), data));
```

Add a culture theory test (see Phase 1).

---

### B05 — Body style `2` is drawn off-centre and overflows its cell

**File:** `Gufel.QrRender.Providers/Resources/GraphicData.json`, IDs `2-0000` … `2-1111`

```json
{ "GraphicSize": 60, "GraphicData": "<circle cx=\"50\" cy=\"50\" r=\"30\"/>" }
```

The cell coordinate space is `0..60`, but the circle spans **20..80** — shifted by +⅓ module right/down and overflowing into the neighbouring cells. All 16 neighbour combinations are affected.

**Reproduction (scannability matrix, plain eyes, no logo, 4-module quiet zone):**

```
body  0: OK   ...   body  1: OK
body  2: FAIL NOT DECODED
body  3..21: OK
```

Template **15 (“Dot”) uses Body 2**, so it is unscannable because of this data bug (not the logo).

**Fix:** `<circle cx="30" cy="30" r="30"/>` (full-cell dot) or `r="25"` for a visually separated dot. Regenerate template 15 previews. Add a per-body-style decode test so this cannot regress.

---

### B06 — Default 25 % logo breaks scanning

**File:** `SvgQrCode.cs:104`

```csharp
var logoWidth = ((double)boxCount / 4) * pixelsPerModule; // 25 % of the QR width
```

**Reproduction (template 6, logo width sweep, ECC M and H):**

| Logo width | Result |
|---|---|
| **25 % (current)** | **NOT DECODED** |
| 20 % | decoded OK |
| 16.7 % | decoded OK |
| 14.3 % | decoded OK |
| ≤ 12.5 % | decoded OK |

Templates **6 (YouTube)** and **15 (Dot)** fail; templates 3/5/7/8/19 pass at 25 %. A dense, opaque logo like YouTube's tips the decoder over the limit.

**Fix:**

- Default `logoWidth` to **18–20 %** of the QR width.
- Draw an optional white padding plate behind the logo (e.g. 1 module) to separate it from the data modules.
- Document that `ECCLevel.H` is strongly recommended with a logo, and validate/warn when `ECCLevel.M` is combined with a logo.
- Add the logo-size regression test.

---

### B07 — Expired commercial licences are accepted

**File:** `License/LicenseManager.cs:32-55`

```csharp
_isValid = EcdSignKey.VerifyData(content, signature, PublicKey);
if (!_isValid) throw new InvalidLicenseException();
_expireDateTime = DateTimeOffset.FromUnixTimeMilliseconds(...);
_isValid = _expireDateTime >= DateTimeOffset.UtcNow;   // may be false
...
public static void SetLicense(...)
{
    ...
    Validate(license);
    _isValid = true;   // ← unconditionally overwrites the expiry result
}
```

Additionally, `Validate()` (line 14) only returns `if (_isValid)` — it never re-checks `_expireDateTime`, so even a correctly loaded licence stays valid forever.

**Fix:**

```csharp
private static DateTimeOffset? _expiresAt;

public static void Validate()
{
    if (!_isValid) throw new InvalidLicenseException();
    if (_expiresAt is { } exp && exp < DateTimeOffset.UtcNow)
        throw new InvalidLicenseException("Licence expired");
}
```

- Keep the validity flag private and never set it to `true` when `Validate` failed.
- Expose `IsLicensed`, `ExpiresAt`, `LicenseType`.
- Make the state `volatile`/lock-protected.
- Remove `Console.WriteLine` (line 45) or route it through an injectable callback/logger.
- Add a test with an expired, a valid and a tampered licence.

---

## 3. P1 — High priority

### B08 — O(n) graphic lookup per dark module

**File:** `Storage/StaticResourceRepository.cs:22-31`

```csharp
var result = _graphics?.FirstOrDefault(x =>
    x.GraphicID == id && x.GraphicTypeCode == (byte)graphicType);
```

Called once per dark module (`CreatePixel`, `SvgQrCode.cs:141`). A v40 QR has **13,668** dark modules; the embedded table has **369** entries → up to ~5 M comparisons per render. Measured 28–47 ms/render.

**Fix:** build lookup dictionaries once in the constructor:

```csharp
private readonly IReadOnlyDictionary<(string, byte), GraphicDataItem> _graphicLookup =
    _graphics.ToDictionary(x => (x.GraphicID, x.GraphicTypeCode));

private readonly IReadOnlyDictionary<int, TemplateDataItem> _templateLookup =
    _templates.ToDictionary(x => x.Code);
```

(and the same for templates/logos, see B09).

### B09 — Template and logo reloaded on every render

`GetTemplate` → `TemplateAsOption` → `logoStorage.Load(template.Logo)` runs **per call**. `LogoLoader.ImageLoad` decodes, re-encodes and base64-encodes the raster logo every time; `SvgLoad` re-parses the SVG DOM every time.

**Fix:** cache `QrLogo` by name (`ConcurrentDictionary<string, QrLogo>`) and/or cache the template→`QrRenderOption` mapping. Templates are immutable records, so caching is safe.

### B10 — XXE / entity-expansion DoS in SVG logo parsing

**File:** `Storage/LogoLoader.cs:55-56`

```csharp
var doc = new XmlDocument();
doc.LoadXml(svgContent);
```

`XmlDocument` accepts DTDs. A probe document with `<!DOCTYPE svg [<!ENTITY x "boom">]>` loads successfully. External entities are not resolved by default on .NET Core, but internal entity expansion (billion laughs) is possible and the input can come from a user-provided `ILogoRepository`.

**Fix:**

```csharp
var settings = new XmlReaderSettings
{
    DtdProcessing = DtdProcessing.Prohibit,
    XmlResolver = null,
    MaxCharactersFromEntities = 0,
    MaxCharactersInDocument = 1_000_000
};
using var reader = XmlReader.Create(new StringReader(svgContent), settings);
var doc = new XmlDocument { XmlResolver = null };
doc.Load(reader);
```

Also strip `<script>`, `<foreignObject>` and `on*` attributes if logos can be untrusted and the SVG is served inline (SVG script injection).

### B11 — `viewBox` parsing rejects valid SVGs / offsets the logo

**File:** `Storage/LogoLoader.cs:62-80`

Measured behaviour:

| Input | Result |
|---|---|
| `viewBox="0,0,24,24"` (valid SVG) | `ArgumentException` — split on `' '` only |
| `width="100%"` | `FormatException` |
| `viewBox="10 10 24 24"` | accepted, but `min-x/min-y` is ignored → logo offset by 10 units |
| `<svg>` without dimensions | `ArgumentException` (good), but the message is generic |

Also `Data = doc.DocumentElement.InnerXml` **drops the root element and all its namespace declarations** (e.g. `xmlns:xlink` from `facebook.svg`, `instagram.svg`, `like.svg`, `linkedin.svg`) and any root `transform`.

**Fix:** parse numbers with `CultureInfo.InvariantCulture`, accept comma/space separators, support CSS units (`px`, `pt`, `mm`, `cm`, `in`, `%` with a fallback), subtract `min-x/min-y` via a wrapping `translate`, and re-add required namespace declarations to the emitted fragment.

### B12 — `StaticLogoRepository` can return `null` and always claims `IsSvg`

**File:** `Storage/StaticLogoRepository.cs:7-10`

```csharp
var content = (byte[])Properties.Resources.ResourceManager.GetObject(name.Replace(".", ""))!;
return (content, true);
```

- Unknown name → `null` → later `Encoding.UTF8.GetString(null)` → `ArgumentNullException` with no context.
- `.Replace(".", "")` mangles names (`my.logo.svg` → `mylogosvg`).
- Everything is reported as SVG; a raster resource would be parsed as XML.

**Fix:** throw `KeyNotFoundException($"Logo '{name}' was not found in the embedded resources.")`; derive `IsSvg` from the file extension or an explicit registry; normalize names with `Path.GetFileNameWithoutExtension(name).Replace(".", "") + "svg"`.

### B13 — Custom templates without `QuietZonePixel` get no quiet zone

**File:** `Storage/StaticResourceRepository.cs:72-73`

```csharp
public int QuietZonePixel { get; init; }      // non-nullable, default 0
...
if (template.QuietZonePixel >= 0)             // always true
    result.QuietZone = template.QuietZonePixel;
```

All bundled templates set `60`, so the bug is invisible there — but any custom template that omits `QuietZonePixel` gets `QuietZone = 0`, which the scannability probe confirmed is **not decodable**.

**Fix:** make it `int?` and use `if (template.QuietZonePixel is > 0)`, or resolve the quiet zone from modules (4 × module size) in `QrRenderOption`.

### B14 — Known vulnerable packages

`dotnet list package --vulnerable --include-transitive` reports multiple high/moderate advisories:

- `SixLabors.ImageSharp 3.1.11` — high + moderate (e.g. GHSA-j3p4-wp97-rph4, GHSA-j9gm-c75j-xc9q, GHSA-jjfr-hcj7-qf5w, GHSA-v76p-62qx-wwq2, GHSA-gwg2-r3hj-4w44, GHSA-wmxv-xphr-5c9g).
- `Magick.NET-Q8-AnyCPU 14.9.0` — many low/moderate/high advisories.

**Fix (low-risk same-major updates):**

| Package | Current | Update to |
|---|---|---|
| SixLabors.ImageSharp | 3.1.11 | **3.1.12** (or 4.x after compatibility testing) |
| Magick.NET-Q8-AnyCPU | 14.9.0 | **14.17.2** (or 15.x after testing) |
| Svg.Skia | 3.2.1 | **3.7.0** |
| SkiaSharp | 3.119.1 | **3.119.4** |
| QRCoder | 1.7.0 | **1.9.0** |
| CliWrap | 3.9.0 | **3.12.0** |

Re-run `dotnet list package --vulnerable --include-transitive` and the scannability matrix after the bump.

### B15 — Core package forces ~100 MB of native dependencies

`Gufel.QrRender` is a single package that references `Magick.NET-Q8-AnyCPU`, `SixLabors.ImageSharp`, `SkiaSharp` and `Svg.Skia`. Consumers who only need SVG strings still download all native runtimes, and each library has its own licence.

**Fix:** split the package:

```
Gufel.QrRender                 (core: SVG renderer, models, storage)      → no native deps
Gufel.QrRender.Export.Skia     (SkiaSharp + Svg.Skia)
Gufel.QrRender.Export.Magick   (Magick.NET)
Gufel.QrRender.Export.Inkscape (CliWrap)
```

This is the single biggest adoption and maintenance improvement.

### B16 — `System.Drawing.Common` contradicts the cross-platform claim

`Models.csproj` references `System.Drawing.Common 9.0.10`, and `ColorExtenstion.FromHtml` uses `ColorTranslator.FromHtml`, which lives in a **Windows-only-contract** assembly. `Color`/`SizeF` live in `System.Drawing.Primitives` (shared framework) and are fine.

**Evidence of unused dependencies:**

- `Gufel.QrRender.Models` does **not** use `QRCoder` at all (grep found no references) — remove the package.
- `Gufel.QrRender.Providers` does **not** use `Microsoft.Extensions.Configuration.Abstractions` — remove it.

**Fix:** replace `ColorTranslator.FromHtml` with a small parser:

```csharp
public static Color FromHtml(this string value)
{
    var hex = value.Trim().TrimStart('#');
    return hex.Length switch
    {
        3 => Color.FromArgb(255, Convert.ToInt32($"{hex[0]}{hex[0]}", 16), ...),
        6 => Color.FromArgb(255, Convert.ToInt32(hex[..2], 16), ...),
        8 => Color.FromArgb(Convert.ToInt32(hex[..2], 16), ...),
        _ => throw new FormatException($"Invalid HTML colour '{value}'.")
    };
}
```

Then drop `System.Drawing.Common` and `QRCoder` from Models; `Gufel.QrRender.Models` becomes dependency-free.

### B17 — Sample Web API always fails on PNG/PDF

**File:** `Gufel.QrRender.Api/Controllers/QrCodeController.cs:90`

```csharp
var dir = new DirectoryInfo("wwwroot/_temp");
var svgPath = Path.Combine(dir.FullName, $"{svgFileName}.svg");
await File.WriteAllTextAsync(svgPath, svgContent, ...);   // ← DirectoryNotFoundException
```

`wwwroot` does not exist in the repository (only `<Folder Include="wwwroot\_temp\" />` in the csproj), and `.gitignore` ignores `**/_temp/`, so it can never be committed.

**Fix:** create the directory in `Program.cs`:

```csharp
Directory.CreateDirectory(Path.Combine(builder.Environment.WebRootPath ?? "wwwroot", "_temp"));
```

or use `Path.GetTempPath()` and delete files after the response.

Also see B38 for cleanup/concurrency/cancellation.

### B18 — Duplicate `grad`/`gmask` IDs

`SvgQrCode.cs:17-19` hard-codes `id="grad"` and `<mask id="gmask">`. If two generated SVGs are inlined in the same HTML document (a common way to avoid extra requests), `url(#grad)` resolves to the first gradient and masks collide.

**Fix:** suffix IDs with a per-render token (`grad-{Guid:N}`) or a hash of the options; also make `MainGraphicLayer`, `EyeFrames`, `EyeBall`, `PixelLayer` unique if they are referenced.

### B19 — `LogoSize = 0` produces `scale(Infinity)`

`CreateLogo` computes `scaleSize = logoWidth / option.Logo.LogoSize.Width` without validation. The default `QrLogo` has `LogoSize = 0×0` → `Infinity` → invalid SVG.

**Fix:** validate `LogoSize.Width > 0 && LogoSize.Height > 0` and throw `ArgumentException` from `CreateLogo`/`Validate`.

### B20 — `BoxSize <= 0` / negative `QuietZone` not validated

`QrRenderOption(0)` → `pixelsPerModule = 0`, `bestModuleSize = 0`, `boxSize = 0`, output with zero-size elements. Negative `QuietZone` shifts content outside the viewport.

**Fix:** add `QrRenderOption.Validate()` called by `GetGraphic`:

```csharp
if (BoxSize <= 0) throw new ArgumentOutOfRangeException(nameof(BoxSize));
if (QuietZone < 0) throw new ArgumentOutOfRangeException(nameof(QuietZone));
```

### B21 — Generic `Exception` for bad IDs; range validation only in the sample

`StaticResourceRepository.cs:29,38` throws `Exception("element not found GraphicID=" + id)` and `Exception("template not found " + templateId)`. The frame/ball/body ranges are validated only in `QrRenderOptionViewModel` (the sample), so library consumers get generic exceptions at render time.

**Fix:** use `KeyNotFoundException`/`ArgumentOutOfRangeException`, include the graphic type and the list of valid IDs (or a hint), and add range validation to `QrRenderOption.Validate()`.

---

## 4. P2 — Medium / polish

### B22 — Missing `viewBox`, `role`, `<title>`
`SvgQrCode.cs:56` emits only `width`/`height`. Add `viewBox="0 0 {viewWidth} {viewWidth}"`, `role="img"` and a `<title>`/`<desc>` for accessibility and for CSS scaling.

### B23 — `shape-rendering="crispEdges"` on the root
It improves square modules but makes curved eye frames/balls jagged in Skia/Inkscape. Move it to the `PixelLayer` group only.

### B24 — Colour helpers
`ColorExtenstion` (typo for `ColorExtension`), `ToHtmlRgb` drops alpha (`#80FF0000` → opaque `rgb(255, 0, 0)`), `FromHtml("")` returns transparent black, invalid input throws `ArgumentException: ... is not a valid value for Int32`. Add `TryFromHtml`, reject empty strings, and emit `rgba()` or `fill-opacity` when alpha < 255.

### B25 — Quiet zone units and defaults
`QrRenderOption.cs:9` computes `QuietZone` from the **constructor argument** (`boxSize`), not the final init-only `BoxSize`; and it is in **pixels**, not modules. `new QrRenderOption { BoxSize = 2000 }` silently keeps a 35 px quiet zone (≈ 0.5 module). Add `QuietZoneModules` (default 4) and resolve it inside `GetGraphic` after `pixelsPerModule` is known.

### B26 — Confusing gradient API
`QrColors.BackgroundType` actually controls the **body fill**, not the background; `QrEyes.HasGradient` decides whether the gradient covers the eyes. The combination `BackgroundType = Solid` + `Gradient != null` + `HasGradient = true` silently produces no gradient. Rename to `BodyFillType` / `GradientOnEyes`, add `[Obsolete]` aliases for one minor version, and validate the invariant.

### B27 — `Body = 0` magic number
`CreatePixel` treats `option.Body == 0` as "plain square". Add a public constant/enum (`BodyStyles.Plain = 0`) and document it.

### B28 — `CS8618` warnings
`QrLogo.Data`, `TemplateDataItem.*` and `GraphicDataItem.*` are non-nullable without `required` or defaults. Add `required` (with a parameterless ctor compatibility check) or `= string.Empty`.

### B29 — `SvgQrCode` lifecycle
`SvgQrCode : AbstractQRCode, IDisposable` — `IDisposable` is already inherited. The constructor does not null-check `storage`. `SetQRCodeData` transfers ownership and `Dispose` disposes the caller's `QRCodeData` (QRCoder behaviour) — document it to avoid double-dispose surprises. Add `ArgumentNullException.ThrowIfNull(storage)`.

### B30 — Repository robustness
`StaticResourceRepository` field initializers use `JsonSerializer.Deserialize(...)!`; a missing/corrupt resource becomes `TypeInitializationException`/`NullReferenceException` with no context. Wrap in try/catch and throw `InvalidOperationException("Embedded GraphicData.json/Template.json could not be deserialized", ex)`. Also validate `GradientType` is 0..2 instead of casting arbitrary bytes.

### B31 — Skia export helpers
`Export/Skia/SkiaSharpExport.cs`:

- `svg.Picture` may be `null` (confirmed compiler warning `CS8602` at lines 13 and 28) → `NullReferenceException`. Check `svg.Load(...)`, `svg.Picture is not null` and throw `InvalidOperationException` with the path.
- `SvgToPng` allocates twice (`data.ToArray()` then `File.WriteAllBytes`); use `using var stream = File.Create(pngPath); data.SaveTo(stream);`.
- PDF page size equals pixel dimensions in **points**: 2120 px → 2120 pt ≈ 29.4 in. Add `width/height/dpi` parameters (e.g. 50×50 mm) and document the default.

### B32 — Inkscape builder
`Export/Inkscape/InkscapeExportBuilder.cs:151-205`:

- Arguments are concatenated into one string with embedded quotes; `otherParam` is appended raw (`{key}={value}`) → quoting/injection risk. Prefer `WithArguments(IEnumerable<string>)`/`AddArgument` escaping.
- No `CancellationToken` overload.
- No validation that `inkscapePath` and the input file exist.
- `InkscapeExportTypes` is missing `svg` and `xaml` even though the docs list them.
- Quote `--export-filename` handling can break for paths ending in `\`.

### B33 — Raster logo size
`LogoLoader.ImageLoad` re-encodes and embeds the **full-resolution** image. A 4000×4000 PNG becomes a multi-MB base64 string in every SVG. Downscale to `max(512, target logo px)`, convert BMP/GIF to PNG/WebP, and cap input dimensions before decoding (`Image.Identify`).

### B34 — Packaging
- `GeneratePackageOnBuild=True` packs on every Debug build (slow, accidental packages). Move to a CI `pack` step.
- No `GenerateDocumentationFile` for the library → no IntelliSense.
- No `SourceLink`, `IncludeSymbols`, `SymbolPackageFormat`, `Deterministic`, `ContinuousIntegrationBuild`.
- `net9.0` only — add `net8.0` (LTS) where possible.
- No analyzers/`.editorconfig`; 340 warnings are currently ignored.

### B35 — Stale resx entries
`Properties/Resources.resx` still contains the default template resources `Name1`, `Color1`, `Bitmap1`, `Icon1` (lines 20–25). Remove them to shrink the assembly.

### B36 — README
- “20 predefined template” → **19**.
- No `dotnet add package Gufel.QrRender` installation step.
- **No `LicenseManager.SetLicense(...)`**, so the documented sample throws `InvalidLicenseException` on the first render.
- No note that `GetGraphic` disposes/takes ownership of the QR data.
- The samples list the licence call, but the main snippet does not.

### B37 — Docs/behaviour mismatch
`Asset/template.md` says `QuietZonePixel` “can calculate automatically if not set”, but B13 means it becomes 0. Typos: “tree types”, “reffer”, “garidant”. Add a note about 4-module quiet zones, logo size, and ECC H.

### B38 — Sample API files
`RenderAndReturnResult`:

- Temp files are never deleted → unbounded disk growth.
- `output-{unixMilliseconds}` can collide under concurrency.
- `File.Open(..., FileMode.Open)` returned to ASP.NET — prefer `PhysicalFile(...)` with `enableRangeProcessing` or delete-on-close.
- No `CancellationToken` passed to Inkscape/Skia/Magick.
- Long payloads throw from QRCoder → 500; return 400 with a message.
- `[Required]` on `int`/enums is a no-op; add `[Range]` for enums and payload length limits.
- Add `[Produces("image/svg+xml")]` etc. so Swagger shows the binary responses.

### B39 — Docker
The final stage installs Inkscape as `root` and never switches back to `$APP_UID` — the container runs as root. Use a dedicated non-root user (or a separate export image) and note the ~500 MB size.

### B40 — Tooling
No `.github/workflows`, tests, benchmarks, `CHANGELOG.md`, `SECURITY.md`, `CONTRIBUTING.md`, `.editorconfig`. No Dependabot/CodeQL.

---

## 5. Performance

### 5.1 Measured baseline

| Scenario | Time / render | Output |
|---|---|---|
| template 1, 25 modules (short URL) | 1.4 ms | 16 KB |
| template 2, 25 modules | 1.6 ms | 48 KB |
| template 13, 25 modules | 1.7 ms | 46 KB |
| template 2, 133 modules (1200 chars) | **47 ms** | **1.82 MB** |
| template 2, v40 / 165 modules (2500 chars) | 28 ms | **2.66 MB** |
| template 13, v40 / 165 modules | 29 ms | 2.08 MB |

For v40: **13,668 dark modules**, **7,029 horizontal runs**.

### 5.2 Hot spots

1. `StaticResourceRepository.GetGraphic` — linear scan of 369 items per dark module (B08).
2. Template + logo re-parsed/re-encoded per render (B09).
3. One full `<g><g style="fill">path</g></g>` per module: the same path is duplicated 13k times. A plain body (`Body = 0`) emits one `<rect>` per module → 951 KB for v40.
4. `string.Format` + interpolation allocates several strings per module (and is culture-dependent, B04).
5. No `StringBuilder` capacity estimate; repeated growth to multi-MB.

### 5.3 Optimisations and expected gains

| # | Change | Expected effect |
|---|---|---|
| 1 | Dictionary lookup in `StaticResourceRepository` | O(1) lookups; removes the dominant 28–47 ms cost |
| 2 | Cache `QrLogo` and template options | removes per-render decode/re-encode/XML parse |
| 3 | Plain body: merge horizontal runs into a single `<path>` | v40 951 KB → **~190 KB** (~5× smaller), one draw call |
| 4 | Styled body: `<defs><g id="…">` + `<use href="#…" transform="…"/>` | v40 2.66 MB → **~0.8 MB** (~3.5× smaller) |
| 5 | `StringBuilder(capacity: estimated)` + `AppendFormat`/`SvgVal` | fewer allocations/GC, invariant output |
| 6 | Stream overload (`WriteTo(TextWriter)`) | avoids a 2.6 MB string for large payloads |
| 7 | Cache `GetGraphic(templateId)` → `QrRenderOption` | removes JSON lookup + logo load per call |

Do not trust the estimates — implement 1–2 first and measure; then 3–4 and measure again.

### 5.4 Export observations

- Skia PNG: 2120×2120, 23 KB.
- Skia PDF: 1 KB (vector), **MediaBox 0 0 2120 2120 pt** = 29.4 in square.
- Magick PDF: 160 KB (raster), MediaBox 1590 pt (the 96 dpi → 72 pt conversion).
- A QR for print should accept a physical size (e.g. 50×50 mm) or DPI; currently the only way is to pre-scale the SVG.

---

## 6. API / design suggestions

1. **Add `QrRenderOption.Validate()`** and call it at the start of `GetGraphic` (B20, B19, B26).
2. **Return a result object** instead of `(string, int)`:
   ```csharp
   public sealed record QrRenderResult(
       string SvgContent, int Width, int Height, int BoxSize,
       int ModuleCount, double ModuleSize, int QuietZone);
   ```
   Keep the tuple overload for compatibility if needed.
3. **`TryGetGraphic` / `GetGraphics` on `IResourceRepository`** plus template enumeration (`IReadOnlyCollection<int> TemplateIds`); avoids the per-module abstraction and lets consumers build UIs.
4. **Async/cancellation** for the CLI exporters (`ExecuteAsync(CancellationToken)`) and for streaming renders.
5. **Typed styles:** `BodyStyles` constants (or an enum) for the 0–21 body styles and 0–14/0–17 frames/balls; keep `byte` for compatibility but validate ranges in `Validate()`.
6. **Unique IDs per render** (B18).
7. **A `QrRenderOption.Clone()`/builder** for reusable presets; the current mutable object makes caching/logging harder.
8. **Thread-safety contract** in XML docs (renderers are per-instance; repositories are singletons; `LicenseManager` is static).
9. **Colour validation:** warn when `Colors.Body` and `Colors.Background` have insufficient contrast (e.g. luminance difference < 40 %) or when gradient stops are too light; this is the most common real-world scannability failure after logos.
10. **Logo guidance in the API:** `LogoMaxWidthPercent` (default 18) and `LogoBackground` (optional white plate).

---

## 7. Test & performance plan

There is currently **no test project**, so every bug above regressed silently. Recommended layout:

```
tests/
  Gufel.QrRender.Tests/               xUnit + FluentAssertions + Verify
  Gufel.QrRender.ScannabilityTests/   ZXing.Net + SkiaSharp
  Gufel.QrRender.Benchmarks/          BenchmarkDotNet
  Gufel.QrRender.TestData/            payloads, logos, golden SVGs/PNGs
```

Add the projects to `Gufel.QrRender.slnx` and a `Directory.Build.props` with `Nullable`, `AnalysisLevel=latest`, and warnings-as-errors in CI only.

### Phase 0 — Baseline (half a day)

1. Fix the package vulnerabilities (B14) so the baseline is clean.
2. Record the current timings/sizes above in `benchmarks/baseline.json`.
3. Add the test projects and a smoke test that renders one template and parses the XML.

### Phase 1 — Unit and golden tests (2–3 days)

| Area | Tests |
|---|---|
| XML validity | All 19 templates + option permutations: `XDocument.Parse` succeeds; `<defs>`/`<mask>` balanced; no undeclared prefixes; `viewBox` present (after B22). |
| Culture | Render every template under `de-DE`, `fa-IR`, `fr-FR`, `ar-SA` and assert byte-identical to invariant (B04). |
| Geometry | `BoxSize ∈ {128, 200, 512, 1000, 2000}` × payloads v1/v10/v40: content extent ≤ viewport; returned box == requested; quiet zone ≥ 4 modules (B02). |
| Gradients | `BackgroundType != Solid` + `Gradient == null` → clear exception; `HasGradient` semantics; linear vs radial output (B01). |
| Repositories | Every body `1..21 × 16` resolves; frames 0..14 and balls 0..17 resolve; unknown IDs → `KeyNotFoundException`; templates 1..19 resolve; custom template without `QuietZonePixel` keeps 4 modules (B13, B21). |
| Logo loader | Comma `viewBox`, units, `min-x/min-y`, `%`, DTD/entity, oversized image, raster round-trip, `LogoSize = 0` (B10, B11, B19, B33). |
| Validation | `BoxSize <= 0`, negative quiet zone, alpha colours (B20, B24). |
| Licence | Expired/invalid/tampered licence rejected; OpenSource accepted; parallel `Validate()` safe (B07). |
| Exports | Skia PNG dimensions/DPI, PDF page size, corrupt input → typed exception, Inkscape argument snapshots (B31, B32). |

**Example — culture:**

```csharp
[Theory]
[InlineData("de-DE")]
[InlineData("fa-IR")]
[InlineData("fr-FR")]
public void Render_is_culture_invariant(string name)
{
    var invariant = Render(templateId: 3, CultureInfo.InvariantCulture);
    var other     = Render(templateId: 3, new CultureInfo(name));
    other.Should().Be(invariant);
}
```

**Example — geometry (must fail today):**

```csharp
[Fact]
public void Content_never_exceeds_viewport()
{
    foreach (var box in new[] { 128, 200, 512, 1000, 2000 })
    foreach (var payload in TestPayloads.V1ToV40)
    {
        var option = new QrRenderOption(box);
        var (svg, returnedBox) = Render(option, payload);
        var doc   = XDocument.Parse(svg);
        var width = int.Parse(doc.Root!.Attribute("width")!.Value);
        var (x, _) = ParseTranslate(doc, "MainGraphicLayer");

        (x + returnedBox).Should().BeLessThanOrEqualTo(width);
        returnedBox.Should().Be(option.BoxSize);
    }
}
```

### Phase 2 — Scannability matrix (1–2 days)

Use ZXing.Net + SkiaSharp:

```csharp
[Theory]
[MemberData(nameof(RenderCases))]
public void Qr_must_decode(byte body, int template, int boxSize, bool withLogo, QRCodeGenerator.ECCLevel ecc)
{
    var (svg, _) = Render(/* … */);
    var png      = SkiaToPng(svg);
    var result   = new BarcodeReaderGeneric
    {
        AutoRotate = true,
        Options = new DecodingOptions { TryHarder = true, PossibleFormats = [BarcodeFormat.QR_CODE] }
    }.Decode(png);

    result.Should().NotBeNull();
    result!.Text.Should().Be(TestPayloads.Url);
}
```

Matrix:

- 19 templates × {no logo, logo} × ECC {M, H} × BoxSize {512, 1024, 2048}.
- Body styles 0..21 (plain eyes, no logo, 4-module quiet zone).
- Gradient {solid, linear, radial} × `GradientOnEyes` {0, 1}.
- Quiet zone {0, 4 modules} — quiet zone 0 is expected to fail (documents the requirement).
- Payloads {short URL, 300 chars, 2500 chars}.

**Acceptance:** 100 % decode for body 0..21 at ≥ 4-module quiet zone, logos ≤ 20 %, and BoxSize ≥ 512. This single suite catches B02, B05, B06.

### Phase 3 — Performance (2 days)

```csharp
[MemoryDiagnoser]
public class RenderBenchmarks
{
    [Params(1, 2, 13)] public int Template;
    [Params(25, 57, 165)] public int Modules;   // v2, v10, v40
    [Params(true, false)] public bool WithLogo;

    [Benchmark] public string Render() => _renderer.GetGraphic(Template).SvgContent;
}
```

Also benchmark `StaticResourceRepository.GetGraphic` cold/warm and `GetGraphic(templateId)` vs `GetGraphic(option)`.

CI gates:

- **Budget (warn):** v2 ≤ 3 ms, v40 ≤ 20 ms, plain v40 SVG ≤ 250 KB.
- **Allocations:** ≤ 2× output size after the `StringBuilder`/run-path work.
- Compare against `benchmarks/baseline.json` with a 20 % regression threshold; publish the table in the README.
- Optional: `dotnet-counters`/`dotnet-trace` to confirm the lookup/GC hot spots.

### Phase 4 — CI and automation

```yaml
name: ci
on: [push, pull_request]

jobs:
  build-test:
    strategy:
      matrix:
        os: [ubuntu-latest, windows-latest, macos-latest]
    runs-on: ${{ matrix.os }}
    steps:
      - uses: actions/checkout@v4
      - uses: actions/setup-dotnet@v4
        with:
          dotnet-version: 9.0.x
      - run: dotnet restore
      - run: dotnet build -c Release --no-restore -warnaserror
      - run: dotnet test -c Release --no-build --logger trx
      - run: dotnet list package --vulnerable --include-transitive
      - run: dotnet format --verify-no-changes
```

Add:

- Dependabot for NuGet.
- A `pack` job on tags (nupkg + snupkg).
- Upload failing scannability PNGs as artifacts.
- CodeQL or `dotnet security-scan`.
- A benchmark job on `main` with `github-action-benchmark`.

---

## 8. Suggested roadmap

| Phase | Work | Outcome |
|---|---|---|
| **1 — Correctness (week 1)** | B01–B07 + culture/geometry/repository tests | Valid SVG, no clipping, all templates scannable, licence enforced |
| **2 — Safety & performance (week 2)** | B08–B14, run-path + `<use>`, unique IDs, 4-module quiet zone | ~3–5× smaller output, ~3× faster, no vulnerable dependencies |
| **3 — API & packaging (week 3)** | Split export packages, remove `System.Drawing.Common`, `Validate()`, typed exceptions, XML docs, net8.0, SourceLink | Smaller install, cross-platform, IntelliSense |
| **4 — CI & docs (week 4)** | Scannability matrix, benchmarks, CI, README/sample fixes | Regressions blocked automatically |

**Minimum viable slice if time is short:** B01, B02, B03, B04, B05, B06 + the Phase 1 test classes + the Phase 2 body/logo matrix. That turns “some templates occasionally fail” into a verifiable, tested library.

---

## 9. Appendix — Reproduction evidence

Probe projects (outside the repo):

```
%TEMP%\opencode\qrprobe          – templates, XML, culture, geometry, perf, scannability, body matrix, logo sweep
%TEMP%\opencode\cultureprobe     – invariant vs de-DE/fa-IR/fr-FR SVG diff
%TEMP%\opencode\exportprobe      – Skia/Magick PNG+PDF dimensions, output-size maths
```

Key commands:

```powershell
dotnet build Gufel.QrRender.slnx -v q --nologo
dotnet list Gufel.QrRender.Providers\Gufel.QrRender.Providers.csproj package --vulnerable --include-transitive
```

Key observations (verbatim):

```
defs open/close = 0/1; mask open/close = 0/1
XML FAIL: The 'g' start tag ... does not match the end tag of 'mask'.

fa-IR    : <g transform="translate(754/875,754/875) scale(0.50325, 0.50325)">
de-DE    : <g transform="translate(754,875,754,875) scale(0.50325, 0.50325)">

<image transform="" width="196.875" height="196.875" xlink:href="data:image/png;base64,..."/>
XML FAIL: 'xlink' is an undeclared prefix.
Skia PNG export FAIL: XmlException 'xlink' is an undeclared prefix.

BoxSize=2000 v40: viewWidth=2280 quiet=140 contentEnd=2285 returnedBox=2145 CLIPPED by 5
v40 -> NOT DECODED (2280x2280)

body 2 plain eyes, no logo: NOT DECODED (2280x2280)
body 3 plain eyes, no logo: decoded OK
body 0..21: OK except body 2

logo width ~25.0% of box: NOT DECODED
logo width ~20.0% of box: decoded OK

template  1 modules= 25:  1.42 ms/render,   16,945 bytes
template  2 modules=133: 47.29 ms/render, 1,818,415 bytes
template  2 modules=165: 27.78 ms/render, 2,659,681 bytes
v40: dark=13,668 runs=7,029

skia.png: 2120x2120 (23 KB)
skia.pdf: 1 KB, MediaBox=0 0 2120 2120
magick.pdf: 160 KB, MediaBox=0 0 1590 1590
```

> Note: the timing numbers are single-process measurements on a developer machine, not a controlled BenchmarkDotNet run. They are indicative; use Phase 3 for authoritative numbers.

---

*End of review.*
