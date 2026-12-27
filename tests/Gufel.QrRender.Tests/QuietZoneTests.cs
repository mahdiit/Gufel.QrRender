using System.Globalization;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Gufel.QrRender.Models;
using Gufel.QrRender.Providers;
using Gufel.QrRender.Providers.License;
using Gufel.QrRender.Providers.Storage;
using QRCoder;
using SkiaSharp;
using Svg.Skia;
using Xunit;
using ZXing;

namespace Gufel.QrRender.Tests;

[Collection("QrRender")]
public class QuietZoneTests
{
    private const string ShortPayload = "https://github.com/mahdiit";
    private static readonly string DensePayload =
        string.Concat(Enumerable.Repeat("https://example.com/qr/", 30));
    private static readonly XNamespace Svg = "http://www.w3.org/2000/svg";
    private static readonly XNamespace XLink = "http://www.w3.org/1999/xlink";

    public static TheoryData<string, int, int, byte> ModuleMarginCases => new()
    {
        { ShortPayload, 256, 4, 0 },
        { ShortPayload, 512, 4, 6 },
        { ShortPayload, 300, 6, 0 },
        { DensePayload, 512, 4, 0 },
        { DensePayload, 1024, 4, 6 },
        { DensePayload, 700, 6, 0 }
    };

    public static TheoryData<string, int, int, byte> ExplicitPixelCases => new()
    {
        { ShortPayload, 256, 0, 0 },
        { ShortPayload, 512, 12, 6 },
        { DensePayload, 700, 60, 0 }
    };

    public static TheoryData<string, int, byte> DecodeCases => new()
    {
        { ShortPayload, 512, 0 },
        { ShortPayload, 512, 6 },
        { DensePayload, 1024, 0 },
        { DensePayload, 1024, 6 }
    };

    [Theory]
    [MemberData(nameof(ModuleMarginCases))]
    public void ModuleQuietZoneStaysConsistentAcrossPayloadsSizesAndBodyStyles(
        string payload, int boxSize, int quietZoneModules, byte body)
    {
        using var data = QRCodeGenerator.GenerateQrCode(payload, QRCodeGenerator.ECCLevel.M);
        var moduleCount = data.ModuleMatrix.Count - 8;
        var option = new QrRenderOption(boxSize)
        {
            Body = body,
            QuietZoneModules = quietZoneModules
        };

        Assert.False(option.HasExplicitQuietZone);
        var (svg, returnedSize) = Render(option, data);

        var moduleSize = boxSize / (double)moduleCount;
        var expectedMargin = quietZoneModules * moduleSize;
        Assert.Equal(boxSize, returnedSize);
        Assert.Equal(expectedMargin, option.ResolveQuietZone(moduleCount), 10);
        Assert.Equal(boxSize + expectedMargin * 2, option.ResolveViewWidth(moduleCount), 10);

        var geometry = AssertGeometry(svg, boxSize, expectedMargin);
        Assert.Equal(quietZoneModules, geometry.Margin / moduleSize, 10);
        AssertContentFitsGrid(svg, boxSize, moduleSize);
        AssertRasterMargins(svg, geometry);
    }

    [Theory]
    [MemberData(nameof(ExplicitPixelCases))]
    public void ExplicitPixelQuietZoneOverridesModuleMarginIncludingZero(
        string payload, int boxSize, int quietZone, byte body)
    {
        using var data = QRCodeGenerator.GenerateQrCode(payload, QRCodeGenerator.ECCLevel.M);
        var moduleCount = data.ModuleMatrix.Count - 8;
        var option = new QrRenderOption(boxSize)
        {
            Body = body,
            QuietZoneModules = 9,
            QuietZone = quietZone
        };

        Assert.True(option.HasExplicitQuietZone);
        Assert.Equal(quietZone, option.QuietZone);
        Assert.Equal(quietZone, option.ResolveQuietZone(moduleCount), 10);

        var (svg, returnedSize) = Render(option, data);

        Assert.Equal(boxSize, returnedSize);
        var geometry = AssertGeometry(svg, boxSize, quietZone);
        Assert.Equal(boxSize + quietZone * 2, geometry.ViewWidth, 10);
        AssertContentFitsGrid(svg, boxSize, boxSize / (double)moduleCount);
        if (quietZone > 0)
            AssertRasterMargins(svg, geometry);
        else
            Assert.Equal(boxSize, geometry.ViewWidth, 10);
    }

    [Theory]
    [MemberData(nameof(DecodeCases))]
    public void ModuleQuietZoneRepresentativeOutputsDecode(string payload, int boxSize, byte body)
    {
        var option = new QrRenderOption(boxSize) { Body = body };
        var (svg, _) = Render(option, payload);

        Assert.Equal(payload, DecodeSvg(svg));
    }

