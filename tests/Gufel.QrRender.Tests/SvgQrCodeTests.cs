using System.Drawing;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Gufel.QrRender.Models;
using Gufel.QrRender.Models.Storage;
using Gufel.QrRender.Models.Storage.Model;
using Gufel.QrRender.Providers;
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
public class SvgQrCodeTests
{
    private static readonly XNamespace Svg = "http://www.w3.org/2000/svg";
    private const string Payload = "https://github.com/mahdiit";

    [Fact]
    public void FractionalModulesFitBetweenEqualMargins()
    {
        var option = new QrRenderOption(128);
        var (svg, size) = Render(option);
        var moduleCount = ModuleCountFor(Payload);
        var margin = option.ResolveQuietZone(moduleCount);
        var viewWidth = option.ResolveViewWidth(moduleCount);
        var root = XElement.Parse(svg);
        var background = root.Element(Svg + "rect")!;
        var layer = root.Element(Svg + "g")!;
        var body = layer.Elements().Single(g => HasGeneratedId(g, "PixelLayer"));
        var pixels = body.Elements(Svg + "rect");

        Assert.Equal(128, size);
        Assert.Equal(4, option.QuietZoneModules);
        Assert.Equal(20.48, margin, 10);
        Assert.Equal(168.96, viewWidth, 10);
        Assert.Equal(viewWidth, (double)root.Attribute("width")!, 10);
        Assert.Equal(viewWidth, (double)root.Attribute("height")!, 10);
        Assert.Equal($"0 0 {viewWidth.ToString(CultureInfo.InvariantCulture)} {viewWidth.ToString(CultureInfo.InvariantCulture)}",
            (string?)root.Attribute("viewBox"));
        Assert.Equal(viewWidth, (double)background.Attribute("width")!, 10);
        Assert.Equal(viewWidth, (double)background.Attribute("height")!, 10);
        Assert.Equal($"translate({margin.ToString(CultureInfo.InvariantCulture)},{margin.ToString(CultureInfo.InvariantCulture)})",
            (string?)layer.Attribute("transform"));
        Assert.Equal(5.12, (double)pixels.First().Attribute("width")!, 10);
        Assert.Equal(128, pixels.Max(p => (double)p.Attribute("x")! + (double)p.Attribute("width")!), 10);
        Assert.Equal(128, pixels.Max(p => (double)p.Attribute("y")! + (double)p.Attribute("height")!), 10);
    }

    [Fact]
    public void NullResourceRepositoryIsRejectedAtConstruction()
    {
        var error = Assert.Throws<ArgumentNullException>("storage", () => new SvgQrCode(null!));

        Assert.Equal("storage", error.ParamName);
    }

    [Fact]
    public void ValidResourceRepositoryRendersThroughBothOverloads()
    {
        LicenseManager.SetLicense(LicenseType.OpenSource);
        using var data = QRCodeGenerator.GenerateQrCode(Payload, QRCodeGenerator.ECCLevel.M);
        using var renderer = new SvgQrCode(new StaticResourceRepository(new LogoLoader(new StaticLogoRepository())));
        renderer.SetQRCodeData(data);

        var byTemplate = renderer.GetGraphic(1);
        var byOption = renderer.GetGraphic(new QrRenderOption(128));

        Assert.Equal(2000, byTemplate.BoxSize);
        Assert.Equal(Payload, DecodeSvg(byTemplate.SvgContent));
        Assert.Equal(128, byOption.BoxSize);
        Assert.Equal(Payload, DecodeSvg(byOption.SvgContent));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(-512)]
    public void NonPositiveBoxSizeFromConstructorIsRejected(int boxSize)
    {
        var error = Assert.Throws<ArgumentOutOfRangeException>("BoxSize",
            () => Render(new QrRenderOption(boxSize)));

        Assert.Contains("BoxSize", error.Message);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(-512)]
    public void NonPositiveBoxSizeFromInitializerIsRejected(int boxSize)
    {
        var error = Assert.Throws<ArgumentOutOfRangeException>("BoxSize",
            () => Render(new QrRenderOption { BoxSize = boxSize }));

        Assert.Contains("BoxSize", error.Message);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(-50)]
    public void NegativeQuietZoneIsRejected(int quietZone)
    {
        var error = Assert.Throws<ArgumentOutOfRangeException>("QuietZone",
            () => Render(new QrRenderOption(128) { QuietZone = quietZone }));

        Assert.Contains("QuietZone", error.Message);
    }

    [Fact]
    public void ExplicitZeroQuietZoneIsAllowed()
    {
        var option = new QrRenderOption(128) { QuietZone = 0 };
        var (svg, size) = Render(option);
        var root = XElement.Parse(svg);

        Assert.Equal(128, size);
        Assert.Equal("128", (string?)root.Attribute("width"));
        Assert.Equal("0 0 128 128", (string?)root.Attribute("viewBox"));
        Assert.Equal("translate(0,0)", (string?)root.Element(Svg + "g")!.Attribute("transform"));
    }

    [Fact]
    public void ValidBoxSizeAndQuietZoneRender()
    {
        var option = new QrRenderOption(200) { QuietZone = 27 };
        var (svg, size) = Render(option);
        var root = XElement.Parse(svg);

        Assert.Equal(200, size);
        Assert.Equal("254", (string?)root.Attribute("width"));
        Assert.Equal("0 0 254 254", (string?)root.Attribute("viewBox"));
        Assert.Equal("translate(27,27)", (string?)root.Element(Svg + "g")!.Attribute("transform"));
    }

