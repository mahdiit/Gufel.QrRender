# Reusable SVG shapes benchmark (#36)

Recorded on 27 December 2026 on Windows 11 Enterprise with .NET SDK 10.0.400 in Release mode on an
Intel Core i7-1165G7 @ 2.80 GHz.

## What was compared

- **Before:** `SvgQrCode` emitted the complete graphic fragment for every dark styled module. Each
  instance repeated the graphic path data and its transform wrapper, so dense codes and styles with
  long path data repeated the same 16 neighbor variants hundreds of times.
- **After:** for styled bodies (`Body != 0`), each distinct body graphic used by the render is defined
  once in a root `<defs>` block as `<g id="qrbody-{renderId}-{body}-{neighborBits}">` and placed with
  `<use xlink:href="#..." transform="translate(x,y) scale(s, s)" />`. The definition keeps any
  `TopLeft` transform, the per-render ID keeps inline SVGs disjoint as required by #16, and `fill` /
  `fill-opacity` move to the `PixelLayer` group so colors and alpha are inherited exactly as before.
  Styled body graphics are also cached per render instead of being looked up from the repository for
  every module.
- Plain bodies (`Body == 0`) intentionally stay inline. Sharing a `<rect>` definition made short
  plain SVGs larger (16,590 to 20,162 bytes, +21.5%) and slowed SkiaSharp rasterization of dense
  plain SVGs (104.6 ms to 254.8 ms, +144%) because every `<use>` re-clones the referenced element
  during parsing; the 12% dense byte reduction did not justify that regression.

The short payload is `https://github.com/mahdiit`; the dense payload is 690 characters
(`https://example.com/qr/` repeated 30 times), both encoded at ECC level M with `BoxSize = 2000`
and `QuietZone = 60`. "Connected" uses body style 6. Gradient cases use body style 6 with a linear
gradient and gradient on the eyes.

The harness warms both paths, alternates the before/after order across rounds, and reports the
median time and allocated bytes per operation. SVG generation measures `GetGraphic`; SkiaSharp
rasterization measures parsing the SVG string and drawing it to a 2000×2000 bitmap with `Svg.Skia`.

To rerun the benchmark:

```sh
dotnet run --project tests/Gufel.QrRender.Benchmarks/Gufel.QrRender.Benchmarks.csproj -c Release -- svg-shapes
```

## Results

| Scenario | Inline bytes | Reusable bytes | Reduction |
|---|---:|---:|---:|
| short plain | 16,590 | 16,590 | 0.0% |
| short connected | 43,004 | 29,424 | 31.6% |
| short gradient | 44,748 | 29,896 | 33.2% |
| dense plain | 668,431 | 668,431 | 0.0% |
| dense connected | 1,276,689 | 923,139 | 27.7% |
| dense gradient | 1,308,001 | 923,611 | 29.4% |

| Generation time | Inline | Reusable |
|---|---:|---:|
| Generate short plain | 224.2 us, 116.1 KB | 226.7 us, 116.1 KB |
| Generate short connected | 585.7 us, 412.4 KB | 452.9 us, 366.1 KB |
| Generate short gradient | 310.7 us, 390.7 KB | 251.0 us, 349.3 KB |
| Generate dense plain | 3.42 ms, 2.81 MB | 3.56 ms, 2.81 MB |
| Generate dense connected | 6.35 ms, 9.88 MB | 4.85 ms, 9.57 MB |
| Generate dense gradient | 6.99 ms, 10.22 MB | 5.47 ms, 9.58 MB |

| SkiaSharp rasterization | Inline | Reusable |
|---|---:|---:|
| Rasterize short plain | 10.78 ms, 1.42 MB | 10.57 ms, 1.42 MB |
| Rasterize short connected | 32.02 ms, 3.55 MB | 29.18 ms, 2.66 MB |
| Rasterize short gradient | 84.18 ms, 3.89 MB | 85.79 ms, 2.74 MB |
| Rasterize dense plain | 106.42 ms, 30.31 MB | 111.45 ms, 30.30 MB |
| Rasterize dense connected | 321.52 ms, 81.49 MB | 215.05 ms, 57.49 MB |
| Rasterize dense gradient | 422.62 ms, 88.68 MB | 281.69 ms, 58.93 MB |

Styled output shrinks by 27.7–33.2%, generation is about 19–24% faster, and SkiaSharp rasterization
of dense styled codes is about 33% faster with roughly 25–34% fewer allocations. Short connected
rasterization improves by about 9%; short gradient rasterization is unchanged within run-to-run
noise. Plain scenarios stay identical because they keep the inline path.

## Exporter and viewer checks

All six short/dense × plain/connected/gradient combinations were rendered from both the inline
baseline and the reusable output:

- **SkiaSharp / Svg.Skia:** old and new SVGs produce identical `BGRA8888` pixels in
  `ReusableShapeTests`, and `SkiaSharpExport.SvgToPng` exports valid PNGs.
- **Magick.NET 15.1.2:** `MagickNetExport.SvgToPng` produces PNGs with identical dimensions and
  identical RGBA pixels for every pair.
- **Inkscape 1.2.2:** exporting every SVG with `inkscape --export-type=png` produced byte-identical
  PNG files (SHA-256) for each inline/reusable pair at 2120×2120, and ZXing decoded every PNG to the
  original payload.
- **SVG viewer (Microsoft Edge headless / Chromium):** screenshots of the SVG files loaded in an
  HTML page at 600×600 were byte-identical for every inline/reusable pair.

No exporter incompatibilities were observed. `xlink:href` with `xmlns:xlink` declared on the SVG
root is used instead of SVG 2 `href` for compatibility with SVG 1.1 consumers. Definitions live in a
root-level `<defs>` alongside the existing gradient/mask `<defs>`, and IDs include the per-render
`renderId` so multiple inline SVGs remain disjoint. Gradient masks keep working because the mask
still contains the white `PixelLayer` shapes, now inherited from the layer's `fill`.

## Correctness checks

- `ReusableShapeTests` verifies that styled definitions are emitted once per used neighbor variant,
  every `<use>` references a local scoped ID, two renders have disjoint IDs and local references,
  and fill/opacity are inherited from the layer. It also asserts identical SkiaSharp and Magick.NET
  pixels, successful decoding through ZXing for all design combinations, PNG export, and that plain
  bodies keep inline rects.
- The complete test suite (268 tests) passes in Release.

## Decision

The savings justify adopting `<defs>`/`<use>` for styled bodies, and the default `SvgQrCode` path now
uses it (`UseReusableShapeDefinitions = true`). Plain bodies remain inline because reuse regressed
their size or rasterization time. The internal toggle is retained so benchmarks and parity tests can
reproduce the inline baseline.
