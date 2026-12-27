using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Gufel.QrRender.Models;
using Gufel.QrRender.Models.Storage;
using Gufel.QrRender.Models.Storage.Model;
using Gufel.QrRender.Providers;
using Gufel.QrRender.Providers.Export.Inkscape;
using Gufel.QrRender.Providers.Export.Magick;
using Gufel.QrRender.Providers.Export.Skia;
using Gufel.QrRender.Providers.License;
using Gufel.QrRender.Providers.Properties;
using Gufel.QrRender.Providers.Storage;
using QRCoder;
using SkiaSharp;
using Svg.Skia;
using ZXing;

namespace Gufel.QrRender.Benchmarks;

internal static class Program
{
    private const string ShortPayload = "https://github.com/mahdiit";
    private static readonly string DensePayload =
        string.Concat(Enumerable.Repeat("https://example.com/qr/", 30));
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        NumberHandling = JsonNumberHandling.AllowReadingFromString
    };

    private static string _sink = string.Empty;
    private static byte[] _bytesSink = [];
    private static object? _objectSink;

    private static void Main(string[] args)
    {
        if (args.Length > 0 && string.Equals(args[0], "svg-shapes", StringComparison.OrdinalIgnoreCase))
            RunReusableShapeBenchmark();
        else if (args.Length > 0 && string.Equals(args[0], "export", StringComparison.OrdinalIgnoreCase))
            RunExportBenchmark();
        else
            RunResourceIndexBenchmark();
    }

    private static void RunExportBenchmark()
    {
        LicenseManager.SetLicense(LicenseType.OpenSource);
        var repository = new StaticResourceRepository(new LogoLoader(new StaticLogoRepository()));
        var logoLoader = new LogoLoader(new StaticLogoRepository());
        var inkscapePath = FindInkscape();
        Console.WriteLine(inkscapePath == null
            ? "Inkscape CLI was not found; Inkscape columns are skipped."
            : $"Inkscape CLI: {inkscapePath}");
        Console.WriteLine();

        var scenarios = new[]
        {
            new ExportScenario("short plain", ShortPayload, QRCodeGenerator.ECCLevel.M, 512, 0, false, false),
            new ExportScenario("short gradient", ShortPayload, QRCodeGenerator.ECCLevel.M, 512, 6, true, false),
            new ExportScenario("short logo", ShortPayload, QRCodeGenerator.ECCLevel.H, 512, 0, false, true),
            new ExportScenario("dense plain", DensePayload, QRCodeGenerator.ECCLevel.M, 1024, 0, false, false)
        };

        var rendered = scenarios.Select(scenario =>
        {
            var (svg, _) = RenderExportSvg(repository, logoLoader, scenario);
            var bytes = Encoding.UTF8.GetBytes(svg);
            return (Scenario: scenario, Svg: svg, SvgBytes: bytes);
        }).ToArray();

        var tempRoot = Directory.CreateTempSubdirectory("qrrender-export-benchmark-");
        try
        {
            var pngRows = new List<ExportMeasurementRow>();
            var pdfRows = new List<ExportMeasurementRow>();
            var outputRows = new List<ExportOutputRow>();
            var pdfRowsInfo = new List<ExportPdfInfo>();
            var pdfDecodeRows = new List<ExportPdfDecodeRow>();

            foreach (var item in rendered)
            {
                var pngInputPath = Path.Combine(tempRoot.FullName, "input.png.svg");
                var pdfInputPath = Path.Combine(tempRoot.FullName, "input.pdf.svg");
                File.WriteAllText(pngInputPath, item.Svg);
                File.WriteAllText(pdfInputPath, item.Svg);
                var outputs = new Dictionary<string, byte[]>();
                var pdfOutputs = new Dictionary<string, byte[]>();

                var backends = new List<(string Name, bool Available, Func<string, byte[]> Convert)>
                {
                    ("SkiaSharp in-memory", true, format => ConvertSkiaInMemory(item.SvgBytes, format)),
                    ("SkiaSharp temp files", true, format => ConvertSkiaFiles(
                        format == "png" ? pngInputPath : pdfInputPath,
                        Path.Combine(tempRoot.FullName, $"skia-{format}.{format}"), format)),
                    ("Magick.NET temp files", true, format => ConvertMagickFiles(
                        format == "png" ? pngInputPath : pdfInputPath,
                        Path.Combine(tempRoot.FullName, $"magick-{format}.{format}"), format)),
                    ("Inkscape CLI temp files", inkscapePath != null, format => ConvertInkscapeFiles(
                        inkscapePath!, format == "png" ? pngInputPath : pdfInputPath,
                        Path.Combine(tempRoot.FullName, $"inkscape-{format}.{format}"), format))
                };

                foreach (var backend in backends)
                {
                    if (!backend.Available)
                        continue;
                    outputs[backend.Name] = backend.Convert("png");
                    pdfOutputs[backend.Name] = backend.Convert("pdf");
                }

                foreach (var (name, bytes) in outputs)
                {
                    using var bitmap = SKBitmap.Decode(bytes);
                    var decoded = bitmap == null ? null : DecodeBitmap(bitmap);
                    var dims = bitmap == null ? "invalid" : $"{bitmap.Width}x{bitmap.Height}";
                    var reference = outputs["SkiaSharp in-memory"];
                    var (mae, differing) = ComparePng(reference, bytes);
                    var difference = name == "SkiaSharp in-memory"
                        ? "-"
                        : string.Create(CultureInfo.InvariantCulture, $"{mae:F2} / {differing:F2}%");
                    outputRows.Add(new ExportOutputRow(item.Scenario.Name, name, "PNG", dims,
                        decoded == item.Scenario.Payload ? "decoded" : "failed", difference));
                }

                foreach (var (name, bytes) in pdfOutputs)
                {
                    var (box, images, size) = InspectPdf(bytes);
                    pdfRowsInfo.Add(new ExportPdfInfo(item.Scenario.Name, name, size, box, images));

                    if (inkscapePath != null && name != "SkiaSharp temp files")
                    {
                        var pdfCheckPath = Path.Combine(tempRoot.FullName, "pdf-check.pdf");
                        var pdfPngPath = Path.Combine(tempRoot.FullName, "pdf-check.png");
                        File.WriteAllBytes(pdfCheckPath, bytes);
                        var rasterized = ConvertInkscapeFiles(inkscapePath, pdfCheckPath, pdfPngPath, "png");
                        using var bitmap = SKBitmap.Decode(rasterized);
                        var decoded = bitmap == null ? null : DecodeBitmap(bitmap);
                        var dims = bitmap == null ? "invalid" : $"{bitmap.Width}x{bitmap.Height}";
                        pdfDecodeRows.Add(new ExportPdfDecodeRow(item.Scenario.Name, name, dims,
                            decoded == item.Scenario.Payload ? "decoded" : "failed"));
                    }
                }

                foreach (var format in new[] { "png", "pdf" })
                {
                    var rows = format == "png" ? pngRows : pdfRows;
                    foreach (var backend in backends)
                    {
                        if (!backend.Available)
                        {
                            rows.Add(new ExportMeasurementRow(item.Scenario.Name, backend.Name, "n/a", "n/a"));
                            continue;
                        }

                        Action action = backend.Name switch
                        {
                            "SkiaSharp in-memory" => () => { _bytesSink = ConvertSkiaInMemory(item.SvgBytes, format); },
                            _ => () => { _bytesSink = backend.Convert(format); }
                        };
                        var (microseconds, allocated) = MeasureExportAction(action,
                            warmup: 1,
                            iterations: backend.Name.StartsWith("Inkscape", StringComparison.Ordinal) ? 2 : 3,
                            rounds: 3);
                        rows.Add(new ExportMeasurementRow(item.Scenario.Name, backend.Name,
                            FormatTime(microseconds), FormatBytes(allocated)));
                    }
                }
            }

            PrintExportTable("PNG conversion time and allocations", pngRows, "n/a");
            Console.WriteLine();
            PrintExportTable("PDF conversion time and allocations", pdfRows, "n/a");
            Console.WriteLine();
            PrintOutputTable(outputRows);
            Console.WriteLine();
            PrintPdfTable(pdfRowsInfo);
            Console.WriteLine();
            PrintPdfDecodeTable(pdfDecodeRows, inkscapePath != null);
        }
        finally
        {
            tempRoot.Delete(recursive: true);
        }
    }

    private static string? FindInkscape()
    {
        var configured = Environment.GetEnvironmentVariable("INKSCAPE_PATH");
        if (!string.IsNullOrWhiteSpace(configured) && File.Exists(configured))
            return configured;

        const string windowsPath = @"C:\Program Files\Inkscape\bin\inkscape.exe";
        if (File.Exists(windowsPath))
            return windowsPath;

        var path = Environment.GetEnvironmentVariable("PATH");
        if (string.IsNullOrWhiteSpace(path))
            return null;

        foreach (var directory in path.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            var candidate = Path.Combine(directory, OperatingSystem.IsWindows() ? "inkscape.exe" : "inkscape");
            if (File.Exists(candidate))
                return candidate;
        }

        return null;
    }

    private static (string Svg, int BoxSize) RenderExportSvg(
        StaticResourceRepository repository,
        ILogoLoader logoLoader,
        ExportScenario scenario)
    {
        var option = new QrRenderOption(scenario.BoxSize) { Body = scenario.Body };
        if (scenario.Gradient)
        {
            option.Colors.Body = Color.FromArgb(255, 0, 0, 255);
            option.Colors.Gradient = Color.FromArgb(255, 255, 0, 0);
            option.Colors.BackgroundType = QrColorType.LinearGradient;
            option.Eyes.HasGradient = true;
        }

        if (scenario.Logo)
            option.Logo = logoLoader.Load("youtube.svg");

        using var data = QRCodeGenerator.GenerateQrCode(scenario.Payload, scenario.Level);
        using var renderer = new SvgQrCode(repository);
        renderer.SetQRCodeData(data);
        return renderer.GetGraphic(option);
    }

    private static byte[] ConvertSkiaInMemory(byte[] svgBytes, string format)
    {
        using var input = new MemoryStream(svgBytes, writable: false);
        using var output = new MemoryStream();
        if (format == "png")
            SkiaSharpExport.SvgToPng(input, output, "export.svg");
        else
            SkiaSharpExport.SvgToPdf(input, output, "export.svg");
        return output.ToArray();
    }

    private static byte[] ConvertSkiaFiles(string svgPath, string outputPath, string format)
    {
        if (format == "png")
            SkiaSharpExport.SvgToPng(svgPath, outputPath);
        else
            SkiaSharpExport.SvgToPdf(svgPath, outputPath);
        return File.ReadAllBytes(outputPath);
    }

    private static byte[] ConvertMagickFiles(string svgPath, string outputPath, string format)
    {
        if (format == "png")
            MagickNetExport.SvgToPng(svgPath, outputPath);
        else
            MagickNetExport.SvgToPdf(svgPath, outputPath);
        return File.ReadAllBytes(outputPath);
    }

    private static byte[] ConvertInkscapeFiles(string inkscapePath, string svgPath, string outputPath, string format)
    {
        var builder = new InkscapeExportBuilder(inkscapePath)
            .ExportType([format == "png" ? InkscapeExportTypes.png : InkscapeExportTypes.pdf])
            .InputFile(svgPath)
            .OutputFile(outputPath);
        builder.Execute().GetAwaiter().GetResult();
        return File.ReadAllBytes(outputPath);
    }

    private static string? DecodeBitmap(SKBitmap bitmap)
    {
        var pixels = new byte[bitmap.Width * bitmap.Height * 4];
        var offset = 0;
        for (var y = 0; y < bitmap.Height; y++)
        for (var x = 0; x < bitmap.Width; x++)
        {
            var color = bitmap.GetPixel(x, y);
            pixels[offset++] = color.Blue;
            pixels[offset++] = color.Green;
            pixels[offset++] = color.Red;
            pixels[offset++] = color.Alpha;
        }

        var result = new BarcodeReaderGeneric().Decode(pixels, bitmap.Width, bitmap.Height,
            RGBLuminanceSource.BitmapFormat.BGRA32);
        return result?.Text;
    }

    private static (double MeanAbsoluteError, double DifferingPercent) ComparePng(byte[] referenceBytes, byte[] candidateBytes)
    {
        using var reference = SKBitmap.Decode(referenceBytes);
        using var candidate = SKBitmap.Decode(candidateBytes);
        if (reference == null || candidate == null || reference.Width != candidate.Width || reference.Height != candidate.Height)
            return (double.NaN, 100);

        long sum = 0;
        long differing = 0;
        for (var y = 0; y < reference.Height; y++)
        for (var x = 0; x < reference.Width; x++)
        {
            var a = reference.GetPixel(x, y);
            var b = candidate.GetPixel(x, y);
            var diff = Math.Abs(a.Red - b.Red) + Math.Abs(a.Green - b.Green) + Math.Abs(a.Blue - b.Blue) + Math.Abs(a.Alpha - b.Alpha);
            sum += diff;
            if (diff != 0)
                differing++;
        }

        var pixels = (double)reference.Width * reference.Height;
        return (sum / (pixels * 4), differing * 100 / pixels);
    }

    private static (string MediaBox, int ImageXObjects, int Bytes) InspectPdf(byte[] pdf)
    {
        var text = Encoding.Latin1.GetString(pdf);
        var searchableText = text;
        if (!text.Contains("/MediaBox", StringComparison.Ordinal))
        {
            var expanded = new StringBuilder(text);
            foreach (Match stream in Regex.Matches(text, @"(?s)stream\r?\n(.*?)\r?\nendstream"))
            {
                try
                {
                    var compressed = Encoding.Latin1.GetBytes(stream.Groups[1].Value);
                    using var input = new MemoryStream(compressed);
                    using var zlib = new ZLibStream(input, CompressionMode.Decompress);
                    using var output = new MemoryStream();
                    zlib.CopyTo(output);
                    var content = Encoding.Latin1.GetString(output.ToArray());
                    if (content.Contains("/MediaBox", StringComparison.Ordinal))
                        expanded.Append('\n').Append(content);
                }
                catch (InvalidDataException)
                {
                }
            }

            searchableText = expanded.ToString();
        }

        var match = Regex.Match(searchableText, @"/MediaBox\s*\[\s*([-\d.]+)\s+([-\d.]+)\s+([-\d.]+)\s+([-\d.]+)\s*\]");
        string box;
        if (match.Success
            && double.TryParse(match.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var x1)
            && double.TryParse(match.Groups[2].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var y1)
            && double.TryParse(match.Groups[3].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var x2)
            && double.TryParse(match.Groups[4].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var y2))
        {
            box = string.Create(CultureInfo.InvariantCulture, $"{x2 - x1:0.##}x{y2 - y1:0.##} pt");
        }
        else
        {
            box = "unknown";
        }

        var images = Regex.Matches(searchableText, @"/Subtype\s*/Image").Count;
        return (box, images, pdf.Length);
    }

    private static (double Microseconds, long AllocatedBytes) MeasureExportAction(
        Action action, int warmup, int iterations, int rounds)
    {
        for (var i = 0; i < warmup; i++)
            action();

        var times = new double[rounds];
        var allocations = new long[rounds];
        for (var round = 0; round < rounds; round++)
            (times[round], allocations[round]) = MeasureOnce(action, iterations);

        Array.Sort(times);
        Array.Sort(allocations);
        return (times[rounds / 2], allocations[rounds / 2]);
    }

    private static void PrintExportTable(string title, List<ExportMeasurementRow> rows, string missing)
    {
        var backends = new[] { "SkiaSharp in-memory", "SkiaSharp temp files", "Magick.NET temp files", "Inkscape CLI temp files" };
        Console.WriteLine($"## {title}");
        Console.WriteLine();
        Console.WriteLine($"| Scenario | {string.Join(" | ", backends)} |");
        Console.WriteLine($"|---|{string.Concat(Enumerable.Repeat("---:|", backends.Length))}");
        foreach (var group in rows.GroupBy(row => row.Scenario))
        {
            var cells = backends.Select(backend =>
            {
                var row = group.First(r => r.Backend == backend);
                return row.Time == "n/a" ? missing : $"{row.Time}, {row.Allocations}";
            });
            Console.WriteLine($"| {group.Key} | {string.Join(" | ", cells)} |");
        }
    }

    private static void PrintOutputTable(List<ExportOutputRow> rows)
    {
        Console.WriteLine("## PNG dimensions, decode results, and pixel difference from SkiaSharp");
        Console.WriteLine();
        Console.WriteLine("| Scenario | Backend | Size | Decode | MAE / differing pixels |");
        Console.WriteLine("|---|---|---|---|---|");
        foreach (var row in rows)
            Console.WriteLine($"| {row.Scenario} | {row.Backend} | {row.Size} | {row.Decode} | {row.Difference} |");
    }

    private static void PrintPdfTable(List<ExportPdfInfo> rows)
    {
        Console.WriteLine("## PDF page box, image objects, and size");
        Console.WriteLine();
        Console.WriteLine("| Scenario | Backend | MediaBox | Image XObjects | Bytes |");
        Console.WriteLine("|---|---|---|---:|---:|");
        foreach (var row in rows)
            Console.WriteLine($"| {row.Scenario} | {row.Backend} | {row.MediaBox} | {row.ImageXObjects} | {row.Bytes.ToString("N0", CultureInfo.InvariantCulture)} |");
    }

    private static void PrintPdfDecodeTable(List<ExportPdfDecodeRow> rows, bool available)
    {
        Console.WriteLine("## PDF decode results after rasterizing with Inkscape");
        Console.WriteLine();
        if (!available)
        {
            Console.WriteLine("Inkscape CLI was not available; PDF rasterization was skipped.");
            return;
        }

        Console.WriteLine("| Scenario | Backend | Rasterized size | Decode |");
        Console.WriteLine("|---|---|---|---|");
        foreach (var row in rows)
            Console.WriteLine($"| {row.Scenario} | {row.Backend} | {row.Size} | {row.Decode} |");
    }

    private sealed record ExportScenario(
        string Name, string Payload, QRCodeGenerator.ECCLevel Level, int BoxSize, byte Body, bool Gradient, bool Logo);

    private sealed record ExportMeasurementRow(string Scenario, string Backend, string Time, string Allocations);

    private sealed record ExportOutputRow(
        string Scenario, string Backend, string Format, string Size, string Decode, string Difference);

    private sealed record ExportPdfInfo(string Scenario, string Backend, int Bytes, string MediaBox, int ImageXObjects);

    private sealed record ExportPdfDecodeRow(string Scenario, string Backend, string Size, string Decode);

    private static void RunResourceIndexBenchmark()
    {
        LicenseManager.SetLicense(LicenseType.OpenSource);
        var logoLoader = new LogoLoader(new StaticLogoRepository());
        var legacyRendererRepository = new LegacyLinearResourceRepository(logoLoader);
        var indexedRepository = new StaticResourceRepository(logoLoader);

        Console.WriteLine("| Scenario | Before | After |");
        Console.WriteLine("|---|---:|---:|");

        MeasureAndPrint(
            "Construct repository (steady state)",
            () => { _objectSink = new LegacyLinearResourceRepository(logoLoader); },
            () => { _objectSink = new StaticResourceRepository(logoLoader); },
            warmup: 5,
            iterations: 100,
            rounds: 7);

        MeasureAndPrint(
            "Template lookup (Code=6)",
            () => { _objectSink = legacyRendererRepository.GetTemplate(6); },
            () => { _objectSink = indexedRepository.GetTemplate(6); },
            warmup: 100,
            iterations: 10_000,
            rounds: 7);

        foreach (var (name, payload, body, iterations) in new[]
                 {
                     ("short", ShortPayload, (byte)0, 100),
                     ("short", ShortPayload, (byte)6, 50),
                     ("dense", DensePayload, (byte)0, 30),
                     ("dense", DensePayload, (byte)6, 10)
                 })
        {
            var bodyLabel = body == 0 ? "plain" : "styled";
            var option = new QrRenderOption(2000) { Body = body, QuietZone = 60 };
            using var data = QRCodeGenerator.GenerateQrCode(payload, QRCodeGenerator.ECCLevel.M);
            using var legacyRenderer = new SvgQrCode(legacyRendererRepository);
            legacyRenderer.SetQRCodeData(data);
            using var indexedRenderer = new SvgQrCode(indexedRepository);
            indexedRenderer.SetQRCodeData(data);

            var legacyOutput = legacyRenderer.GetGraphic(option).SvgContent;
            var indexedOutput = indexedRenderer.GetGraphic(option).SvgContent;
            if (NormalizeGeneratedIds(legacyOutput) != NormalizeGeneratedIds(indexedOutput))
                throw new InvalidOperationException($"Output mismatch for {name} {bodyLabel} body.");

            MeasureAndPrint(
                $"Render {name} {bodyLabel} body",
                () => { _sink = legacyRenderer.GetGraphic(option).SvgContent; },
                () => { _sink = indexedRenderer.GetGraphic(option).SvgContent; },
                warmup: 3,
                iterations: iterations,
                rounds: 7);
        }
    }

    private static void RunReusableShapeBenchmark()
    {
        LicenseManager.SetLicense(LicenseType.OpenSource);
        var repository = new StaticResourceRepository(new LogoLoader(new StaticLogoRepository()));
        var cases = new (string Name, string Payload, byte Body, QrColorType BackgroundType, bool IncludeEyes)[]
        {
            ("short plain", ShortPayload, 0, QrColorType.Solid, false),
            ("short connected", ShortPayload, 6, QrColorType.Solid, false),
            ("short gradient", ShortPayload, 6, QrColorType.LinearGradient, true),
            ("dense plain", DensePayload, 0, QrColorType.Solid, false),
            ("dense connected", DensePayload, 6, QrColorType.Solid, false),
            ("dense gradient", DensePayload, 6, QrColorType.LinearGradient, true)
        };

        var rendered = new List<(string Name, string InlineSvg, string ReusableSvg)>();
        Console.WriteLine("## SVG bytes");
        Console.WriteLine();
        Console.WriteLine("| Scenario | Inline bytes | Reusable bytes | Reduction |");
        Console.WriteLine("|---|---:|---:|---:|");
        foreach (var scenario in cases)
        {
            var option = new QrRenderOption(2000) { Body = scenario.Body, QuietZone = 60 };
            option.Colors.BackgroundType = scenario.BackgroundType;
            option.Colors.Gradient = Color.FromArgb(255, 0, 0, 255);
            option.Eyes.HasGradient = scenario.IncludeEyes;
            using var data = QRCodeGenerator.GenerateQrCode(scenario.Payload, QRCodeGenerator.ECCLevel.M);
            using var inlineRenderer = new SvgQrCode(repository) { UseReusableShapeDefinitions = false };
            inlineRenderer.SetQRCodeData(data);
            using var reusableRenderer = new SvgQrCode(repository) { UseReusableShapeDefinitions = true };
            reusableRenderer.SetQRCodeData(data);
            var inlineSvg = inlineRenderer.GetGraphic(option).SvgContent;
            var reusableSvg = reusableRenderer.GetGraphic(option).SvgContent;
            rendered.Add((scenario.Name, inlineSvg, reusableSvg));
            var inlineBytes = Encoding.UTF8.GetByteCount(inlineSvg);
            var reusableBytes = Encoding.UTF8.GetByteCount(reusableSvg);
            var reduction = (1d - (double)reusableBytes / inlineBytes) * 100;
            Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
                $"| {scenario.Name} | {inlineBytes:N0} | {reusableBytes:N0} | {reduction:F1}% |"));
        }

        Console.WriteLine();
        Console.WriteLine("## SVG generation time");
        Console.WriteLine();
        Console.WriteLine("| Scenario | Inline | Reusable |");
        Console.WriteLine("|---|---:|---:|");
        foreach (var scenario in cases)
        {
            var option = new QrRenderOption(2000) { Body = scenario.Body, QuietZone = 60 };
            option.Colors.BackgroundType = scenario.BackgroundType;
            option.Colors.Gradient = Color.FromArgb(255, 0, 0, 255);
            option.Eyes.HasGradient = scenario.IncludeEyes;
            using var data = QRCodeGenerator.GenerateQrCode(scenario.Payload, QRCodeGenerator.ECCLevel.M);
            using var inlineRenderer = new SvgQrCode(repository) { UseReusableShapeDefinitions = false };
            inlineRenderer.SetQRCodeData(data);
            using var reusableRenderer = new SvgQrCode(repository) { UseReusableShapeDefinitions = true };
            reusableRenderer.SetQRCodeData(data);
            var iterations = scenario.Payload == ShortPayload ? 50 : 5;
            MeasureAndPrint(
                $"Generate {scenario.Name}",
                () => { _sink = inlineRenderer.GetGraphic(option).SvgContent; },
                () => { _sink = reusableRenderer.GetGraphic(option).SvgContent; },
                warmup: 3,
                iterations: iterations,
                rounds: 7);
        }

        Console.WriteLine();
        Console.WriteLine("## SkiaSharp rasterization time");
        Console.WriteLine();
        Console.WriteLine("| Scenario | Inline | Reusable |");
        Console.WriteLine("|---|---:|---:|");
        foreach (var (name, inlineSvg, reusableSvg) in rendered)
        {
            MeasureAndPrint(
                $"Rasterize {name}",
                () => RasterizeWithSkia(inlineSvg, 2000),
                () => RasterizeWithSkia(reusableSvg, 2000),
                warmup: 1,
                iterations: 3,
                rounds: 5);
        }
    }

    private static void RasterizeWithSkia(string svg, int width)
    {
        using var svgImage = new SKSvg();
        using var bitmap = new SKBitmap(width, width, SKColorType.Bgra8888, SKAlphaType.Premul);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.Transparent);
        canvas.DrawPicture(svgImage.FromSvg(svg)!);
        _objectSink = bitmap.GetPixel(width / 2, width / 2);
    }

    private static void MeasureAndPrint(string scenario, Action before, Action after, int warmup, int iterations, int rounds)
    {
        for (var i = 0; i < warmup; i++)
        {
            before();
            after();
        }

        var beforeTimes = new double[rounds];
        var beforeAllocations = new long[rounds];
        var afterTimes = new double[rounds];
        var afterAllocations = new long[rounds];
        for (var round = 0; round < rounds; round++)
        {
            if (round % 2 == 0)
            {
                (beforeTimes[round], beforeAllocations[round]) = MeasureOnce(before, iterations);
                (afterTimes[round], afterAllocations[round]) = MeasureOnce(after, iterations);
            }
            else
            {
                (afterTimes[round], afterAllocations[round]) = MeasureOnce(after, iterations);
                (beforeTimes[round], beforeAllocations[round]) = MeasureOnce(before, iterations);
            }
        }

        var beforeResult = Median(beforeTimes, beforeAllocations);
        var afterResult = Median(afterTimes, afterAllocations);
        var timeBefore = FormatTime(beforeResult.MedianMicroseconds);
        var timeAfter = FormatTime(afterResult.MedianMicroseconds);
        var allocatedBefore = FormatBytes(beforeResult.MedianAllocatedBytes);
        var allocatedAfter = FormatBytes(afterResult.MedianAllocatedBytes);
        Console.WriteLine(string.Create(
            CultureInfo.InvariantCulture,
            $"| {scenario} | {timeBefore}, {allocatedBefore} | {timeAfter}, {allocatedAfter} |"));
    }

    private static (double Microseconds, long AllocatedBytes) MeasureOnce(Action action, int iterations)
    {
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();

        var allocatedBefore = GC.GetAllocatedBytesForCurrentThread();
        var sw = Stopwatch.StartNew();
        for (var i = 0; i < iterations; i++)
            action();
        sw.Stop();
        var allocatedAfter = GC.GetAllocatedBytesForCurrentThread();

        return (sw.Elapsed.TotalMicroseconds / iterations, (allocatedAfter - allocatedBefore) / iterations);
    }

    private static Measurement Median(double[] times, long[] allocations)
    {
        Array.Sort(times);
        Array.Sort(allocations);
        return new Measurement(times[times.Length / 2], allocations[allocations.Length / 2]);
    }

    private static string FormatTime(double microseconds)
    {
        return microseconds >= 1000
            ? string.Create(CultureInfo.InvariantCulture, $"{microseconds / 1000:F2} ms")
            : string.Create(CultureInfo.InvariantCulture, $"{microseconds:F1} us");
    }

    private static string FormatBytes(long bytes)
    {
        return bytes >= 1024 * 1024
            ? string.Create(CultureInfo.InvariantCulture, $"{bytes / (1024d * 1024d):F2} MB")
            : bytes >= 1024
                ? string.Create(CultureInfo.InvariantCulture, $"{bytes / 1024d:F1} KB")
                : string.Create(CultureInfo.InvariantCulture, $"{bytes} B");
    }

    private static string NormalizeGeneratedIds(string svg)
        => Regex.Replace(svg, @"([A-Za-z][A-Za-z0-9]*)-[0-9a-f]{32}", "$1-<renderId>");

    private sealed record Measurement(double MedianMicroseconds, long MedianAllocatedBytes);

    private sealed class LegacyLinearResourceRepository : IResourceRepository
    {
        private readonly ILogoLoader _logoStorage;
        private readonly IReadOnlyList<GraphicDataItem> _graphics;
        private readonly IReadOnlyList<TemplateDataItem> _templates;

        public LegacyLinearResourceRepository(ILogoLoader logoStorage)
        {
            _logoStorage = logoStorage;
            _graphics = JsonSerializer.Deserialize<IReadOnlyList<GraphicDataItem>>(
                Resources.GraphicData, JsonOptions)!;
            _templates = JsonSerializer.Deserialize<IReadOnlyList<TemplateDataItem>>(
                Resources.Template, JsonOptions)!;
        }

        public GraphicDataItem GetGraphic(string id, QrGraphicType graphicType)
        {
            var result = _graphics.FirstOrDefault(x =>
                x.GraphicID == id && x.GraphicTypeCode == (byte)graphicType);
            return result ?? throw new KeyNotFoundException(
                $"Graphic with type '{graphicType}' and ID '{id}' was not found.");
        }

        public QrRenderOption GetTemplate(int templateId)
        {
            var template = _templates.FirstOrDefault(x => x.Code == templateId)
                ?? throw new KeyNotFoundException($"Template with ID {templateId} was not found.");
            return TemplateAsOption(template);
        }

        private QrRenderOption TemplateAsOption(TemplateDataItem template)
        {
            var result = new QrRenderOption(2000);

            if (!string.IsNullOrEmpty(template.BackgroundColor))
                result.Colors.Background = template.BackgroundColor.FromHtml();

            if (!string.IsNullOrEmpty(template.BodyColor))
                result.Colors.Body = template.BodyColor.FromHtml();

            if (!string.IsNullOrEmpty(template.BallColor))
                result.Eyes.SetBallColor(template.BallColor.FromHtml());

            if (!string.IsNullOrEmpty(template.FrameColor))
                result.Eyes.SetFrameColor(template.FrameColor.FromHtml());

            result.Eyes.SetBall(template.Ball);
            result.Body = template.Body;
            result.Eyes.SetFrame(template.Frame);

            if (!string.IsNullOrEmpty(template.BodyColorGradient))
            {
                result.Colors.BackgroundType = template.GradientType switch
                {
                    null => QrColorType.LinearGradient,
                    (byte)QrColorType.Solid => QrColorType.Solid,
                    (byte)QrColorType.LinearGradient => QrColorType.LinearGradient,
                    (byte)QrColorType.RadialGradient => QrColorType.RadialGradient,
                    _ => throw new InvalidDataException(
                        $"Template {template.Code} has unsupported GradientType {template.GradientType}.")
                };
                result.Colors.Gradient = template.BodyColorGradient.FromHtml();
                result.Eyes.HasGradient = template.GradientOnEyes.GetValueOrDefault() == 1;
            }

            if (template.QuietZonePixel is >= 0)
                result.QuietZone = template.QuietZonePixel.Value;
            else if (template.QuietZoneModules is >= 0)
                result.QuietZoneModules = template.QuietZoneModules.Value;

            if (string.IsNullOrEmpty(template.Logo))
                return result;

            result.Logo = _logoStorage.Load(template.Logo);
            return result;
        }
    }
}