    [Theory]
    [InlineData(120, 60, 25.8, 12.9, 51.6, 58.05)]
    [InlineData(60, 120, 12.9, 25.8, 58.05, 51.6)]
    [InlineData(120, 120, 25.8, 25.8, 51.6, 51.6)]
    public void RasterLogoPreservesAspectRatioInsideCenteredLogoBounds(
        int logoWidth, int logoHeight, double expectedWidth, double expectedHeight, double expectedX, double expectedY)
    {
        using var logo = new SKBitmap(logoWidth, logoHeight);
        logo.Erase(SKColors.Red);
        using var png = logo.Encode(SKEncodedImageFormat.Png, 100);
        var option = new QrRenderOption(129)
        {
            Logo = new QrLogo
            {
                Data = "data:image/png;base64," + Convert.ToBase64String(png.AsSpan()),
                LogoSize = new SizeF(logo.Width, logo.Height)
            }
        };
        var root = XElement.Parse(Render(option).SvgContent);
        var image = Assert.Single(root.Descendants(Svg + "image"));
        Assert.Equal(FormattableString.Invariant($"translate({expectedX},{expectedY})"), (string?)image.Parent!.Attribute("transform"));
        Assert.Equal(expectedWidth, (double)image.Attribute("width")!, 10);
        Assert.Equal(expectedHeight, (double)image.Attribute("height")!, 10);
        Assert.Equal("xMidYMid meet", (string?)image.Attribute("preserveAspectRatio"));
    }

    [Fact]
    public void SvgLogoWithNonZeroViewBoxOriginRendersInSameBounds()
    {
        const string zeroOrigin = "<svg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 24 24'><rect width='24' height='24' fill='#ff0000' /></svg>";
        const string nonzeroOrigin = "<svg xmlns='http://www.w3.org/2000/svg' viewBox='10 20 24 24'><rect x='10' y='20' width='24' height='24' fill='#ff0000' /></svg>";
        const string commaOrigin = "<svg xmlns='http://www.w3.org/2000/svg' viewBox='10,20,24,24'><rect x='10' y='20' width='24' height='24' fill='#ff0000' /></svg>";

        var zeroBounds = RedBounds(RenderSvgLogo(zeroOrigin));
        var nonzeroBounds = RedBounds(RenderSvgLogo(nonzeroOrigin));
        var commaBounds = RedBounds(RenderSvgLogo(commaOrigin));

        Assert.InRange(zeroBounds.MaxX - zeroBounds.MinX + 1, 25, 27);
        Assert.InRange(zeroBounds.MaxY - zeroBounds.MinY + 1, 25, 27);
        Assert.Equal(zeroBounds, nonzeroBounds);
        Assert.Equal(zeroBounds, commaBounds);
    }

    [Fact]
    public void RasterLogoWithoutDimensionsUsesCenteredLogoBox()
    {
        const int boxSize = 129;
        var option = new QrRenderOption(boxSize)
        {
            Logo = new QrLogo
            {
                Data = "data:image/png;base64,AAAA",
                IsSvg = false,
                LogoSize = SizeF.Empty
            }
        };

        var root = XElement.Parse(Render(option).SvgContent);
        var image = Assert.Single(root.Descendants(Svg + "image"));
        const double expectedLogoBoxSize = boxSize * 0.20;
        const double expectedPosition = (boxSize - expectedLogoBoxSize) / 2;

        Assert.Equal(FormattableString.Invariant($"translate({expectedPosition},{expectedPosition})"),
            (string?)image.Parent!.Attribute("transform"));
        Assert.Equal(expectedLogoBoxSize, (double)image.Attribute("width")!, 10);
        Assert.Equal(expectedLogoBoxSize, (double)image.Attribute("height")!, 10);
    }

    [Fact]
    public void ReusableBodyGraphicWithTopLeftTransformIsApplied()
    {
        LicenseManager.SetLicense(LicenseType.OpenSource);
        var bodyGraphics = Enumerable.Range(0, 16)
            .Select(bits => new GraphicDataItem
            {
                GraphicTypeCode = (byte)QrGraphicType.Body,
                GraphicID = $"50-{Convert.ToString(bits, 2).PadLeft(4, '0')}",
                GraphicData = "<rect width='100' height='100' />",
                GraphicSize = 100,
                TopLeft = "rotate(90 50 50)"
            });
        var eyeGraphics = new[]
        {
            new GraphicDataItem
            {
                GraphicTypeCode = (byte)QrGraphicType.Frame,
                GraphicID = "0",
                GraphicData = "<rect width='100' height='100' />",
                GraphicSize = 100
            },
            new GraphicDataItem
            {
                GraphicTypeCode = (byte)QrGraphicType.Ball,
                GraphicID = "0",
                GraphicData = "<rect width='100' height='100' />",
                GraphicSize = 100
            }
        };
        var graphics = Enumerable.Concat(eyeGraphics, bodyGraphics).ToArray();
        var repository = new StaticResourceRepository(
            new LogoLoader(new StaticLogoRepository()), graphics, []);
        using var data = QRCodeGenerator.GenerateQrCode(Payload, QRCodeGenerator.ECCLevel.M);
        using var renderer = new SvgQrCode(repository);
        renderer.SetQRCodeData(data);

        var svg = renderer.GetGraphic(new QrRenderOption(129) { Body = 50 }).SvgContent;

        Assert.Contains("<g id=\"qrbody-", svg);
        Assert.Contains("transform=\"rotate(90 50 50)\"", svg);
        Assert.Contains("<use xlink:href=\"#qrbody-", svg);
    }

