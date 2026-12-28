# Is Gufel.QrRender worth maintaining?

> **Historical document.** Several recommendations below were carried out after this review, among them the resource
> index, reusable SVG shapes, module-based quiet zones, in-memory SkiaSharp export, the split packages and the scan
> tests. See [CHANGELOG.md](CHANGELOG.md), versions 2.0.28 to 2.2.0.

Reviewed on 13 December 2026 against the working tree including templates 20–29.

**Keep Gufel.QrRender if the app needs distinctive QR designs, reusable brand templates, or consistent print and screen exports.** For a standard QR generator, use QRCoder directly. For a browser-only designer with a few common styles, start with QR Code Styling.

The strongest reason to keep Gufel is its collection of SVG shapes and the rules that combine them. The weakest reason is file format support alone. QRCoder, which Gufel already uses to encode the data, can produce SVG, PNG and PDF on its own.

## Which library fits the product?

| Product goal | First choice | Main trade-off |
|---|---|---|
| Standard QR generation in a .NET app | [QRCoder](https://github.com/Shane32/QRCoder/wiki/advanced-usage---qr-code-renderers) | Direct renderers for all three formats. Reproducing Gufel's appearance would require a custom renderer. |
| Simple web designer or browser-only app | [QR Code Styling](https://github.com/kozakdenys/qr-code-styling) | Live previews, logos, gradients, six module styles and SVG/PNG downloads in the browser. PDF requires another step. |
| Decorative stickers and shaped outlines | [Shield QR Styler](https://github.com/shieldqr/qr-styler) | TypeScript support for browsers, Node.js and edge runtimes. Offers 22+ outer shapes, seven module styles, borders and curved text. The playground exports SVG and PNG. Check project maturity and PDF integration before adopting it. |
| Native Apple app | [dagronf/QRCode](https://github.com/dagronf/QRCode) | Swift library with custom pixels, eyes, pupils, gradients, image fills, PNG and vector SVG/PDF. A useful design reference for a .NET service. |
| Branded QR designer, batch printing or .NET rendering API | Gufel.QrRender | Preserves existing templates and independent corner styling. The team owns rendering quality, scan tests and exporter maintenance. |

These are different kinds of customization. An outer heart or shield changes the silhouette around a QR code. A module style changes the small marks that encode the data. A finder style changes the three large corner markers. Comparing shape counts alone can lead to the wrong choice.

This comparison uses the linked projects' published capabilities. No cross-library performance, reliability or operating-cost benchmark was run.

## What is worth preserving?

- **A reusable design collection.** The [template gallery](Asset/template.md) contains 29 presets. The [graphics catalog](Asset/graphics.md) covers 22 body styles including plain squares, 25 frames and 28 centers. The three corners can use different frame and center IDs.
- **Shapes that respond to neighboring modules.** [SvgQrCode.cs](Gufel.QrRender.Providers/SvgQrCode.cs) reads the modules above, left, below and right, in that order. Four bits select one of 16 entries per styled body. For example, `6-0101` selects style 6 with dark neighbors on the left and right. This lets designers create connected shapes by changing [SVG data](Gufel.QrRender.Providers/Resources/GraphicData.json).
- **Separation of design and encoding.** QRCoder generates the matrix. Gufel applies colors, linear or radial gradients, logos and geometry. The [resource interface](Gufel.QrRender.Models/Storage/IResourceStorage.cs) already provides a place to introduce a different template source.
- **One design for multiple outputs.** The [sample API](Gufel.QrRender.Api/Controllers/QrCodeController.cs) renders an SVG first, then serves it directly or converts it to PNG or PDF. This gives preview and download a shared starting point. Export fidelity still needs testing.

## Where maintenance effort goes

| Current implementation | Recommended change | Expected benefit |
|---|---|---|
| [Embedded presets](Gufel.QrRender.Providers/Resources/Template.json) and hardcoded limits in the [console](Gufel.QrRender.SampleConsoleApp/Program.cs), [API](Gufel.QrRender.Api/Controllers/QrCodeController.cs) and [option validation](Gufel.QrRender.Api/Controllers/QrRenderOptionViewModel.cs) | Let callers enumerate templates and validate IDs against the catalog. Keep built-in defaults and support versioned design packs. | Adding designs takes fewer coordinated edits. |
| [StaticResourceRepository](Gufel.QrRender.Providers/Storage/StaticResourceRepository.cs) searches a list for each styled module | Index graphics by type and ID, and templates by code. Measure dense QR codes before and after. | Less repeated lookup work during rendering. |
| Repeated SVG path markup | Prototype SVG definitions and references. Compare file size and appearance across exporters. | Smaller output when many modules reuse the same shape. |
| Fixed pixel margins and rounded module sizes | Calculate the quiet zone in modules and derive the canvas from the final rounded grid. Preserve explicit pixel overrides. | More predictable margins across payload lengths and sizes. |
| Three export backends and temporary files in the sample API | Test [SkiaSharp](Gufel.QrRender.Providers/Export/Skia/SkiaSharpExport.cs) as the default in-memory exporter. Keep Inkscape and Magick.NET optional where they improve fidelity. | Fewer deployment dependencies and less disk I/O. |
| [Provider package](Gufel.QrRender.Providers/Gufel.QrRender.Providers.csproj) combines rendering and conversion dependencies | Separate SVG rendering from optional converters and review dependency warnings before release. | SVG-only consumers can install a smaller package. |
| Manual scan checks | Commit automated decoding and visual regression tests that cover all templates. | Catch unreadable designs and export differences before shipping. |

The repository includes a [dual-license notice](License.md) and a [runtime license manager](Gufel.QrRender.Providers/License/LicenseManager.cs). Include the intended distribution model and license setup in any adoption decision.

## Evidence from the ten new templates

Templates 20–29 were rendered with three payloads at error correction level M, then checked with ZXing at 200 and 560 pixels. The payloads were a short greeting, the sample GitHub URL and 120 repeated characters.

Arcade, Glacier and Evergreen failed on the longest payload in the first run. Reducing the corner cutouts brought the final result to **60 successful decodes out of 60 checks**. The solution also built with zero errors and 11 warnings on the final run.

This was a local check of rasterized results. It did not cover the original 19 templates, printed PDFs, physical phone cameras or every exporter. The temporary verification harness is outside the tracked test suite.

## Suggested product direction

Build a small visual designer around the existing engine. A first version should let someone select a template, enter a payload, adjust colors and corner shapes, preview the result, and download SVG, PNG or PDF. Store the design as versioned JSON so users can reopen or share it.

```text
Browser editor (React or Vue)
    -> JSON design and payload
    -> ASP.NET Core API
        -> QRCoder matrix
        -> Gufel templates and SVG renderer
            -> SVG preview and download
            -> Optional PNG and PDF exporters
        -> Decode check on the rendered result
```

Use the same renderer for preview and export initially. Measure preview latency before committing to a second rendering implementation in JavaScript.

If users need more, prioritize saved brand kits, custom SVG import, decorative frames, call-to-action text, CSV or Excel batch generation and print layouts. A template marketplace can wait until users regularly create and reuse designs.

## How to decide whether to keep investing

1. Pick three representative designs, such as Classic, Tea Leaf and Arcade. Reproduce them in the simplest alternative suited to the target platform.
2. Compare implementation effort, preview latency, output size, deployment dependencies and scan success under the same payloads and dimensions. Inspect PDFs at high zoom for rasterization and missing gradients.
3. Keep Gufel in active development if customers need the custom shapes or print workflow and recreating them elsewhere requires substantial custom code. If standard presets meet the need, put Gufel into maintenance mode and use the simpler library for the app.

The next investment should be a repeatable scan test suite and a small editor prototype. Both will provide better evidence for the maintenance decision than adding more templates or rewriting the engine in another language.