    [Theory]
    [InlineData(12, false)]
    [InlineData(60, true)]
    [InlineData(400, true)]
    public void ExplicitPositivePixelMarginDecodes(int quietZone, bool includeBodyStyle)
    {
        var option = new QrRenderOption(600)
        {
            Body = includeBodyStyle ? (byte)6 : (byte)0,
            QuietZone = quietZone
        };
        var (svg, _) = Render(option, DensePayload);

        Assert.Equal(DensePayload, DecodeSvg(svg));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(-10)]
    public void NegativeQuietZoneModulesIsRejected(int quietZoneModules)
    {
        var option = new QrRenderOption(128) { QuietZoneModules = quietZoneModules };

        var error = Assert.Throws<ArgumentOutOfRangeException>("QuietZoneModules", () => Render(option));

        Assert.Contains("QuietZoneModules", error.Message);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void ResolveQuietZoneRejectsNonPositiveModuleCount(int moduleCount)
    {
        var option = new QrRenderOption(128);

        Assert.Throws<ArgumentOutOfRangeException>(nameof(moduleCount), () => option.ResolveQuietZone(moduleCount));
    }

    [Fact]
    public void ZeroQuietZoneModulesRemovesTheAutomaticMargin()
    {
        var option = new QrRenderOption(512) { QuietZoneModules = 0 };

        var (svg, _) = Render(option);
        var geometry = AssertGeometry(svg, 512, 0);

        Assert.Equal(512, geometry.ViewWidth, 10);
        Assert.Equal("translate(0,0)", (string?)XElement.Parse(svg).Element(Svg + "g")!.Attribute("transform"));
    }

    private static (double ViewWidth, double Margin, double Left, double Right, double Top, double Bottom) AssertGeometry(
        string svg, int boxSize, double expectedMargin)
    {
        var root = XElement.Parse(svg);
        var width = ParseInvariant((string)root.Attribute("width")!);
        var height = ParseInvariant((string)root.Attribute("height")!);
        var viewBox = ((string)root.Attribute("viewBox")!)
            .Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Select(ParseInvariant)
            .ToArray();

        Assert.Equal(4, viewBox.Length);
        Assert.Equal(width, height, 10);
        Assert.Equal(0, viewBox[0], 10);
        Assert.Equal(0, viewBox[1], 10);
        Assert.Equal(width, viewBox[2], 10);
        Assert.Equal(width, viewBox[3], 10);

        var background = root.Element(Svg + "rect")!;
        Assert.Equal(0, ParseInvariant((string)background.Attribute("x")!), 10);
        Assert.Equal(0, ParseInvariant((string)background.Attribute("y")!), 10);
        Assert.Equal(width, ParseInvariant((string)background.Attribute("width")!), 10);
        Assert.Equal(width, ParseInvariant((string)background.Attribute("height")!), 10);

        var mainLayer = root.Element(Svg + "g")!;
        var transform = Regex.Match((string)mainLayer.Attribute("transform")!,
            @"^translate\(([^,]+),([^)]+)\)$");
        Assert.True(transform.Success, $"Unexpected MainGraphicLayer transform: {(string?)mainLayer.Attribute("transform")}");

        var translateX = ParseInvariant(transform.Groups[1].Value);
        var translateY = ParseInvariant(transform.Groups[2].Value);
        var left = translateX;
        var top = translateY;
        var right = width - (translateX + boxSize);
        var bottom = width - (translateY + boxSize);

        Assert.Equal(expectedMargin, left, 10);
        Assert.Equal(expectedMargin, top, 10);
        Assert.Equal(expectedMargin, right, 10);
        Assert.Equal(expectedMargin, bottom, 10);
        Assert.Equal(boxSize + expectedMargin * 2, width, 10);

        return (width, expectedMargin, left, right, top, bottom);
    }

    private static void AssertContentFitsGrid(string svg, int boxSize, double moduleSize)
    {
        var root = XElement.Parse(svg);
        var mainLayer = root.Element(Svg + "g")!;
        var pixelLayer = mainLayer.Descendants(Svg + "g").Single(g => HasGeneratedId(g, "PixelLayer"));
        var rects = pixelLayer.Elements(Svg + "rect").ToArray();
        var uses = pixelLayer.Elements(Svg + "use").ToArray();

        Assert.True(rects.Length > 0 ^ uses.Length > 0);
        foreach (var rect in rects)
        {
            var x = ParseInvariant((string)rect.Attribute("x")!);
            var y = ParseInvariant((string)rect.Attribute("y")!);
            var width = ParseInvariant((string)rect.Attribute("width")!);
            var height = ParseInvariant((string)rect.Attribute("height")!);
            Assert.Equal(moduleSize, width, 10);
            Assert.Equal(moduleSize, height, 10);
            Assert.InRange(x, 0, boxSize);
            Assert.InRange(y, 0, boxSize);
            Assert.True(x + width <= boxSize + 1e-9, $"Module at x={x} width={width} overflows {boxSize}.");
            Assert.True(y + height <= boxSize + 1e-9, $"Module at y={y} height={height} overflows {boxSize}.");
        }

        foreach (var use in uses)
        {
            var transform = Regex.Match((string)use.Attribute("transform")!,
                @"^translate\(([^,]+),([^)]+)\) scale\(([^,]+), ([^)]+)\)$");
            Assert.True(transform.Success, $"Unexpected module transform: {(string?)use.Attribute("transform")}");
            var x = ParseInvariant(transform.Groups[1].Value);
            var y = ParseInvariant(transform.Groups[2].Value);
            Assert.InRange(x, 0, boxSize);
            Assert.InRange(y, 0, boxSize);
            Assert.True(x + moduleSize <= boxSize + 1e-9, $"Module at x={x} overflows {boxSize}.");
            Assert.True(y + moduleSize <= boxSize + 1e-9, $"Module at y={y} overflows {boxSize}.");
            Assert.StartsWith("#qrbody-", (string?)use.Attribute(XLink + "href"));
        }
    }

    private static void AssertRasterMargins(
        string svg,
        (double ViewWidth, double Margin, double Left, double Right, double Top, double Bottom) geometry)
    {
        var size = (int)Math.Ceiling(geometry.ViewWidth);
        using var image = new SKSvg();
        using var bitmap = new SKBitmap(size, size, SKColorType.Bgra8888, SKAlphaType.Opaque);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.White);
        canvas.DrawPicture(image.FromSvg(svg)!);

        var minX = int.MaxValue;
        var maxX = int.MinValue;
        var minY = int.MaxValue;
        var maxY = int.MinValue;
        for (var y = 0; y < bitmap.Height; y++)
        for (var x = 0; x < bitmap.Width; x++)
        {
            var color = bitmap.GetPixel(x, y);
            if (color.Red >= 128 && color.Green >= 128 && color.Blue >= 128)
                continue;

            minX = Math.Min(minX, x);
            maxX = Math.Max(maxX, x);
            minY = Math.Min(minY, y);
            maxY = Math.Max(maxY, y);
        }

        Assert.NotEqual(int.MaxValue, minX);
        Assert.InRange(minX, geometry.Margin - 1.5, geometry.Margin + 1.5);
        Assert.InRange(minY, geometry.Margin - 1.5, geometry.Margin + 1.5);
        Assert.InRange(geometry.ViewWidth - 1 - maxX, geometry.Margin - 2, geometry.Margin + 1.5);
        Assert.InRange(geometry.ViewWidth - 1 - maxY, geometry.Margin - 2, geometry.Margin + 1.5);
        Assert.True(maxX < bitmap.Width && maxY < bitmap.Height, "Rendered content was clipped by the viewport.");
    }