    private static string RenderSvgLogo(string svgContent)
    {
        var loader = new LogoLoader(new SvgContentRepository(svgContent));
        var logo = loader.Load("logo.svg");
        Assert.NotNull(logo);
        return Render(new QrRenderOption(129) { Logo = logo }).SvgContent;
    }

    private static (int MinX, int MaxX, int MinY, int MaxY) RedBounds(string svg)
    {
        var size = BitmapSize(svg);
        using var image = new SKSvg();
        using var bitmap = new SKBitmap(size, size, SKColorType.Bgra8888, SKAlphaType.Opaque);
        using var canvas = new SKCanvas(bitmap);
        canvas.DrawPicture(image.FromSvg(svg)!);

        var redPixels = new List<(int X, int Y)>();
        for (var y = 0; y < bitmap.Height; y++)
        for (var x = 0; x < bitmap.Width; x++)
        {
            var color = bitmap.GetPixel(x, y);
            if (color.Red > 200 && color.Green < 50 && color.Blue < 50)
                redPixels.Add((x, y));
        }

        Assert.NotEmpty(redPixels);
        return (redPixels.Min(p => p.X), redPixels.Max(p => p.X), redPixels.Min(p => p.Y), redPixels.Max(p => p.Y));
    }

    private sealed class SvgContentRepository(string content) : ILogoRepository
    {
        public (byte[] Content, bool IsSvg) Load(string name) => (System.Text.Encoding.UTF8.GetBytes(content), true);
    }

    [Fact]
    public void RectangularRasterLogoExportsToPngWithPreservedAspectRatio()
    {
        using var logo = new SKBitmap(120, 60);
        logo.Erase(SKColors.Red);
        using var png = logo.Encode(SKEncodedImageFormat.Png, 100);
        var option = new QrRenderOption(129)
        {
            Logo = new QrLogo
            {
                Data = "data:image/png;base64," + Convert.ToBase64String(png.AsSpan()),
                LogoSize = new SizeF(logo.Width, logo.Height)
            }
        };
        var moduleCount = ModuleCountFor(Payload);
        var viewWidth = Convert.ToInt32(option.ResolveViewWidth(moduleCount));
        var (svg, _) = Render(option);
        var tempDir = Directory.CreateTempSubdirectory("qrrender-logo-");
        try
        {
            var svgPath = Path.Combine(tempDir.FullName, "qr.svg");
            var pngPath = Path.Combine(tempDir.FullName, "qr.png");
            File.WriteAllText(svgPath, svg);

            SkiaSharpExport.SvgToPng(svgPath, pngPath);

            using var exported = SKBitmap.Decode(pngPath);
            Assert.Equal(viewWidth, exported.Width);
            Assert.Equal(viewWidth, exported.Height);

            var redPixels = new List<(int X, int Y)>();
            for (var y = 0; y < exported.Height; y++)
            for (var x = 0; x < exported.Width; x++)
            {
                var color = exported.GetPixel(x, y);
                if (color.Red > 200 && color.Green < 50 && color.Blue < 50)
                    redPixels.Add((x, y));
            }

            Assert.NotEmpty(redPixels);
            var minX = redPixels.Min(p => p.X);
            var maxX = redPixels.Max(p => p.X);
            var minY = redPixels.Min(p => p.Y);
            var maxY = redPixels.Max(p => p.Y);
            Assert.InRange(maxX - minX + 1, 25, 27);
            Assert.InRange(maxY - minY + 1, 12, 14);
            var expectedCenter = option.ResolveQuietZone(moduleCount) + option.BoxSize / 2.0;
            Assert.InRange((minX + maxX) / 2.0, expectedCenter - 1, expectedCenter + 1);
            Assert.InRange((minY + maxY) / 2.0, expectedCenter - 1, expectedCenter + 1);
        }
        finally
        {
            tempDir.Delete(true);
        }
    }

    [Theory]
    [InlineData(128, 0)]
    [InlineData(200, 80)]
    [InlineData(512, 300)]
    [InlineData(2000, 1500)]
    public void RenderedQrDecodesAtRequestedSize(int size, int extraCharacters)
    {
        var payload = Payload + new string('a', extraCharacters);
        var option = new QrRenderOption(size) { QuietZone = Convert.ToInt32(Math.Floor(size * 0.07)) };
        var (svg, boxSize) = Render(option, payload);
        using var image = new SKSvg();
        using var bitmap = new SKBitmap(option.ViewWidth, option.ViewWidth, SKColorType.Bgra8888, SKAlphaType.Opaque);
        using var canvas = new SKCanvas(bitmap);
        canvas.DrawPicture(image.FromSvg(svg)!);

        var result = new BarcodeReaderGeneric().Decode(bitmap.Bytes, bitmap.Width, bitmap.Height,
            RGBLuminanceSource.BitmapFormat.BGRA32);
        Assert.Equal(payload, result?.Text);
        Assert.Equal(size, boxSize);

        var margin = option.QuietZone;
        var axis = Enumerable.Range(0, option.ViewWidth);
        var top = axis.Where(x => bitmap.GetPixel(x, margin).Red < 128);
        var left = axis.Where(y => bitmap.GetPixel(margin, y).Red < 128);
        Assert.Equal((margin, margin + size - 1), (top.First(), top.Last()));
        Assert.Equal((margin, margin + size - 1), (left.First(), left.Last()));
    }

