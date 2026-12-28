using System.Drawing;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Gufel.QrRender.Models;
using Gufel.QrRender.Models.Storage.Model;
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
public class LogoOptionsTests
{
    private static readonly XNamespace Svg = "http://www.w3.org/2000/svg";
    private const string Payload = "https://github.com/mahdiit";
    private static readonly string DensePayload = new('a', 120);

    private static QrLogo CreateSvgLogo() => new()
    {
        IsSvg = true,
        Data = "<rect id=\"logo-mark\" width=\"24\" height=\"24\" />",
        LogoSize = new SizeF(24, 24)
    };

    [Fact]
    public void DefaultLogoOptionsPreserveExistingGeometryAndEmitNoPlate()
    {
        var logo = CreateSvgLogo();
        var defaultOption = new QrRenderOption(200) { Logo = logo };
        var explicitOption = new QrRenderOption(200)
        {
            Logo = logo,
            LogoBoxRatio = 0.20,
            LogoPadding = 0,
            LogoBackground = null
        };

        var defaultSvg = NormalizeGeneratedIds(Render(defaultOption).SvgContent);
        var explicitSvg = NormalizeGeneratedIds(Render(explicitOption).SvgContent);

        Assert.Equal(0.20, QrRenderOption.DefaultLogoBoxRatio);
        Assert.Equal(defaultSvg, explicitSvg);
        var root = XElement.Parse(Render(defaultOption).SvgContent);
        var mark = root.Descendants(Svg + "rect").Single(e => (string?)e.Attribute("id") == "logo-mark");
        Assert.Equal("translate(80,80) scale(1.6666666666666667, 1.6666666666666667)",
            (string?)mark.Parent!.Attribute("transform"));
        Assert.DoesNotContain(root.Descendants(Svg + "rect"), rect =>
            (string?)rect.Attribute("width") == "40" && (string?)rect.Attribute("height") == "40");
    }

    [Fact]
    public void LogoPaddingShrinksLogoInsideCenteredFootprintAndIsModuleBased()
    {
        var urlOption = new QrRenderOption(200)
        {
            Logo = CreateSvgLogo(),
            LogoPadding = 1
        };
        var denseOption = new QrRenderOption(200)
        {
            Logo = CreateSvgLogo(),
            LogoPadding = 1
        };

        var urlMark = FindLogoMark(Render(urlOption, Payload).SvgContent);
        var denseMark = FindLogoMark(Render(denseOption, DensePayload).SvgContent);
        var denseModuleCount = ModuleCountFor(DensePayload);
        var densePixelsPerModule = 200d / denseModuleCount;
        var denseInnerSize = 40d - densePixelsPerModule * 2;
        var densePosition = (200d - denseInnerSize) / 2;

        Assert.Equal("translate(88,88) scale(1, 1)", (string?)urlMark.Parent!.Attribute("transform"));
        Assert.Equal(
            string.Create(CultureInfo.InvariantCulture,
                $"translate({densePosition},{densePosition}) scale({denseInnerSize / 24}, {denseInnerSize / 24})"),
            (string?)denseMark.Parent!.Attribute("transform"));
        Assert.NotEqual(
            (string?)urlMark.Parent!.Attribute("transform"),
            (string?)denseMark.Parent!.Attribute("transform"));
        Assert.DoesNotContain(XElement.Parse(Render(urlOption, Payload).SvgContent).Descendants(Svg + "rect"), rect =>
            (string?)rect.Attribute("width") == "40" && (string?)rect.Attribute("height") == "40");
    }

