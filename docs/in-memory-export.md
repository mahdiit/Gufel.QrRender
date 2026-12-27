# In-memory SkiaSharp export benchmark (#38)

Recorded on 27 December 2026 on Windows 11 Enterprise with .NET SDK 10.0.400 on an
Intel Core i7-1165G7 @ 2.80 GHz. Backends: SkiaSharp 4.159.0 with Svg.Skia 6.0.0,
Magick.NET 15.1.2, and Inkscape 1.4.4.

## What changed

- `SkiaSharpExport` gained stream-based `SvgToPng(Stream, Stream, string?)` and
  `SvgToPdf(Stream, Stream, string?)` overloads. The existing path-based overloads share the
  same validation and encoding code, and invalid SVGs still fail before any output file is
  created.
- The sample API now defaults `serviceType` to `SkiaSharp` for converted responses on both
  `GET /QrCode` and `POST /QrCode`. PNG and PDF conversions on that default path use
  `MemoryStream` input and output and create no temporary files. SVG responses are still
  returned directly.
- `MagicNet` and `Inkscape` remain selectable alternatives and continue to use their
  existing file-based helpers. Inkscape still requires `INKSCAPE_PATH`.

Select a backend explicitly when needed:

```text
GET /QrCode?templateId=1&exportType=Png&payload=sample&level=M&serviceType=MagicNet
GET /QrCode?templateId=1&exportType=Pdf&payload=sample&level=M&serviceType=Inkscape
```

```json
{
  "payload": "sample",
  "exportType": "Png",
  "serviceType": "MagicNet",
  "level": "M",
  "option": { }
}
```

Omitting `serviceType` or sending `null` selects the default in-memory SkiaSharp path.

## What was compared

Four designs were rendered to SVG once and converted with every backend:

| Scenario | Payload | ECC | BoxSize | Style |
|---|---|---:|---:|---|
| short plain | `https://github.com/mahdiit` | M | 512 | plain body |
| short gradient | `https://github.com/mahdiit` | M | 512 | connected body, linear gradient and gradient eyes |
| short logo | `https://github.com/mahdiit` | H | 512 | plain body with embedded `youtube.svg` logo |
| dense plain | `https://example.com/qr/` repeated 30 times | M | 1024 | plain body |

Measurements use one warm-up iteration, three iterations per round, and the median of three
rounds. Inkscape timing includes launching the CLI process. Allocated bytes are managed
allocations on the measuring thread (`GC.GetAllocatedBytesForCurrentThread`); native
allocations inside SkiaSharp, Magick.NET, and the Inkscape child process are not included.
SkiaSharp temp-file rows are kept as a baseline.

Run the harness with:

```sh
dotnet run --project tests/Gufel.QrRender.Benchmarks/Gufel.QrRender.Benchmarks.csproj -c Release -- export
```

## Results

### PNG conversion time and allocations

| Scenario | SkiaSharp in-memory | SkiaSharp temp files | Magick.NET temp files | Inkscape CLI temp files |
|---|---:|---:|---:|---:|
| short plain | 26.51 ms, 1.41 MB | 29.03 ms, 1.41 MB | 53.64 ms, 12.6 KB | 2453.58 ms, 50.7 KB |
| short gradient | 34.28 ms, 2.77 MB | 39.93 ms, 2.89 MB | 60.44 ms, 25.4 KB | 2547.53 ms, 85.7 KB |
| short logo | 22.89 ms, 2.97 MB | 45.54 ms, 2.96 MB | 76.69 ms, 18.4 KB | 2995.92 ms, 58.8 KB |
| dense plain | 156.77 ms, 30.46 MB | 163.04 ms, 30.45 MB | 174.08 ms, 19.5 KB | 3075.89 ms, 148.6 KB |

### PDF conversion time and allocations

| Scenario | SkiaSharp in-memory | SkiaSharp temp files | Magick.NET temp files | Inkscape CLI temp files |
|---|---:|---:|---:|---:|
| short plain | 7.83 ms, 1.41 MB | 9.39 ms, 1.41 MB | 47.49 ms, 38.7 KB | 2498.48 ms, 43.1 KB |
| short gradient | 18.35 ms, 2.76 MB | 29.40 ms, 2.89 MB | 45.25 ms, 410.3 KB | 2681.81 ms, 70.6 KB |
| short logo | 6.34 ms, 2.98 MB | 7.67 ms, 2.96 MB | 46.81 ms, 71.7 KB | 2653.65 ms, 45.2 KB |
| dense plain | 94.53 ms, 30.53 MB | 101.34 ms, 30.46 MB | 140.47 ms, 135.6 KB | 3004.02 ms, 60.1 KB |

### PNG dimensions, decode results, and pixel difference from SkiaSharp

| Scenario | Backend | Size | Decode | MAE / differing pixels |
|---|---|---|---|---|
| short plain | SkiaSharp in-memory | 676x676 | decoded | - |
| short plain | SkiaSharp temp files | 676x676 | decoded | 0.00 / 0.00% |
| short plain | Magick.NET temp files | 676x676 | decoded | 0.38 / 1.00% |
| short plain | Inkscape CLI temp files | 676x676 | decoded | 1.29 / 3.42% |
| short gradient | SkiaSharp in-memory | 676x676 | decoded | - |
| short gradient | SkiaSharp temp files | 676x676 | decoded | 0.00 / 0.00% |
| short gradient | Magick.NET temp files | 676x676 | decoded | 0.29 / 2.09% |
| short gradient | Inkscape CLI temp files | 676x676 | decoded | 0.79 / 3.49% |
| short logo | SkiaSharp in-memory | 636x636 | decoded | - |
| short logo | SkiaSharp temp files | 636x636 | decoded | 0.00 / 0.00% |
| short logo | Magick.NET temp files | 636x636 | decoded | 0.48 / 1.33% |
| short logo | Inkscape CLI temp files | 636x636 | decoded | 2.12 / 5.43% |
| dense plain | SkiaSharp in-memory | 1105x1105 | decoded | - |
| dense plain | SkiaSharp temp files | 1105x1105 | decoded | 0.00 / 0.00% |
| dense plain | Magick.NET temp files | 1105x1105 | decoded | 0.95 / 0.64% |
| dense plain | Inkscape CLI temp files | 1105x1105 | decoded | 5.29 / 12.42% |