    [Fact]
    public void BodyStyle2VariantsStayInsideTheirCell()
    {
        var repository = new StaticResourceRepository(new LogoLoader(new StaticLogoRepository()));
        foreach (var id in Enumerable.Range(0, 16).Select(i => Convert.ToString(i, 2).PadLeft(4, '0')))
        {
            var graphic = repository.GetGraphic("2-" + id, QrGraphicType.Body);
            var circle = XElement.Parse(graphic.GraphicData);
            var cx = (double)circle.Attribute("cx")!;
            var cy = (double)circle.Attribute("cy")!;
            var radius = (double)circle.Attribute("r")!;

            Assert.Equal(30, cx);
            Assert.Equal(30, cy);
            Assert.InRange(radius, 0, 30);
            Assert.True(cx - radius >= 0 && cx + radius <= graphic.GraphicSize,
                $"Body 2-{id} overflows the cell horizontally.");
            Assert.True(cy - radius >= 0 && cy + radius <= graphic.GraphicSize,
                $"Body 2-{id} overflows the cell vertically.");
        }
    }

    [Fact]
    public void BodyStyle2DecodesWithoutLogo()
    {
        var option = new QrRenderOption(2000)
        {
            Body = 2,
            QuietZone = 400
        };
        var (svg, _) = Render(option);

        Assert.Equal(Payload, DecodeSvg(svg));
    }

    [Fact]
    public void Template15DecodesToOriginalPayload()
    {
        LicenseManager.SetLicense(LicenseType.OpenSource);
        using var data = QRCodeGenerator.GenerateQrCode(Payload, QRCodeGenerator.ECCLevel.M);
        using var renderer = new SvgQrCode(new StaticResourceRepository(new LogoLoader(new StaticLogoRepository())));
        renderer.SetQRCodeData(data);

        var (svg, _) = renderer.GetGraphic(15);

        Assert.Equal(Payload, DecodeSvg(svg));
    }

    [Theory]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    [InlineData(8)]
    [InlineData(15)]
    [InlineData(19)]
    public void LogoPresetsDecodeToOriginalPayload(int templateId)
    {
        LicenseManager.SetLicense(LicenseType.OpenSource);
        using var data = QRCodeGenerator.GenerateQrCode(Payload, QRCodeGenerator.ECCLevel.M);
        using var renderer = new SvgQrCode(new StaticResourceRepository(new LogoLoader(new StaticLogoRepository())));
        renderer.SetQRCodeData(data);

        var (svg, _) = renderer.GetGraphic(templateId);

        Assert.Equal(Payload, DecodeSvg(svg));
    }

    [Theory]
    [InlineData(Payload, QRCodeGenerator.ECCLevel.M)]
    [InlineData(Payload, QRCodeGenerator.ECCLevel.H)]
    [InlineData("https://example.com", QRCodeGenerator.ECCLevel.M)]
    [InlineData("https://example.com", QRCodeGenerator.ECCLevel.H)]
    public void Template6DecodesToOriginalPayload(string payload, QRCodeGenerator.ECCLevel ecc)
    {
        LicenseManager.SetLicense(LicenseType.OpenSource);
        using var data = QRCodeGenerator.GenerateQrCode(payload, ecc);
        using var renderer = new SvgQrCode(new StaticResourceRepository(new LogoLoader(new StaticLogoRepository())));
        renderer.SetQRCodeData(data);

        var (svg, _) = renderer.GetGraphic(6);

        Assert.Equal(payload, DecodeSvg(svg));
    }

    [Theory]
    [InlineData("bitcoin.svg")]
    [InlineData("facebook.svg")]
    [InlineData("instagram.svg")]
    [InlineData("like.svg")]
    [InlineData("linkedin.svg")]
    [InlineData("twitter.svg")]
    [InlineData("youtube.svg")]
    public void EmbeddedLogoProducesParseableQrSvg(string logoName)
    {
        var logo = new LogoLoader(new StaticLogoRepository()).Load(logoName);
        Assert.NotNull(logo);
        var option = new QrRenderOption(129) { Logo = logo };

        var (svg, _) = Render(option);

        var document = XDocument.Parse(svg);
        Assert.Contains(document.Descendants(Svg + "g"), g => g.Attribute("transform") != null);
    }

