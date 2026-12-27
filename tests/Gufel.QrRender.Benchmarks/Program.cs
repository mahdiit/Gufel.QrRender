using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Gufel.QrRender.Models;
using Gufel.QrRender.Models.Storage;
using Gufel.QrRender.Models.Storage.Model;
using Gufel.QrRender.Providers;
using Gufel.QrRender.Providers.License;
using Gufel.QrRender.Providers.Properties;
using Gufel.QrRender.Providers.Storage;
using QRCoder;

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
    private static object? _objectSink;

    private static void Main()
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

            if (string.IsNullOrEmpty(template.Logo))
                return result;

            result.Logo = _logoStorage.Load(template.Logo);
            return result;
        }
    }
}
