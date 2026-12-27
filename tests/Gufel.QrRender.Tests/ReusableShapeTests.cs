using System.Drawing;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Gufel.QrRender.Models;
using Gufel.QrRender.Providers;
using Gufel.QrRender.Providers.Export.Magick;
using Gufel.QrRender.Providers.Export.Skia;
using Gufel.QrRender.Providers.License;
using Gufel.QrRender.Providers.Storage;
using QRCoder;
using SkiaSharp;
using Svg.Skia;
using Xunit;
using ZXing;

namespace Gufel.QrRender.Tests;

[Collection("QrRender")]
public class ReusableShapeTests
{
    private const string ShortPayload = "https://github.com/mahdiit";
    private static readonly string DensePayload =
        string.Concat(Enumerable.Repeat("https://example.com/qr/", 30));
    private static readonly XNamespace Svg = "http://www.w3.org/2000/svg";
    private static readonly XNamespace XLink = "http://www.w3.org/1999/xlink";

    public static TheoryData<string> Payloads => new() { ShortPayload, DensePayload };

    public static TheoryData<string, byte, QrColorType, bool> Designs => new()
    {
        { ShortPayload, 0, QrColorType.Solid, false },
        { ShortPayload, 6, QrColorType.Solid, false },
        { ShortPayload, 6, QrColorType.LinearGradient, true },
        { DensePayload, 0, QrColorType.Solid, false },
        { DensePayload, 6, QrColorType.Solid, false },
        { DensePayload, 6, QrColorType.LinearGradient, true }
    };

    [Theory]
    [MemberData(nameof(Payloads))]
    public void PlainModulesStayInlineBecauseDefinitionsDoNotShrinkThem(string payload)
    {
        var option = new QrRenderOption(257) { Body = 0 };
        var (inlineSvg, _) = Render(option, payload, reusable: false);
        var (reusableSvg, _) = Render(option, payload, reusable: true);
        var document = XDocument.Parse(reusableSvg);
        var pixelLayer = document.Descendants(Svg + "g").Single(g => HasGeneratedId(g, "PixelLayer"));

        Assert.Equal(NormalizeGeneratedIds(inlineSvg), NormalizeGeneratedIds(reusableSvg));
        Assert.Empty(document.Root!.Descendants(Svg + "use"));
        Assert.Empty(document.Root!.Elements(Svg + "defs"));
        Assert.NotEmpty(pixelLayer.Elements(Svg + "rect"));
        Assert.Null(pixelLayer.Attribute("fill"));
    }

    [Theory]
    [MemberData(nameof(Payloads))]
    public void StyledReusableShapesDefineEachUsedShapeOnce(string payload)
    {
        var option = new QrRenderOption(257) { Body = 6 };
        var (svg, _) = Render(option, payload, reusable: true);
        var document = XDocument.Parse(svg);
        var definitions = document.Root!.Element(Svg + "defs")!.Elements(Svg + "g").ToArray();
        var ids = definitions.Select(g => (string)g.Attribute("id")!).ToArray();
        var uses = document.Descendants(Svg + "use").ToArray();
        var referencedIds = uses.Select(u => ((string)u.Attribute(XLink + "href")!).TrimStart('#')).ToArray();

        Assert.NotEmpty(definitions);
        Assert.InRange(definitions.Length, 1, 16);
        Assert.Equal(ids.Length, ids.Distinct(StringComparer.Ordinal).Count());
        Assert.All(ids, id => Assert.StartsWith("qrbody-", id));
        Assert.Equal(
            ids.OrderBy(id => id, StringComparer.Ordinal),
            referencedIds.Distinct(StringComparer.Ordinal).OrderBy(id => id, StringComparer.Ordinal));
        Assert.All(uses, use =>
        {
            Assert.Null(use.Attribute("fill"));
            Assert.NotNull(use.Attribute("transform"));
        });
    }

    [Theory]
    [MemberData(nameof(Designs))]
    public void ReusableAndInlineSvgsDecodeToTheOriginalPayload(string payload, byte body, QrColorType backgroundType, bool includeEyes)
    {
        var option = CreateOption(body, backgroundType, includeEyes);
        var (inlineSvg, _) = Render(option, payload, reusable: false);
        var (reusableSvg, _) = Render(option, payload, reusable: true);

        Assert.Equal(payload, DecodeSvg(inlineSvg));
        Assert.Equal(payload, DecodeSvg(reusableSvg));
    }