    [Theory]
    [InlineData(0f, 24f)]
    [InlineData(24f, 0f)]
    [InlineData(-24f, 24f)]
    [InlineData(24f, -24f)]
    [InlineData(float.NaN, 24f)]
    [InlineData(24f, float.NaN)]
    [InlineData(float.PositiveInfinity, 24f)]
    [InlineData(24f, float.NegativeInfinity)]
    public void SvgLogoWithInvalidDimensionsIsRejected(float width, float height)
    {
        var option = new QrRenderOption(129)
        {
            Logo = new QrLogo
            {
                IsSvg = true,
                Data = "<path id=\"mark\" />",
                LogoSize = new SizeF(width, height)
            }
        };

        var error = Assert.Throws<ArgumentException>("option", () => Render(option));

        Assert.Contains("logo dimensions", error.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void SvgLogoWithPositiveDimensionsRendersScaleFromWidth()
    {
        var option = new QrRenderOption(129)
        {
            Logo = new QrLogo
            {
                IsSvg = true,
                Data = "<path id=\"mark\" />",
                LogoSize = new SizeF(100, 100)
            }
        };

        var root = XElement.Parse(Render(option).SvgContent);
        var mark = root.Descendants(Svg + "path").Single(p => (string?)p.Attribute("id") == "mark");

        Assert.Equal("translate(51.6,51.6) scale(0.258, 0.258)", (string?)mark.Parent!.Attribute("transform"));
    }

    [Fact]
    public void CustomRepositoryTemplateKeysRemainRenderable()
    {
        LicenseManager.SetLicense(LicenseType.OpenSource);
        using var data = QRCodeGenerator.GenerateQrCode(Payload, QRCodeGenerator.ECCLevel.M);
        using var renderer = new SvgQrCode(new CustomTemplateRepository());
        renderer.SetQRCodeData(data);

        var (svg, size) = renderer.GetGraphic(999);

        Assert.Equal(128, size);
        Assert.Equal(Payload, DecodeSvg(svg));
    }

    private sealed class CustomTemplateRepository : IResourceRepository
    {
        private readonly StaticResourceRepository _inner =
            new(new LogoLoader(new StaticLogoRepository()));

        public GraphicDataItem GetGraphic(string id, QrGraphicType graphicType)
            => _inner.GetGraphic(id, graphicType);

        public QrRenderOption GetTemplate(int templateId) => templateId == 999
            ? new QrRenderOption(128) { QuietZone = 8 }
            : throw new KeyNotFoundException($"Custom template {templateId} was not found.");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void FractionalCoordinatesAreCultureIndependent(byte body)
    {
        var option = new QrRenderOption(129)
        {
            Body = body,
            Logo = new QrLogo { IsSvg = true, LogoSize = new SizeF(100, 100), Data = "<path id=\"mark\" />" }
        };
        option.Colors.BackgroundType = QrColorType.LinearGradient;
        option.Colors.Gradient = Color.Blue;
        var original = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            var (svg, _) = Render(option);
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
            Assert.Equal(NormalizeGeneratedIds(svg), NormalizeGeneratedIds(Render(option).SvgContent));

            var document = XElement.Parse(svg);
            var maskFill = document.Descendants(Svg + "rect").Single(r => r.Attribute("mask") != null);
            Assert.Equal(129, (int)maskFill.Attribute("width")!);
            Assert.Equal(129, (int)maskFill.Attribute("height")!);
            var logo = document.Descendants(Svg + "path").Single(p => (string?)p.Attribute("id") == "mark");
            Assert.Equal("translate(51.6,51.6) scale(0.258, 0.258)", (string?)logo.Parent!.Attribute("transform"));
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
        }
    }

    [Theory]
    [InlineData("de-DE")]
    [InlineData("fa-IR")]
    [InlineData("fr-FR")]
    [InlineData("ar-SA")]
    public void AllTemplatesRenderIdenticallyAcrossCultures(string cultureName)
    {
        var originalCulture = CultureInfo.CurrentCulture;
        var originalUiCulture = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            CultureInfo.CurrentUICulture = CultureInfo.InvariantCulture;
            var expected = Enumerable.Range(1, 19).ToDictionary(id => id, id => NormalizeGeneratedIds(RenderTemplate(id)));

            var culture = CultureInfo.GetCultureInfo(cultureName);
            CultureInfo.CurrentCulture = culture;
            CultureInfo.CurrentUICulture = culture;
            foreach (var (templateId, svg) in expected)
            {
                var actual = NormalizeGeneratedIds(RenderTemplate(templateId));
                Assert.True(svg == actual, $"Template {templateId} rendered differently under {cultureName}.");
            }
        }
        finally
        {
            CultureInfo.CurrentCulture = originalCulture;
            CultureInfo.CurrentUICulture = originalUiCulture;
        }
    }

    [Theory]
    [InlineData("de-DE")]
    [InlineData("fa-IR")]
    [InlineData("fr-FR")]
    [InlineData("ar-SA")]
    public void FractionalSvgLogoTransformUsesInvariantCulture(string cultureName)
    {
        var option = new QrRenderOption(129)
        {
            Logo = new QrLogo { IsSvg = true, LogoSize = new SizeF(100, 100), Data = "<path id=\"mark\" />" }
        };
        var originalCulture = CultureInfo.CurrentCulture;
        var originalUiCulture = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            CultureInfo.CurrentUICulture = CultureInfo.InvariantCulture;
            var expected = NormalizeGeneratedIds(Render(option).SvgContent);

            var culture = CultureInfo.GetCultureInfo(cultureName);
            CultureInfo.CurrentCulture = culture;
            CultureInfo.CurrentUICulture = culture;
            var actual = Render(option).SvgContent;

            Assert.Equal(expected, NormalizeGeneratedIds(actual));
            var logo = XElement.Parse(actual).Descendants(Svg + "path").Single(p => (string?)p.Attribute("id") == "mark");
            Assert.Equal("translate(51.6,51.6) scale(0.258, 0.258)", (string?)logo.Parent!.Attribute("transform"));
        }
        finally
        {
            CultureInfo.CurrentCulture = originalCulture;
            CultureInfo.CurrentUICulture = originalUiCulture;
        }
    }

