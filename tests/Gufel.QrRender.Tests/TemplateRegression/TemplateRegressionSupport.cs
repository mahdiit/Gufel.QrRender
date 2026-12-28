using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Gufel.QrRender.Models;
using Gufel.QrRender.Providers;
using Gufel.QrRender.Providers.Export.Skia;
using Gufel.QrRender.Providers.License;
using Gufel.QrRender.Providers.Storage;
using QRCoder;
using SkiaSharp;
using ZXing;

namespace Gufel.QrRender.Tests.TemplateRegression;

internal sealed record DecodePayloadCase(string Key, string DisplayName, string Payload);

internal sealed record DecodeTestCase(
    int TemplateId,
    string TemplateName,
    string PayloadCase,
    string Payload,
    int BoxSize);

internal sealed class VisualBaselineManifest
{
    public int Version { get; set; } = 1;

    public string Description { get; set; } =
        "Reviewed visual baselines for the built-in QR templates. Update only with QR_RENDER_UPDATE_VISUAL_BASELINES=1 and include the changed PNGs in review.";

    public string PayloadCase { get; set; } = TemplateRegressionSupport.BaselinePayloadCase;

    public string Payload { get; set; } = TemplateRegressionSupport.UrlPayload;

    public string Ecc { get; set; } = TemplateRegressionSupport.BaselineEcc;

    public int BoxSize { get; set; } = TemplateRegressionSupport.BaselineBoxSize;

    public string Exporter { get; set; } = TemplateRegressionSupport.ExporterName;

    public List<VisualBaselineEntry> Baselines { get; set; } = [];
}

internal sealed class VisualBaselineEntry
{
    public int TemplateId { get; set; }

    public string TemplateName { get; set; } = string.Empty;

    public string File { get; set; } = string.Empty;

    public int Width { get; set; }

    public int Height { get; set; }

    public string Sha256 { get; set; } = string.Empty;

    public string PayloadCase { get; set; } = TemplateRegressionSupport.BaselinePayloadCase;

    public int BoxSize { get; set; } = TemplateRegressionSupport.BaselineBoxSize;

    public string Exporter { get; set; } = TemplateRegressionSupport.ExporterName;

    public bool HasLogo { get; set; }

    public string BackgroundType { get; set; } = nameof(QrColorType.Solid);

    public bool GradientOnEyes { get; set; }

    public int Frame { get; set; }

    public int Ball { get; set; }

    public int Body { get; set; }
}

internal sealed class KnownDecodeFailureFile
{
    public int Version { get; set; } = 1;

    public string Description { get; set; } =
        "Existing decode failures accepted by the template regression suite. Every entry must match a decode case and requires review before changing.";

    public List<KnownDecodeFailure> Failures { get; set; } = [];
}

internal sealed class KnownDecodeFailure
{
    public int TemplateId { get; set; }

    public string PayloadCase { get; set; } = string.Empty;

    public int BoxSize { get; set; }

    public string Exporter { get; set; } = TemplateRegressionSupport.ExporterName;

    public string? DecodedText { get; set; }

    public string Reason { get; set; } = string.Empty;

    [JsonIgnore]
    public string Key => $"{TemplateId}|{PayloadCase}|{BoxSize}|{Exporter}";
}

internal sealed record PixelComparison(
    int TotalPixels,
    int DifferingPixels,
    double DifferingPixelRatio,
    int MaxChannelDelta,
    double MeanAbsoluteError);

internal sealed record VisualFailureArtifacts(
    string GeneratedImagePath,
    string BaselineImagePath,
    string DiffImagePath,
    string MetadataPath);

internal static class TemplateRegressionSupport
{
    public const string TraitCategoryName = "Category";
    public const string TraitCategoryValue = "TemplateRegression";
    public const string ExporterName = "SkiaSharp";
    public const string GreetingCase = "greeting";
    public const string UrlCase = "url";
    public const string DenseCase = "dense";
    public const string GreetingPayload = "Hello, World!";
    public const string UrlPayload = "https://github.com/mahdiit";
    public static readonly string DensePayload = new('a', 120);
    public const string BaselinePayloadCase = UrlCase;
    public const string BaselineEcc = "M";
    public const int BaselineBoxSize = 560;
    public const int ChannelTolerance = 3;
    public const double MaxDifferingPixelRatio = 0.001;

    public static readonly IReadOnlyList<DecodePayloadCase> PayloadCases =
    [
        new(GreetingCase, "greeting", GreetingPayload),
        new(UrlCase, "sample GitHub URL", UrlPayload),
        new(DenseCase, "120 repeated characters", DensePayload)
    ];