    [Theory]
    [MemberData(nameof(Designs))]
    public void ReusableAndInlineSvgsRenderToIdenticalSkiaPixels(string payload, byte body, QrColorType backgroundType, bool includeEyes)
    {
        var option = CreateOption(body, backgroundType, includeEyes);
        var (inlineSvg, _) = Render(option, payload, reusable: false);
        var (reusableSvg, _) = Render(option, payload, reusable: true);

        Assert.Equal(RasterizeWithSkia(inlineSvg, BitmapSize(inlineSvg)), RasterizeWithSkia(reusableSvg, BitmapSize(reusableSvg)));
    }

    [Theory]
    [MemberData(nameof(Designs))]
    public void ReusableAndInlineSvgsExportToIdenticalMagickPixels(string payload, byte body, QrColorType backgroundType, bool includeEyes)
    {
        var option = CreateOption(body, backgroundType, includeEyes);
        var (inlineSvg, _) = Render(option, payload, reusable: false);
        var (reusableSvg, _) = Render(option, payload, reusable: true);
        using var directory = new TempDirectory();
        var inlinePath = Path.Combine(directory.Path, "inline.svg");
        var reusablePath = Path.Combine(directory.Path, "reusable.svg");
        var inlinePng = Path.Combine(directory.Path, "inline.png");
        var reusablePng = Path.Combine(directory.Path, "reusable.png");
        File.WriteAllText(inlinePath, inlineSvg);
        File.WriteAllText(reusablePath, reusableSvg);

        MagickNetExport.SvgToPng(inlinePath, inlinePng);
        MagickNetExport.SvgToPng(reusablePath, reusablePng);

        using var inlineImage = new ImageMagick.MagickImage(inlinePng);
        using var reusableImage = new ImageMagick.MagickImage(reusablePng);
        Assert.Equal(inlineImage.Width, reusableImage.Width);
        Assert.Equal(inlineImage.Height, reusableImage.Height);
        Assert.Equal(
            inlineImage.GetPixels().ToByteArray(ImageMagick.PixelMapping.RGBA),
            reusableImage.GetPixels().ToByteArray(ImageMagick.PixelMapping.RGBA));
    }

    [Fact]
    public void ReusableSvgExportsThroughSkiaSharpAndMagickNet()
    {
        var option = CreateOption(6, QrColorType.LinearGradient, includeEyes: true);
        var (svg, _) = Render(option, ShortPayload, reusable: true);
        using var directory = new TempDirectory();
        var svgPath = Path.Combine(directory.Path, "qr.svg");
        var skiaPng = Path.Combine(directory.Path, "skia.png");
        var magickPng = Path.Combine(directory.Path, "magick.png");
        File.WriteAllText(svgPath, svg);

        SkiaSharpExport.SvgToPng(svgPath, skiaPng);
        MagickNetExport.SvgToPng(svgPath, magickPng);

        using var skiaBitmap = SKBitmap.Decode(skiaPng);
        using var magickImage = new ImageMagick.MagickImage(magickPng);
        Assert.Equal(option.ViewWidth, skiaBitmap!.Width);
        Assert.Equal((uint)option.ViewWidth, magickImage.Width);
    }

    [Fact]
    public void ReusableIdsAreScopedPerRender()
    {
        var option = CreateOption(6, QrColorType.LinearGradient, includeEyes: true);
        var (first, _) = Render(option, ShortPayload, reusable: true);
        var (second, _) = Render(option, ShortPayload, reusable: true);

        var firstIds = GetIds(first);
        var secondIds = GetIds(second);

        Assert.NotEmpty(firstIds);
        Assert.Equal(firstIds.Count, firstIds.Distinct(StringComparer.Ordinal).Count());
        Assert.Empty(firstIds.Intersect(secondIds, StringComparer.Ordinal));
        Assert.All(GetReferences(first), reference => Assert.Contains(reference, firstIds));
        Assert.All(GetReferences(second), reference => Assert.Contains(reference, secondIds));
    }

