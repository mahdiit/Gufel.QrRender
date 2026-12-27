# Template decoding and visual regression tests

Issue [#40](https://github.com/mahdiit/Gufel.QrRender/issues/40) tracks the repeatable template regression suite in
`tests/Gufel.QrRender.Tests/TemplateRegression`. The suite discovers the built-in templates from
`StaticResourceRepository` instead of hardcoding template definitions.

## Decode matrix

The decode tests render every catalog template at error correction level M for three deterministic payloads and two
QR box sizes:

| Payload case | Payload |
|---|---|
| `greeting` | `Hello, World!` |
| `url` | `https://github.com/mahdiit` |
| `dense` | 120 repeated `a` characters |

The templates' configured quiet zones are preserved and `BoxSize` is set to `200` and `560` pixels. The 29 built-in
templates therefore produce `29 × 3 × 2 = 174` decode cases. Each case is rendered to SVG, converted to PNG in memory
with `SkiaSharpExport.SvgToPng(Stream, Stream)`, and decoded with ZXing using the exact original payload as the
expected text.

A case failure reports the template ID and name, payload case, requested box size, rendered image dimensions, exporter,
and decoded text.

## Visual baselines

All 29 built-in templates also have reviewed PNG baselines in
`tests/Gufel.QrRender.Tests/TemplateRegression/baselines`. The baselines use the `url` payload at ECC M and
`BoxSize = 560` with the template's quiet zone, rendered through the same `SkiaSharp` in-memory exporter. They cover
corner frame and center geometry, linear and radial gradients, gradient-on-eyes templates, and logo templates.

`template-regression/visual-baselines.json` records each baseline's file name, dimensions, SHA-256 hash, payload,
box size, exporter, logo flag, background type, gradient-on-eyes flag, frame, ball, and body IDs. Visual comparisons
require equal image dimensions and allow at most 0.1% of pixels to differ beyond a per-channel tolerance of 3 to absorb
minor rasterization differences between platforms. This is strict enough to catch corner, gradient, and logo changes
while remaining stable across runners.

The baseline tests never update committed images during a normal run. A mismatch or stale baseline hash fails the
test and saves inspection artifacts.

## Single command for local and CI runs

Run the decode matrix and visual regression suite together with:

```sh
dotnet test --project tests/Gufel.QrRender.Tests/Gufel.QrRender.Tests.csproj -c Release --filter-trait "Category=TemplateRegression"
```

CI runs the same tests through its standard `dotnet test --solution Gufel.QrRender.slnx -c Release --no-build` step
(and the Release workflow runs `dotnet test --solution Gufel.QrRender.slnx -c Release --no-build` as well), because
the tests are part of the solution's test project and carry the `Category=TemplateRegression` trait. The CI workflow
uploads failure artifacts from `TestResults/template-regression` on test failure.

## Failure artifacts

Artifact output defaults to `TestResults/template-regression` (ignored by git). Set
`QR_RENDER_TEMPLATE_ARTIFACTS` to write artifacts to another directory.

| Suite | Artifacts saved on failure |
|---|---|
| Decode | `decode/template-XX-name_<payloadCase>_<boxSize>px_<exporter>.png`, matching `.svg`, and `.json` metadata with template ID, payload case, dimensions, exporter, expected/decoded text, and reason |
| Visual baseline | `visual/template-XX-name_url_560px_<exporter>.png` (generated image), matching `.baseline.png`, `.diff.png` (changed pixels highlighted in red over a muted baseline), and `.json` metadata with dimensions, exporter, pixel diff statistics, and artifact paths |

A visual failure message includes the differing pixel count, ratio, maximum channel delta, mean absolute error, and the
saved artifact paths.

## Known decode failures

Existing failures are tracked explicitly in
`tests/Gufel.QrRender.Tests/TemplateRegression/known-decode-failures.json`. Each entry must reference an existing
decode case (template ID, payload case, box size, exporter), record the observed decoded text, and give a reason.
Known failures are reported as skipped tests with their metadata and reason; any unexpected failure fails the suite.
If a tracked case starts decoding correctly, the test fails until the now-stale entry is removed. Missing templates,
payload cases, or box sizes referenced by the file also fail validation.

Current tracked failures with the default ZXing reader settings:

| Template | Payload case | Box size | Image dimensions | Exporter |
|---|---|---:|---|---|
| 5 (Twitter) | `dense` | 560 | 680×680 | SkiaSharp |
| 7 (VK) | `dense` | 200 | 320×320 | SkiaSharp |
| 7 (VK) | `dense` | 560 | 680×680 | SkiaSharp |

These entries document existing behavior; fixing the underlying rendering or logo/template geometry should make the
corresponding test pass and require removing the entry in the same reviewed change.

## Updating visual baselines (review required)

Baseline updates are explicit and must be reviewed. Run:

```sh
# Bash / CI shell
QR_RENDER_UPDATE_VISUAL_BASELINES=1 dotnet test --project tests/Gufel.QrRender.Tests/Gufel.QrRender.Tests.csproj -c Release --filter-class Gufel.QrRender.Tests.TemplateRegression.TemplateVisualRegressionTests
```

```powershell
# PowerShell
$env:QR_RENDER_UPDATE_VISUAL_BASELINES = "1"
dotnet test --project tests/Gufel.QrRender.Tests/Gufel.QrRender.Tests.csproj -c Release --filter-class Gufel.QrRender.Tests.TemplateRegression.TemplateVisualRegressionTests
Remove-Item Env:QR_RENDER_UPDATE_VISUAL_BASELINES
```

Then run the normal verification command again and commit the changed PNGs and `visual-baselines.json` together.
Normal and CI runs keep verification-only behavior; they never silently rewrite baselines. The manifest stores each
PNG's SHA-256 so manual edits that bypass the update flow fail verification. `.github/CODEOWNERS` marks the baseline
images, manifest, and known-failure file for maintainer review so visual baseline updates require explicit review
before merge.