    private static string? DecodeSvg(string svg)
    {
        var root = XElement.Parse(svg);
        var width = ParseInvariant((string)root.Attribute("width")!);
        var height = ParseInvariant((string)root.Attribute("height")!);
        var size = (int)Math.Ceiling(Math.Max(width, height));
        using var image = new SKSvg();
        using var bitmap = new SKBitmap(size, size, SKColorType.Bgra8888, SKAlphaType.Opaque);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.White);
        canvas.DrawPicture(image.FromSvg(svg)!);

        var result = new BarcodeReaderGeneric().Decode(bitmap.Bytes, bitmap.Width, bitmap.Height,
            RGBLuminanceSource.BitmapFormat.BGRA32);
        return result?.Text;
    }

    private static (string Svg, int BoxSize) Render(QrRenderOption option, string payload = ShortPayload)
    {
        using var data = QRCodeGenerator.GenerateQrCode(payload, QRCodeGenerator.ECCLevel.M);
        return Render(option, data);
    }

    private static (string Svg, int BoxSize) Render(QrRenderOption option, QRCodeData data)
    {
        LicenseManager.SetLicense(LicenseType.OpenSource);
        using var renderer = new SvgQrCode(new StaticResourceRepository(new LogoLoader(new StaticLogoRepository())));
        renderer.SetQRCodeData(data);
        return renderer.GetGraphic(option);
    }

    private static bool HasGeneratedId(XElement element, string name)
        => ((string?)element.Attribute("id")) is { } id && id.StartsWith(name + "-", StringComparison.Ordinal);

    private static double ParseInvariant(string value)
        => double.Parse(value, NumberStyles.Float, CultureInfo.InvariantCulture);
}