    public static readonly IReadOnlyList<int> BoxSizes = [200, 560];

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    private static readonly Lazy<KnownDecodeFailureIndex> KnownFailures = new(LoadKnownDecodeFailures);

    public static string TemplateRegressionDirectory =>
        Path.Combine(RepositoryPaths.Root, "tests", "Gufel.QrRender.Tests", "TemplateRegression");

    public static string BaselineDirectory => Path.Combine(TemplateRegressionDirectory, "baselines");

    public static string VisualBaselineManifestPath => Path.Combine(TemplateRegressionDirectory, "visual-baselines.json");

    public static string KnownDecodeFailuresPath => Path.Combine(TemplateRegressionDirectory, "known-decode-failures.json");

    public static bool UpdateVisualBaselines =>
        IsTruthy(Environment.GetEnvironmentVariable("QR_RENDER_UPDATE_VISUAL_BASELINES"));

    public static string ArtifactsRoot
    {
        get
        {
            var configured = Environment.GetEnvironmentVariable("QR_RENDER_TEMPLATE_ARTIFACTS");
            return string.IsNullOrWhiteSpace(configured)
                ? Path.Combine(RepositoryPaths.Root, "TestResults", "template-regression")
                : configured;
        }
    }

    public static StaticResourceRepository CreateRepository()
        => new(new LogoLoader(new StaticLogoRepository()));

    public static IReadOnlyList<DecodeTestCase> GetDecodeCases()
    {
        var repository = CreateRepository();
        var cases = new List<DecodeTestCase>(
            repository.Templates.Count * PayloadCases.Count * BoxSizes.Count);
        foreach (var template in repository.Templates)
        foreach (var payloadCase in PayloadCases)
        foreach (var boxSize in BoxSizes)
        {
            cases.Add(new DecodeTestCase(
                template.Code,
                template.Name,
                payloadCase.Key,
                payloadCase.Payload,
                boxSize));
        }

        return cases;
    }

    public static DecodePayloadCase GetPayloadCase(string key)
        => PayloadCases.Single(payloadCase => string.Equals(payloadCase.Key, key, StringComparison.Ordinal));

    public static QrRenderOption CreateOption(StaticResourceRepository repository, int templateId, int boxSize)
    {
        var template = repository.GetTemplate(templateId);
        var option = new QrRenderOption(boxSize)
        {
            Body = template.Body,
            QuietZoneModules = template.QuietZoneModules,
            Logo = template.Logo,
            LogoBackground = template.LogoBackground,
            LogoPadding = template.LogoPadding,
            LogoBoxRatio = template.LogoBoxRatio,
            Colors = new QrColors
            {
                Body = template.Colors.Body,
                Background = template.Colors.Background,
                Gradient = template.Colors.Gradient,
                BackgroundType = template.Colors.BackgroundType
            },
            Eyes = new QrEyes
            {
                HasGradient = template.Eyes.HasGradient,
                UpperLeft = CloneEye(template.Eyes.UpperLeft),
                UpperRight = CloneEye(template.Eyes.UpperRight),
                LowerLeft = CloneEye(template.Eyes.LowerLeft)
            }
        };

        if (template.HasExplicitQuietZone)
            option.QuietZone = template.QuietZone;

        return option;
    }

    public static (string Svg, int BoxSize, QrRenderOption Option) RenderTemplate(
        StaticResourceRepository repository,
        int templateId,
        string payload,
        int boxSize)
    {
        LicenseManager.SetLicense(LicenseType.OpenSource);
        var option = CreateOption(repository, templateId, boxSize);
        using var data = QRCodeGenerator.GenerateQrCode(payload, QRCodeGenerator.ECCLevel.M);
        using var renderer = new SvgQrCode(repository);
        renderer.SetQRCodeData(data);
        var (svg, returnedBoxSize) = renderer.GetGraphic(option);
        return (svg, returnedBoxSize, option);
    }

    public static byte[] ExportPng(string svg, string sourceName)
    {
        using var svgStream = new MemoryStream(Encoding.UTF8.GetBytes(svg));
        using var pngStream = new MemoryStream();
        SkiaSharpExport.SvgToPng(svgStream, pngStream, sourceName);
        return pngStream.ToArray();
    }

