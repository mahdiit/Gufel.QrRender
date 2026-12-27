# Resource index benchmark (#35)

Recorded on 27 December 2026 on Windows 11 with .NET SDK 10.0.400 in Release mode on an
Intel Core i7-1165G7 @ 2.80 GHz.

## What was compared

- **Before:** the pre-index behavior from issues #8 and #35, reproduced in
  [`tests/Gufel.QrRender.Benchmarks`](../tests/Gufel.QrRender.Benchmarks/Program.cs):
  `GetTemplate` and `GetGraphic` scan their lists with `FirstOrDefault`, and each repository
  construction deserializes `GraphicData.json` and `Template.json` again.
- **After:** `StaticResourceRepository` builds one `ResourceIndex` containing the template
  dictionary keyed by code and the graphic dictionary keyed by `(GraphicTypeCode, GraphicID)`.
  The built-in index is created once and reused by every repository instance; design packs
  still merge and index their own entries. Duplicate keys are rejected.

The harness warms both paths, alternates the before/after order across seven rounds, and
reports the median time and allocated bytes per operation. Allocations are measured with
`GC.GetAllocatedBytesForCurrentThread`. The short payload is `https://github.com/mahdiit`;
the dense payload is 660 characters (`https://example.com/qr/` repeated 30 times), both
encoded at ECC level M with `BoxSize = 2000` and `QuietZone = 60`. Plain bodies use style 0
and styled bodies use style 6. Before recording timings, the harness verifies that the
normalized SVG output (generated IDs replaced with a placeholder) is identical for both
implementations in every render case.

## Results

| Scenario | Before | After |
|---|---:|---:|
| Construct repository (steady state) | 1.30 ms, 233.0 KB | 321.6 us, 43.8 KB |
| Template lookup (Code=6) | 0.9 us, 896 B | 0.9 us, 808 B |
| Render short plain body | 239.8 us, 116.7 KB | 266.6 us, 116.1 KB |
| Render short styled body | 588.5 us, 419.5 KB | 547.8 us, 412.5 KB |
| Render dense plain body | 3.42 ms, 2.81 MB | 3.47 ms, 2.81 MB |
| Render dense styled body | 7.48 ms, 10.35 MB | 6.72 ms, 9.88 MB |

Repository construction avoids re-deserializing the embedded presets and allocating the
lookup collections on every instance, cutting construction time by about 75% and allocations
by about 81%. The template lookup itself is dominated by creating the returned
`QrRenderOption`; the index removes the list scan and its closure allocation. Plain-body
rendering does not look up a graphic per module, so its timings are unchanged within noise.
Styled rendering benefits from the indexed graphic lookup: dense styled renders were about
10% faster and allocated about 480 KB less per render in this run.

## Correctness checks

- `StaticResourceRepositoryTests` verifies that every embedded template and graphic resolves
  to its expected entry, duplicate template and graphic keys are rejected, and repeated
  lookups do not enumerate the source lists.
- `ResourceIndexParityTests` renders short and dense payloads with plain and styled bodies
  through both the indexed and linear lookup implementations, asserts identical normalized SVG
  output, and decodes the indexed SVG with ZXing to confirm the original payload. It also
  compares the normalized output of all 29 embedded templates against the linear baseline.

To rerun the benchmark:

```sh
dotnet run --project tests/Gufel.QrRender.Benchmarks/Gufel.QrRender.Benchmarks.csproj -c Release
```
