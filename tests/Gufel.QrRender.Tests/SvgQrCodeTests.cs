using System.Drawing;
using System.Xml.Linq;
using Gufel.QrRender.Models;
using Gufel.QrRender.Providers;
using Gufel.QrRender.Providers.License;
using Gufel.QrRender.Providers.Storage;
using QRCoder;
using Xunit;

namespace Gufel.QrRender.Tests;

public class SvgQrCodeTests
{
    private static readonly XNamespace Svg = "http://www.w3.org/2000/svg";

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

        XElement Layer(string id) => document.Descendants(Svg + "g").Single(g => (string?)g.Attribute("id") == id);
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
        var body = document.Descendants(Svg + "g").Single(g => (string?)g.Attribute("id") == "PixelLayer");
        Assert.Equal("rgb(0, 0, 0)", (string?)body.Element(Svg + "rect")?.Attribute("fill"));
    }

    private static string Render(QrColorType type, Color? gradient, bool includeEyes)
    {
        LicenseManager.SetLicense(LicenseType.OpenSource);
        using var data = QRCodeGenerator.GenerateQrCode("https://github.com/mahdiit", QRCodeGenerator.ECCLevel.M);
        using var renderer = new SvgQrCode(new StaticResourceRepository(new LogoLoader(new StaticLogoRepository())));
        renderer.SetQRCodeData(data);
        var option = new QrRenderOption();
        option.Colors.BackgroundType = type;
        option.Colors.Gradient = gradient;
        option.Eyes.HasGradient = includeEyes;
        return renderer.GetGraphic(option).SvgContent;
    }
}