    public static (string? DecodedText, int Width, int Height) DecodePng(byte[] pngBytes)
    {
        using var decoded = SKBitmap.Decode(pngBytes)
            ?? throw new InvalidDataException("Exported PNG could not be decoded by SkiaSharp.");
        using var bgra = decoded.Copy(SKColorType.Bgra8888)
            ?? throw new InvalidDataException("Exported PNG could not be converted to BGRA8888.");
        var result = new BarcodeReaderGeneric().Decode(
            bgra.Bytes,
            bgra.Width,
            bgra.Height,
            RGBLuminanceSource.BitmapFormat.BGRA32);
        return (result?.Text, decoded.Width, decoded.Height);
    }

    public static string SaveDecodeFailureArtifacts(
        DecodeTestCase testCase,
        string svg,
        byte[] pngBytes,
        int width,
        int height,
        string? decodedText,
        string reason)
    {
        var directory = Path.Combine(ArtifactsRoot, "decode");
        Directory.CreateDirectory(directory);

        var baseName = string.Create(
            CultureInfo.InvariantCulture,
            $"template-{testCase.TemplateId:00}-{Slug(testCase.TemplateName)}_{testCase.PayloadCase}_{testCase.BoxSize}px_{Slug(ExporterName)}");
        var imagePath = Path.Combine(directory, baseName + ".png");
        var svgPath = Path.Combine(directory, baseName + ".svg");
        var metadataPath = Path.Combine(directory, baseName + ".json");

        File.WriteAllBytes(imagePath, pngBytes);
        File.WriteAllText(svgPath, svg);

        var metadata = new
        {
            TemplateId = testCase.TemplateId,
            TemplateName = testCase.TemplateName,
            PayloadCase = testCase.PayloadCase,
            Payload = testCase.Payload,
            BoxSize = testCase.BoxSize,
            Dimensions = string.Create(CultureInfo.InvariantCulture, $"{width}x{height}"),
            Width = width,
            Height = height,
            Exporter = ExporterName,
            ExpectedDecodedText = testCase.Payload,
            DecodedText = decodedText,
            Reason = reason,
            Artifacts = new
            {
                GeneratedImage = imagePath,
                Svg = svgPath,
                Metadata = metadataPath
            }
        };
        File.WriteAllText(metadataPath, Serialize(metadata));
        return metadataPath;
    }

    public static VisualBaselineManifest LoadVisualBaselineManifest(bool allowMissing = false)
    {
        if (!File.Exists(VisualBaselineManifestPath))
        {
            if (allowMissing)
                return new VisualBaselineManifest();
            throw new InvalidDataException(
                $"Visual baseline manifest '{VisualBaselineManifestPath}' was not found. " +
                "Run the update command documented in docs/template-regression-tests.md and review the changed baselines.");
        }

        var manifest = JsonSerializer.Deserialize<VisualBaselineManifest>(
            File.ReadAllText(VisualBaselineManifestPath), JsonOptions)
            ?? throw new InvalidDataException($"Visual baseline manifest '{VisualBaselineManifestPath}' is empty or invalid.");
        if (manifest.Version != 1)
            throw new InvalidDataException(
                $"Unsupported visual baseline manifest version {manifest.Version} in '{VisualBaselineManifestPath}'.");
        return manifest;
    }

    public static void SaveVisualBaselineManifest(VisualBaselineManifest manifest)
    {
        Directory.CreateDirectory(TemplateRegressionDirectory);
        manifest.Baselines = manifest.Baselines
            .OrderBy(entry => entry.TemplateId)
            .ToList();
        File.WriteAllText(VisualBaselineManifestPath, Serialize(manifest));
    }

    public static string SaveBaselineImage(VisualBaselineEntry entry, byte[] pngBytes)
    {
        Directory.CreateDirectory(BaselineDirectory);
        var path = Path.Combine(
            TemplateRegressionDirectory,
            entry.File.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, pngBytes);
        return path;
    }

    public static string BaselineFilePath(string relativeFile)
        => Path.Combine(TemplateRegressionDirectory, relativeFile.Replace('/', Path.DirectorySeparatorChar));

    public static string GetBaselineFileName(int templateId, string templateName)
        => $"template-{templateId:00}-{Slug(templateName)}.png";

    public static string GetBaselineRelativeFile(int templateId, string templateName)
        => "baselines/" + GetBaselineFileName(templateId, templateName);

    public static string Sha256(byte[] bytes)
        => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();