    [Fact]
    public void LogoBackgroundDrawsPlateBehindLogoAcrossFullFootprint()
    {
        var option = new QrRenderOption(200)
        {
            Logo = CreateSvgLogo(),
            LogoBackground = Color.FromArgb(128, 0, 0, 0),
            LogoPadding = 1
        };

        var root = XElement.Parse(Render(option).SvgContent);
        var plate = Assert.Single(root.Descendants(Svg + "rect"),
            rect => (string?)rect.Attribute("width") == "40" && (string?)rect.Attribute("height") == "40");
        var mark = FindLogoMark(root);

        Assert.Equal("80", (string?)plate.Attribute("x"));
        Assert.Equal("80", (string?)plate.Attribute("y"));
        Assert.Equal("rgb(0, 0, 0)", (string?)plate.Attribute("fill"));
        Assert.Equal("0.5019607843137255", (string?)plate.Attribute("fill-opacity"));
        Assert.Equal("translate(88,88) scale(1, 1)", (string?)mark.Parent!.Attribute("transform"));
        Assert.True(root.Descendants().ToList().IndexOf(plate) < root.Descendants().ToList().IndexOf(mark));
    }

    [Fact]
    public void RasterLogoUsesInnerFootprintAfterModulePaddingAndPlate()
    {
        var option = new QrRenderOption(200)
        {
            LogoBoxRatio = 0.25,
            LogoPadding = 1,
            LogoBackground = Color.White,
            Logo = new QrLogo
            {
                Data = "data:image/png;base64,AAAA",
                LogoSize = new SizeF(120, 60)
            }
        };

        var root = XElement.Parse(Render(option).SvgContent);
        var plate = Assert.Single(root.Descendants(Svg + "rect"),
            rect => (string?)rect.Attribute("width") == "50" && (string?)rect.Attribute("height") == "50");
        var image = Assert.Single(root.Descendants(Svg + "image"));

        Assert.Equal("75", (string?)plate.Attribute("x"));
        Assert.Equal("75", (string?)plate.Attribute("y"));
        Assert.Equal("rgb(255, 255, 255)", (string?)plate.Attribute("fill"));
        Assert.Null(plate.Attribute("fill-opacity"));
        Assert.Equal("translate(83,91.5)", (string?)image.Parent!.Attribute("transform"));
        Assert.Equal("34", (string?)image.Attribute("width"));
        Assert.Equal("17", (string?)image.Attribute("height"));
    }

    [Fact]
    public void LogoBoxRatioChangesFootprintSize()
    {
        var option = new QrRenderOption(200)
        {
            Logo = CreateSvgLogo(),
            LogoBoxRatio = 0.25,
            LogoBackground = Color.White
        };

        var root = XElement.Parse(Render(option).SvgContent);
        var plate = Assert.Single(root.Descendants(Svg + "rect"),
            rect => (string?)rect.Attribute("width") == "50" && (string?)rect.Attribute("height") == "50");
        var mark = FindLogoMark(root);

        Assert.Equal("75", (string?)plate.Attribute("x"));
        Assert.Equal("75", (string?)plate.Attribute("y"));
        Assert.Equal(
            string.Create(CultureInfo.InvariantCulture,
                $"translate({75d},{75d}) scale({50d / 24}, {50d / 24})"),
            (string?)mark.Parent!.Attribute("transform"));
    }