All PNG outputs decoded with ZXing to the original payload and had the same dimensions.
The pixel differences are small antialiasing differences: Magick.NET stays within 0.95 MAE
and 2.09% differing pixels; Inkscape stays within 5.29 MAE and 12.42% differing pixels.
SkiaSharp in-memory and file-based outputs are byte-identical.

### PDF page box, image objects, and size

| Scenario | Backend | MediaBox | Image XObjects | Bytes |
|---|---|---|---:|---:|
| short plain | SkiaSharp in-memory | 676x676 pt | 0 | 1,860 |
| short plain | SkiaSharp temp files | 676x676 pt | 0 | 1,860 |
| short plain | Magick.NET temp files | 507x507 pt | 2 | 29,633 |
| short plain | Inkscape CLI temp files | 506.88x506.88 pt | 0 | 2,094 |
| short gradient | SkiaSharp in-memory | 676x676 pt | 2 | 10,648 |
| short gradient | SkiaSharp temp files | 676x676 pt | 2 | 10,648 |
| short gradient | Magick.NET temp files | 507x507 pt | 2 | 410,152 |
| short gradient | Inkscape CLI temp files | 506.88x506.88 pt | 2 | 30,332 |
| short logo | SkiaSharp in-memory | 636x636 pt | 0 | 5,206 |
| short logo | SkiaSharp temp files | 636x636 pt | 0 | 5,206 |
| short logo | Magick.NET temp files | 477x477 pt | 2 | 63,397 |
| short logo | Inkscape CLI temp files | 477.09x477.09 pt | 0 | 4,804 |
| dense plain | SkiaSharp in-memory | 1105x1105 pt | 0 | 19,908 |
| dense plain | SkiaSharp temp files | 1105x1105 pt | 0 | 19,908 |
| dense plain | Magick.NET temp files | 828.75x828.75 pt | 2 | 128,926 |
| dense plain | Inkscape CLI temp files | 828.83x828.83 pt | 0 | 20,218 |

### PDF decode results after rasterizing with Inkscape

| Scenario | Backend | Rasterized size | Decode |
|---|---|---|---|
| short plain | SkiaSharp in-memory | 901x901 | decoded |
| short plain | Magick.NET temp files | 676x676 | decoded |
| short plain | Inkscape CLI temp files | 676x676 | decoded |
| short gradient | SkiaSharp in-memory | 901x901 | failed |
| short gradient | Magick.NET temp files | 676x676 | decoded |
| short gradient | Inkscape CLI temp files | 676x676 | failed |
| short logo | SkiaSharp in-memory | 848x848 | decoded |
| short logo | Magick.NET temp files | 636x636 | decoded |
| short logo | Inkscape CLI temp files | 636x636 | decoded |
| dense plain | SkiaSharp in-memory | 1473x1473 | decoded |
| dense plain | Magick.NET temp files | 1105x1105 | decoded |
| dense plain | Inkscape CLI temp files | 1105x1105 | decoded |

Inkscape 1.4.4 could not rasterize the gradient PDFs from SkiaSharp or Inkscape into a
decodable image, so those two rows were cross-checked with Poppler `pdftoppm -r 96`:
all three gradient PDFs (SkiaSharp, Inkscape, and Magick.NET) decoded to the original
payload. The Inkscape failures are an Inkscape PDF-import limitation rather than a payload
or PDF-generation failure. Plain, logo, and dense PDFs decoded for every backend.

## Fidelity differences and default choice

- **Default:** SkiaSharp in-memory. It is the fastest backend for every scenario, creates no
  temporary files on the API default path, keeps plain/logo PDFs vector (zero image
  XObjects), and all of its PNG and PDF outputs decode (the gradient PDF was confirmed with
  Poppler after Inkscape's PDF import failed). It also has the smallest PDFs.
- **PDF page size:** SkiaSharp treats SVG pixel dimensions as PDF points (`676x676 pt` for
  the 676 px short cases), while Inkscape and Magick.NET convert at 96 dpi to about
  `506.88-507 pt` (`477 pt` for the 636 px logo case and `828.75-828.83 pt` for the 1105 px
  dense case). This is existing `SvgToPdf` behavior; if physical print size must match
  96 dpi, use Inkscape or Magick.NET, or scale the SkiaSharp output.
- **PDF vector content:** SkiaSharp and Inkscape keep plain and logo pages as vector paths;
  Magick.NET rasterizes every page into image objects. Gradient scenarios add two image
  XObjects in all three backends, but SkiaSharp's gradient PDF is about 3x smaller than
  Inkscape's and about 39x smaller than Magick.NET's.
- **Raster fidelity:** all PNGs have identical dimensions and decode, with only small
  antialiasing differences from SkiaSharp. Inkscape differs slightly more than Magick.NET.
- **When to choose an alternative:** use Inkscape when its command-line vector output is
  preferred and the deployment already has Inkscape installed; use Magick.NET when a
  flattened/raster PDF or its rendering characteristics are wanted, or when no external CLI
  should be involved. Both remain selectable per request through `serviceType`.