    public static KnownDecodeFailureFile ReadKnownDecodeFailureFile()
    {
        if (!File.Exists(KnownDecodeFailuresPath))
            throw new InvalidDataException(
                $"Known decode failures file '{KnownDecodeFailuresPath}' was not found. " +
                "Existing failures must be tracked explicitly; see docs/template-regression-tests.md.");

        var file = JsonSerializer.Deserialize<KnownDecodeFailureFile>(
            File.ReadAllText(KnownDecodeFailuresPath), JsonOptions)
            ?? throw new InvalidDataException($"Known decode failures file '{KnownDecodeFailuresPath}' is invalid.");
        if (file.Version != 1)
            throw new InvalidDataException(
                $"Unsupported known decode failures version {file.Version} in '{KnownDecodeFailuresPath}'.");

        var keys = new HashSet<string>(StringComparer.Ordinal);
        foreach (var failure in file.Failures)
        {
            if (!keys.Add(failure.Key))
                throw new InvalidDataException(
                    $"Duplicate known decode failure entry '{failure.Key}' in '{KnownDecodeFailuresPath}'.");
        }

        return file;
    }

    public static KnownDecodeFailure? FindKnownDecodeFailure(
        int templateId, string payloadCase, int boxSize, string exporter)
        => KnownFailures.Value.Find(templateId, payloadCase, boxSize, exporter);

    public static PixelComparison ComparePixels(SKBitmap baseline, SKBitmap current)
    {
        if (baseline.Width != current.Width || baseline.Height != current.Height)
            throw new ArgumentException("Pixel comparison requires images with identical dimensions.");

        var baselinePixels = baseline.Pixels;
        var currentPixels = current.Pixels;
        long differingPixels = 0;
        long sumChannelDeltas = 0;
        var maxChannelDelta = 0;

        for (var index = 0; index < baselinePixels.Length; index++)
        {
            var baselinePixel = baselinePixels[index];
            var currentPixel = currentPixels[index];
            var redDelta = Math.Abs(baselinePixel.Red - currentPixel.Red);
            var greenDelta = Math.Abs(baselinePixel.Green - currentPixel.Green);
            var blueDelta = Math.Abs(baselinePixel.Blue - currentPixel.Blue);
            var alphaDelta = Math.Abs(baselinePixel.Alpha - currentPixel.Alpha);
            var channelDelta = Math.Max(Math.Max(redDelta, greenDelta), Math.Max(blueDelta, alphaDelta));

            sumChannelDeltas += redDelta + greenDelta + blueDelta + alphaDelta;
            maxChannelDelta = Math.Max(maxChannelDelta, channelDelta);
            if (channelDelta > ChannelTolerance)
                differingPixels++;
        }

        var totalPixels = baselinePixels.Length;
        var differingRatio = totalPixels == 0 ? 0 : differingPixels / (double)totalPixels;
        var meanAbsoluteError = totalPixels == 0 ? 0 : sumChannelDeltas / (totalPixels * 4.0);
        return new PixelComparison(
            totalPixels,
            (int)differingPixels,
            differingRatio,
            maxChannelDelta,
            meanAbsoluteError);
    }

    public static byte[] CreateDiffPng(SKBitmap baseline, SKBitmap current)
    {
        if (baseline.Width != current.Width || baseline.Height != current.Height)
            throw new ArgumentException("Diff image requires images with identical dimensions.");

        using var diff = new SKBitmap(baseline.Width, baseline.Height, SKColorType.Bgra8888, SKAlphaType.Premul);
        var baselinePixels = baseline.Pixels;
        var currentPixels = current.Pixels;
        var diffPixels = new SKColor[baselinePixels.Length];

        for (var index = 0; index < baselinePixels.Length; index++)
        {
            var baselinePixel = baselinePixels[index];
            var currentPixel = currentPixels[index];
            var changed = Math.Abs(baselinePixel.Red - currentPixel.Red) > ChannelTolerance
                || Math.Abs(baselinePixel.Green - currentPixel.Green) > ChannelTolerance
                || Math.Abs(baselinePixel.Blue - currentPixel.Blue) > ChannelTolerance
                || Math.Abs(baselinePixel.Alpha - currentPixel.Alpha) > ChannelTolerance;
            if (changed)
            {
                diffPixels[index] = new SKColor(255, 0, 0, 255);
                continue;
            }

            var luminance = (int)Math.Round(
                0.299 * baselinePixel.Red + 0.587 * baselinePixel.Green + 0.114 * baselinePixel.Blue);
            var dimmed = (int)Math.Round(luminance * 0.35 + 255 * 0.65);
            diffPixels[index] = new SKColor((byte)dimmed, (byte)dimmed, (byte)dimmed, 255);
        }

        diff.Pixels = diffPixels;
        using var image = SKImage.FromBitmap(diff)
            ?? throw new InvalidOperationException("Could not create visual diff image.");
        using var data = image.Encode(SKEncodedImageFormat.Png, 100)
            ?? throw new InvalidOperationException("Could not encode visual diff PNG.");
        return data.ToArray();
    }