    [Theory]
    [InlineData("de-DE")]
    [InlineData("fa-IR")]
    [InlineData("fr-FR")]
    [InlineData("ar-SA")]
    public void FractionalRasterLogoTransformAndDimensionsUseInvariantCulture(string cultureName)
    {
        using var logo = new SKBitmap(120, 60);
        logo.Erase(SKColors.Red);
        using var png = logo.Encode(SKEncodedImageFormat.Png, 100);
        var option = new QrRenderOption(129)
        {
            Logo = new QrLogo
            {
                Data = "data:image/png;base64," + Convert.ToBase64String(png.AsSpan()),
                LogoSize = new SizeF(logo.Width, logo.Height)
            }
        };
        var originalCulture = CultureInfo.CurrentCulture;
        var originalUiCulture = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            CultureInfo.CurrentUICulture = CultureInfo.InvariantCulture;
            var expected = NormalizeGeneratedIds(Render(option).SvgContent);

            var culture = CultureInfo.GetCultureInfo(cultureName);
            CultureInfo.CurrentCulture = culture;
            CultureInfo.CurrentUICulture = culture;
            var actual = Render(option).SvgContent;

            Assert.Equal(expected, NormalizeGeneratedIds(actual));
            var image = Assert.Single(XElement.Parse(actual).Descendants(Svg + "image"));
            Assert.Equal("translate(51.6,58.05)", (string?)image.Parent!.Attribute("transform"));
            Assert.Equal("25.8", (string?)image.Attribute("width"));
            Assert.Equal("12.9", (string?)image.Attribute("height"));
        }
        finally
        {
            CultureInfo.CurrentCulture = originalCulture;
            CultureInfo.CurrentUICulture = originalUiCulture;
        }
    }

    [Theory]
    [InlineData(QrColorType.LinearGradient, false)]
    [InlineData(QrColorType.LinearGradient, true)]
    [InlineData(QrColorType.RadialGradient, false)]
    [InlineData(QrColorType.RadialGradient, true)]
    public void MissingGradientColorIsRejected(QrColorType type, bool includeEyes)
    {
        var error = Assert.Throws<ArgumentException>("option", () => Render(type, null, includeEyes));
        Assert.Contains("Colors.Gradient", error.Message);
    }

    [Theory]
    [InlineData(3)]
    [InlineData(255)]
    public void UnsupportedBackgroundTypeIsRejected(int backgroundType)
    {
        var option = new QrRenderOption(128);
        option.Colors.BackgroundType = (QrColorType)backgroundType;
        option.Colors.Gradient = Color.Blue;

        var error = Assert.Throws<ArgumentOutOfRangeException>("option", () => Render(option));

        Assert.Contains("BackgroundType", error.Message);
    }

    [Theory]
    [InlineData(QrColorType.LinearGradient, false, "linearGradient")]
    [InlineData(QrColorType.LinearGradient, true, "linearGradient")]
    [InlineData(QrColorType.RadialGradient, false, "radialGradient")]
    [InlineData(QrColorType.RadialGradient, true, "radialGradient")]
    public void GradientCoversBodyAndSelectedEyes(QrColorType type, bool includeEyes, string gradientName)
    {
        var document = XDocument.Parse(Render(type, Color.Blue, includeEyes));
        var gradient = Assert.Single(document.Descendants(Svg + gradientName));
        Assert.Equal("rgb(0, 0, 255)", (string?)gradient.Elements(Svg + "stop").Last().Attribute("stop-color"));

        var mask = Assert.Single(document.Descendants(Svg + "mask"));
        var fill = document.Descendants(Svg + "rect").Single(r => r.Attribute("mask") != null);
        Assert.Equal($"url(#{gradient.Attribute("id")?.Value})", (string?)fill.Attribute("fill"));
        Assert.Equal($"url(#{mask.Attribute("id")?.Value})", (string?)fill.Attribute("mask"));

        XElement Layer(string id) => document.Descendants(Svg + "g").Single(g => HasGeneratedId(g, id));
        Assert.Same(mask, Layer("PixelLayer").Parent);
        Assert.Equal(includeEyes, Layer("EyeFrames").Parent == mask);
        Assert.Equal(includeEyes, Layer("EyeBall").Parent == mask);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void SolidFillUsesBodyColorWithoutMask(bool secondColor, bool includeEyes)
    {
        var document = XDocument.Parse(Render(QrColorType.Solid, secondColor ? Color.Blue : null, includeEyes));
        Assert.Empty(document.Descendants(Svg + "mask"));
        Assert.Empty(document.Descendants(Svg + "linearGradient"));
        Assert.Empty(document.Descendants(Svg + "radialGradient"));
        var body = document.Descendants(Svg + "g").Single(g => HasGeneratedId(g, "PixelLayer"));
        Assert.Equal("rgb(0, 0, 0)", (string?)body.Element(Svg + "rect")?.Attribute("fill"));
    }

    [Theory]
    [InlineData(QrColorType.LinearGradient, false)]
    [InlineData(QrColorType.LinearGradient, true)]
    [InlineData(QrColorType.RadialGradient, false)]
    [InlineData(QrColorType.RadialGradient, true)]
    public void InlineRendersUseDisjointIdsAndLocalGradientReferences(QrColorType type, bool includeEyes)
    {
        var first = XDocument.Parse(Render(type, Color.Red, includeEyes, "https://example.com/first"));
        var second = XDocument.Parse(Render(type, Color.Blue, includeEyes, "https://example.com/second"));

        var firstIds = first.Descendants().Select(e => (string?)e.Attribute("id")).OfType<string>().ToList();
        var secondIds = second.Descendants().Select(e => (string?)e.Attribute("id")).OfType<string>().ToList();

        Assert.NotEmpty(firstIds);
        Assert.Equal(firstIds.Count, firstIds.Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(secondIds.Count, secondIds.Distinct(StringComparer.Ordinal).Count());
        Assert.Empty(firstIds.Intersect(secondIds, StringComparer.Ordinal));

        foreach (var (document, ids, expectedColor) in new[]
                 {
                     (first, firstIds, "rgb(255, 0, 0)"),
                     (second, secondIds, "rgb(0, 0, 255)")
                 })
        {
            var references = document.Descendants()
                .SelectMany(e => e.Attributes())
                .SelectMany(a => Regex.Matches(a.Value, @"url\(#([^)]+)\)").Select(m => m.Groups[1].Value))
                .ToList();
            Assert.NotEmpty(references);
            Assert.All(references, id => Assert.Contains(id, ids));

            var gradientName = type == QrColorType.LinearGradient ? "linearGradient" : "radialGradient";
            var gradient = Assert.Single(document.Descendants(Svg + gradientName));
            Assert.Equal(expectedColor, (string?)gradient.Elements(Svg + "stop").Last().Attribute("stop-color"));
        }
    }

    [Fact]
    public void RootDeclaresAccessibleImageRoleAndTitle()
    {
        var root = XElement.Parse(Render(new QrRenderOption(128)).SvgContent);

        Assert.Equal("img", (string?)root.Attribute("role"));
        Assert.Equal("QR code", root.Element(Svg + "title")?.Value);
    }

    [Fact]
    public void CrispEdgesAreScopedToBodyModules()
    {
        var root = XElement.Parse(RenderTemplate(3));

        Assert.Null(root.Attribute("shape-rendering"));
        var pixelLayer = root.Descendants(Svg + "g").Single(g => HasGeneratedId(g, "PixelLayer"));
        Assert.Equal("crispEdges", (string?)pixelLayer.Attribute("shape-rendering"));
        Assert.All(
            root.Descendants(Svg + "g").Where(g => HasGeneratedId(g, "EyeFrames") || HasGeneratedId(g, "EyeBall")),
            g => Assert.Null(g.Attribute("shape-rendering")));
        Assert.False(pixelLayer.Descendants(Svg + "image").Any());
    }

    [Theory]
    [InlineData(3)]
    [InlineData(6)]
    public void CurvedFinderPatternsRenderWithAntiAliasing(int templateId)
    {
        var svg = RenderTemplate(templateId);
        using var image = new SKSvg();
        using var bitmap = new SKBitmap(2120, 2120, SKColorType.Bgra8888, SKAlphaType.Opaque);
        using var canvas = new SKCanvas(bitmap);
        canvas.DrawPicture(image.FromSvg(svg)!);

        var colors = new HashSet<SKColor>();
        for (var y = 60; y < 620; y++)
        for (var x = 60; x < 620; x++)
            colors.Add(bitmap.GetPixel(x, y));

        Assert.True(colors.Count > 50,
            $"Template {templateId} finder rendered with only {colors.Count} colors; curved edges should be antialiased.");
    }

    [Fact]
    public void ResizedRootViewportDecodesToSamePayload()
    {
        LicenseManager.SetLicense(LicenseType.OpenSource);
        using var data = QRCodeGenerator.GenerateQrCode(Payload, QRCodeGenerator.ECCLevel.M);
        using var renderer = new SvgQrCode(new StaticResourceRepository(new LogoLoader(new StaticLogoRepository())));
        renderer.SetQRCodeData(data);
        var (svg, _) = renderer.GetGraphic(1);
        var root = XElement.Parse(svg);
        Assert.Equal("0 0 2120 2120", (string?)root.Attribute("viewBox"));

        root.SetAttributeValue("width", 1060);
        root.SetAttributeValue("height", 1060);
        var resized = root.ToString(SaveOptions.DisableFormatting);

        Assert.Equal(Payload, DecodeSvg(svg));
        Assert.Equal(Payload, DecodeSvg(resized));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(128)]
    [InlineData(255)]
    public void BackgroundAlphaIsPreservedInSvgAndRasterizedPixels(int alpha)
    {
        var option = new QrRenderOption(128);
        option.Colors.Background = Color.FromArgb(alpha, 255, 0, 0);
        var root = XElement.Parse(Render(option).SvgContent);
        var background = root.Element(Svg + "rect")!;
        Assert.Equal("rgb(255, 0, 0)", (string?)background.Attribute("fill"));
        if (alpha == 255)
            Assert.Null(background.Attribute("fill-opacity"));
        else
            Assert.Equal((alpha / 255d).ToString(CultureInfo.InvariantCulture), (string?)background.Attribute("fill-opacity"));

        var pixel = RenderPixelAt(root.ToString(SaveOptions.DisableFormatting), 0, 0);

        Assert.InRange((int)pixel.Alpha, Math.Max(0, alpha - 1), Math.Min(255, alpha + 1));
    }

    [Theory]
    [InlineData(QrColorType.LinearGradient, "linearGradient")]
    [InlineData(QrColorType.RadialGradient, "radialGradient")]
    public void GradientStopsPreserveColorAlpha(QrColorType type, string gradientName)
    {
        var option = new QrRenderOption(129);
        option.Colors.BackgroundType = type;
        option.Colors.Body = Color.FromArgb(128, 0, 0, 255);
        option.Colors.Gradient = Color.FromArgb(64, 255, 0, 0);

        var document = XDocument.Parse(Render(option).SvgContent);
        var stops = document.Descendants(Svg + gradientName).Single().Elements(Svg + "stop").ToArray();

        Assert.Equal("rgb(0, 0, 255)", (string?)stops[0].Attribute("stop-color"));
        Assert.Equal((128 / 255d).ToString(CultureInfo.InvariantCulture), (string?)stops[0].Attribute("stop-opacity"));
        Assert.Equal("rgb(255, 0, 0)", (string?)stops[1].Attribute("stop-color"));
        Assert.Equal((64 / 255d).ToString(CultureInfo.InvariantCulture), (string?)stops[1].Attribute("stop-opacity"));
    }

    [Fact]
    public void PaintedModulesAndEyesPreserveColorAlpha()
    {
        var option = new QrRenderOption(129);
        option.Colors.Body = Color.FromArgb(128, 0, 0, 255);
        option.Eyes.SetFrameColor(Color.FromArgb(64, 0, 255, 0));

        var document = XDocument.Parse(Render(option).SvgContent);
        var pixelLayer = document.Descendants(Svg + "g").Single(g => HasGeneratedId(g, "PixelLayer"));
        var pixel = pixelLayer.Elements(Svg + "rect").First();
        Assert.Equal("rgb(0, 0, 255)", (string?)pixel.Attribute("fill"));
        Assert.Equal((128 / 255d).ToString(CultureInfo.InvariantCulture), (string?)pixel.Attribute("fill-opacity"));

        var eyeFrames = document.Descendants(Svg + "g").Single(g => HasGeneratedId(g, "EyeFrames"));
        var frameGroup = eyeFrames.Descendants(Svg + "g").First(g => g.Attribute("style") != null);
        Assert.Contains("rgb(0, 255, 0)", (string?)frameGroup.Attribute("style"));
        Assert.Equal((64 / 255d).ToString(CultureInfo.InvariantCulture), (string?)frameGroup.Attribute("fill-opacity"));
    }

    [Fact]
    public void EquivalentBoxSizeConstructionPathsRenderIdenticalViewport()
    {
        var constructed = XElement.Parse(Render(new QrRenderOption(2000)).SvgContent);
        var initialized = XElement.Parse(Render(new QrRenderOption { BoxSize = 2000 }).SvgContent);

        Assert.Equal("0 0 2640 2640", (string?)initialized.Attribute("viewBox"));
        Assert.Equal("2640", (string?)initialized.Attribute("width"));
        Assert.Equal("translate(320,320)", (string?)initialized.Element(Svg + "g")!.Attribute("transform"));
        Assert.Equal((string?)constructed.Attribute("viewBox"), (string?)initialized.Attribute("viewBox"));
        Assert.Equal((string?)constructed.Element(Svg + "g")!.Attribute("transform"),
            (string?)initialized.Element(Svg + "g")!.Attribute("transform"));
    }

    private static SKColor RenderPixelAt(string svg, int x, int y)
    {
        var size = BitmapSize(svg);
        using var image = new SKSvg();
        using var bitmap = new SKBitmap(size, size, SKColorType.Bgra8888, SKAlphaType.Premul);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.Transparent);
        canvas.DrawPicture(image.FromSvg(svg)!);
        return bitmap.GetPixel(x, y);
    }

    private static int BitmapSize(string svg)
        => (int)Math.Ceiling((double)XElement.Parse(svg).Attribute("width")!);

    private static int ModuleCountFor(string payload, QRCodeGenerator.ECCLevel level = QRCodeGenerator.ECCLevel.M)
    {
        using var data = QRCodeGenerator.GenerateQrCode(payload, level);
        return data.ModuleMatrix.Count - 8;
    }

    private static string Render(QrColorType type, Color? gradient, bool includeEyes, string payload = Payload)
    {
        var option = new QrRenderOption();
        option.Colors.BackgroundType = type;
        option.Colors.Gradient = gradient;
        option.Eyes.HasGradient = includeEyes;
        return Render(option, payload).SvgContent;
    }

    private static bool HasGeneratedId(XElement element, string name)
        => ((string?)element.Attribute("id")) is { } id && id.StartsWith(name + "-", StringComparison.Ordinal);

    private static string NormalizeGeneratedIds(string svg)
        => Regex.Replace(svg, @"([A-Za-z][A-Za-z0-9]*)-[0-9a-f]{32}", "$1-<renderId>");

    private static string? DecodeSvg(string svg)
    {
        var size = BitmapSize(svg);
        using var image = new SKSvg();
        using var bitmap = new SKBitmap(size, size, SKColorType.Bgra8888, SKAlphaType.Opaque);
        using var canvas = new SKCanvas(bitmap);
        canvas.DrawPicture(image.FromSvg(svg)!);

        var result = new BarcodeReaderGeneric().Decode(bitmap.Bytes, bitmap.Width, bitmap.Height,
            RGBLuminanceSource.BitmapFormat.BGRA32);
        return result?.Text;
    }

    private static string RenderTemplate(int templateId)
    {
        LicenseManager.SetLicense(LicenseType.OpenSource);
        using var data = QRCodeGenerator.GenerateQrCode(Payload, QRCodeGenerator.ECCLevel.M);
        using var renderer = new SvgQrCode(new StaticResourceRepository(new LogoLoader(new StaticLogoRepository())));
        renderer.SetQRCodeData(data);
        return renderer.GetGraphic(templateId).SvgContent;
    }

    private static (string SvgContent, int BoxSize) Render(QrRenderOption option, string payload = Payload)
    {
        LicenseManager.SetLicense(LicenseType.OpenSource);
        using var data = QRCodeGenerator.GenerateQrCode(payload, QRCodeGenerator.ECCLevel.M);
        using var renderer = new SvgQrCode(new StaticResourceRepository(new LogoLoader(new StaticLogoRepository())));
        renderer.SetQRCodeData(data);
        return renderer.GetGraphic(option);
    }
}