    [Fact]
    public void ReusableShapesPreserveAlphaInheritance()
    {
        var option = new QrRenderOption(257) { Body = 6 };
        option.Colors.Body = Color.FromArgb(128, 0, 0, 255);
        var (inlineSvg, _) = Render(option, ShortPayload, reusable: false);
        var (svg, _) = Render(option, ShortPayload, reusable: true);
        var pixelLayer = XElement.Parse(svg).Descendants(Svg + "g")
            .Single(g => HasGeneratedId(g, "PixelLayer"));

        Assert.Equal("rgb(0, 0, 255)", (string?)pixelLayer.Attribute("fill"));
        Assert.Equal((128 / 255d).ToString(CultureInfo.InvariantCulture), (string?)pixelLayer.Attribute("fill-opacity"));
        Assert.All(pixelLayer.Elements(Svg + "use"), use => Assert.Null(use.Attribute("fill-opacity")));
        Assert.Equal(
            RasterizeWithSkia(inlineSvg, BitmapSize(inlineSvg)),
            RasterizeWithSkia(svg, BitmapSize(svg)));
    }

    private static QrRenderOption CreateOption(byte body, QrColorType backgroundType, bool includeEyes)
    {
        var option = new QrRenderOption(257) { Body = body, QuietZone = 24 };
        option.Colors.BackgroundType = backgroundType;
        option.Colors.Gradient = Color.FromArgb(255, 0, 0, 255);
        option.Eyes.HasGradient = includeEyes;
        return option;
    }

    private static (string Svg, int BoxSize) Render(QrRenderOption option, string payload, bool reusable)
    {
        LicenseManager.SetLicense(LicenseType.OpenSource);
        using var data = QRCodeGenerator.GenerateQrCode(payload, QRCodeGenerator.ECCLevel.M);
        var repository = new StaticResourceRepository(new LogoLoader(new StaticLogoRepository()));
        using var renderer = new SvgQrCode(repository) { UseReusableShapeDefinitions = reusable };
        renderer.SetQRCodeData(data);
        return renderer.GetGraphic(option);
    }

    private static byte[] RasterizeWithSkia(string svg, int size)
    {
        using var svgImage = new SKSvg();
        using var bitmap = new SKBitmap(size, size, SKColorType.Bgra8888, SKAlphaType.Premul);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.Transparent);
        canvas.DrawPicture(svgImage.FromSvg(svg)!);
        return bitmap.Bytes;
    }

    private static string? DecodeSvg(string svg)
    {
        var size = BitmapSize(svg);
        using var svgImage = new SKSvg();
        using var bitmap = new SKBitmap(size, size, SKColorType.Bgra8888, SKAlphaType.Opaque);
        using var canvas = new SKCanvas(bitmap);
        canvas.DrawPicture(svgImage.FromSvg(svg)!);

        var result = new BarcodeReaderGeneric().Decode(bitmap.Bytes, bitmap.Width, bitmap.Height,
            RGBLuminanceSource.BitmapFormat.BGRA32);
        return result?.Text;
    }

    private static int BitmapSize(string svg)
        => (int)Math.Ceiling((double)XElement.Parse(svg).Attribute("width")!);

    private static List<string> GetIds(string svg)
        => XElement.Parse(svg).Descendants().Select(e => (string?)e.Attribute("id")).OfType<string>().ToList();

    private static List<string> GetReferences(string svg)
        => XElement.Parse(svg).Descendants()
            .SelectMany(e => e.Attributes())
            .SelectMany(a => Regex.Matches(a.Value, @"url\(#([^)]+)\)").Select(m => m.Groups[1].Value)
                .Concat(a.Name.Namespace == XLink && a.Name.LocalName == "href"
                    ? new[] { a.Value.TrimStart('#') }
                    : Array.Empty<string>()))
            .ToList();

    private static bool HasGeneratedId(XElement element, string name)
        => ((string?)element.Attribute("id")) is { } id && id.StartsWith(name + "-", StringComparison.Ordinal);

    private static string NormalizeGeneratedIds(string svg)
        => Regex.Replace(svg, @"([A-Za-z][A-Za-z0-9]*)-[0-9a-f]{32}", "$1-<renderId>");

    private sealed class TempDirectory : IDisposable
    {
        private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory("qrrender-reusable-");

        public string Path => _directory.FullName;

        public void Dispose()
        {
            if (_directory.Exists)
                _directory.Delete(true);
        }
    }
}