    public static VisualFailureArtifacts SaveVisualFailureArtifacts(
        VisualBaselineEntry entry,
        byte[] baselineBytes,
        byte[] currentBytes,
        byte[]? diffBytes,
        int width,
        int height,
        PixelComparison comparison)
    {
        var directory = Path.Combine(ArtifactsRoot, "visual");
        Directory.CreateDirectory(directory);

        var baseName = string.Create(
            CultureInfo.InvariantCulture,
            $"template-{entry.TemplateId:00}-{Slug(entry.TemplateName)}_{BaselinePayloadCase}_{BaselineBoxSize}px_{Slug(ExporterName)}");
        var generatedPath = Path.Combine(directory, baseName + ".png");
        var baselinePath = Path.Combine(directory, baseName + ".baseline.png");
        var diffPath = Path.Combine(directory, baseName + ".diff.png");
        var metadataPath = Path.Combine(directory, baseName + ".json");

        File.WriteAllBytes(generatedPath, currentBytes);
        File.WriteAllBytes(baselinePath, baselineBytes);
        if (diffBytes != null)
            File.WriteAllBytes(diffPath, diffBytes);

        var metadata = new
        {
            entry.TemplateId,
            entry.TemplateName,
            PayloadCase = BaselinePayloadCase,
            Payload = UrlPayload,
            Ecc = BaselineEcc,
            BoxSize = BaselineBoxSize,
            Dimensions = string.Create(CultureInfo.InvariantCulture, $"{width}x{height}"),
            Width = width,
            Height = height,
            Exporter = ExporterName,
            Comparison = new
            {
                comparison.TotalPixels,
                comparison.DifferingPixels,
                comparison.DifferingPixelRatio,
                comparison.MaxChannelDelta,
                comparison.MeanAbsoluteError,
                ChannelTolerance,
                MaxDifferingPixelRatio
            },
            Artifacts = new
            {
                GeneratedImage = generatedPath,
                BaselineImage = baselinePath,
                DiffImage = diffBytes != null ? diffPath : null,
                Metadata = metadataPath
            }
        };
        File.WriteAllText(metadataPath, Serialize(metadata));

        return new VisualFailureArtifacts(generatedPath, baselinePath, diffPath, metadataPath);
    }

    public static string Slug(string value)
    {
        var builder = new StringBuilder(value.Length);
        var previousDash = false;
        foreach (var character in value.Trim().ToLowerInvariant())
        {
            if (char.IsLetterOrDigit(character))
            {
                builder.Append(character);
                previousDash = false;
            }
            else if (!previousDash && builder.Length > 0)
            {
                builder.Append('-');
                previousDash = true;
            }
        }

        return builder.ToString().Trim('-');
    }

    private static QrEye CloneEye(QrEye eye) => new()
    {
        Frame = eye.Frame,
        Ball = eye.Ball,
        FrameColor = eye.FrameColor,
        BallColor = eye.BallColor
    };

    private static bool IsTruthy(string? value)
        => string.Equals(value, "1", StringComparison.OrdinalIgnoreCase)
           || string.Equals(value, "true", StringComparison.OrdinalIgnoreCase)
           || string.Equals(value, "yes", StringComparison.OrdinalIgnoreCase);

    private static string Serialize<T>(T value)
        => JsonSerializer.Serialize(value, JsonOptions).ReplaceLineEndings("\n") + "\n";

    private static KnownDecodeFailureIndex LoadKnownDecodeFailures() => new(ReadKnownDecodeFailureFile());

    private sealed class KnownDecodeFailureIndex
    {
        private readonly Dictionary<string, KnownDecodeFailure> _failures;

        public KnownDecodeFailureIndex(KnownDecodeFailureFile file)
        {
            _failures = file.Failures.ToDictionary(failure => failure.Key, StringComparer.Ordinal);
        }

        public KnownDecodeFailure? Find(int templateId, string payloadCase, int boxSize, string exporter)
        {
            var key = $"{templateId}|{payloadCase}|{boxSize}|{exporter}";
            return _failures.GetValueOrDefault(key);
        }
    }
}