    [Theory]
    [InlineData(-0.5)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    public void InvalidLogoPaddingIsRejected(double padding)
    {
        var option = new QrRenderOption(200) { LogoPadding = padding };

        var error = Assert.Throws<ArgumentOutOfRangeException>("LogoPadding", () => option.Validate());

        Assert.Contains("LogoPadding", error.Message);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-0.2)]
    [InlineData(1.01)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    public void InvalidLogoBoxRatioIsRejected(double ratio)
    {
        var option = new QrRenderOption(200) { LogoBoxRatio = ratio };

        var error = Assert.Throws<ArgumentOutOfRangeException>("LogoBoxRatio", () => option.Validate());

        Assert.Contains("LogoBoxRatio", error.Message);
    }

    [Fact]
    public void PaddingLargerThanLogoFootprintIsRejectedWhileRendering()
    {
        var option = new QrRenderOption(200)
        {
            Logo = CreateSvgLogo(),
            LogoPadding = 3
        };

        var error = Assert.Throws<ArgumentOutOfRangeException>("option", () => Render(option));

        Assert.Contains("LogoPadding", error.Message);
    }

    [Fact]
    public void LargePaddingWithoutLogoIsIgnored()
    {
        var option = new QrRenderOption(200) { LogoPadding = 100 };

        var (svg, boxSize) = Render(option);

        Assert.Equal(200, boxSize);
        Assert.Contains("<svg", svg);
    }

    [Fact]
    public void TemplateOptionMapperMapsLogoOptions()
    {
        var mapped = TemplateOptionMapper.ToOption(
            new TemplateDataItem
            {
                Code = 900,
                LogoBackground = "#FFFFFF",
                LogoPadding = 1.5
            },
            _ => CreateSvgLogo());

        Assert.Equal(Color.FromArgb(255, 255, 255, 255), mapped.LogoBackground);
        Assert.Equal(1.5, mapped.LogoPadding);
        Assert.Equal(0.20, mapped.LogoBoxRatio);

        var defaults = TemplateOptionMapper.ToOption(new TemplateDataItem { Code = 901 });
        Assert.Null(defaults.LogoBackground);
        Assert.Equal(0, defaults.LogoPadding);
        Assert.Equal(0.20, defaults.LogoBoxRatio);
    }

    [Theory]
    [InlineData(200)]
    [InlineData(560)]
    public void InstagramLogoWithPlateAndModulePaddingDecodesDensePayload(int boxSize)
    {
        LicenseManager.SetLicense(LicenseType.OpenSource);
        var repository = new StaticResourceRepository(new LogoLoader(new StaticLogoRepository()));
        var logo = new LogoLoader(new StaticLogoRepository()).Load("instagram.svg");
        Assert.NotNull(logo);
        var option = new QrRenderOption(boxSize)
        {
            Body = 12,
            QuietZone = 60,
            Logo = logo,
            LogoBackground = Color.White,
            LogoPadding = 2,
            Colors = new QrColors
            {
                Body = ColorTranslator.FromHtml("#0277BD"),
                Background = Color.White
            }
        };
        option.Eyes.SetFrame(12);
        option.Eyes.SetBall(13);
        option.Eyes.SetFrameColor(ColorTranslator.FromHtml("#309195"));
        option.Eyes.SetBallColor(ColorTranslator.FromHtml("#309195"));

        var (svg, _) = Render(option, DensePayload);

        Assert.Equal(DensePayload, DecodeSvg(svg));
    }

    private static XElement FindLogoMark(string svg)
        => FindLogoMark(XElement.Parse(svg));

    private static XElement FindLogoMark(XElement root)
        => root.Descendants(Svg + "rect").Single(e => (string?)e.Attribute("id") == "logo-mark");

    private static int ModuleCountFor(string payload)
    {
        using var data = QRCodeGenerator.GenerateQrCode(payload, QRCodeGenerator.ECCLevel.M);
        return data.ModuleMatrix.Count - 8;
    }

    private static string NormalizeGeneratedIds(string svg)
        => Regex.Replace(svg, @"([A-Za-z][A-Za-z0-9]*)-[0-9a-f]{32}", "$1-RENDERID");

    private static string? DecodeSvg(string svg)
    {
        var size = (int)Math.Ceiling((double)XElement.Parse(svg).Attribute("width")!);
        using var image = new SKSvg();
        using var bitmap = new SKBitmap(size, size, SKColorType.Bgra8888, SKAlphaType.Opaque);
        using var canvas = new SKCanvas(bitmap);
        canvas.DrawPicture(image.FromSvg(svg)!);
        var result = new BarcodeReaderGeneric().Decode(bitmap.Bytes, bitmap.Width, bitmap.Height,
            RGBLuminanceSource.BitmapFormat.BGRA32);
        return result?.Text;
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
