using System.Text;
using Gufel.QrRender.Api.Features.Assets.Validation;
using Gufel.QrRender.Models;
using Gufel.QrRender.Models.Storage;
using Gufel.QrRender.Models.Storage.Model;
using Gufel.QrRender.Providers.Storage;
using Xunit;

namespace Gufel.QrRender.IntegrationTests.Catalog;

public class SvgContentValidatorCoverageTests
{
    private const string SvgOpen = "<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 24 24\">";

    private static void InvalidFragment(string fragment)
        => Assert.NotNull(SvgContentValidator.ValidateGraphicFragment(fragment));

    private static void ValidFragment(string fragment)
        => Assert.Null(SvgContentValidator.ValidateGraphicFragment(fragment));

    private static void InvalidLogoInner(string inner, string open = SvgOpen)
        => Assert.NotNull(SvgContentValidator.ValidateLogo(open + inner + "</svg>"));

    private static void ValidLogo(string svg)
        => Assert.Null(SvgContentValidator.ValidateLogo(svg));

    [Fact]
    public void FragmentAndLogoSizesAreBounded()
    {
        Assert.NotNull(SvgContentValidator.ValidateGraphicFragment(new string('a', SvgContentValidator.MaxGraphicCharacters + 1)));
        Assert.NotNull(SvgContentValidator.ValidateLogo("<svg>" + new string('a', SvgContentValidator.MaxLogoCharacters + 1) + "</svg>"));
        Assert.NotNull(SvgContentValidator.ValidateLogo(null));
        Assert.NotNull(SvgContentValidator.ValidateLogo("   "));
    }

    [Fact]
    public void RootAndDocumentStructureRules()
    {
        Assert.NotNull(SvgContentValidator.ValidateLogo("<html><rect /></html>"));
        Assert.NotNull(SvgContentValidator.ValidateLogo("<!-- comment only -->"));
        Assert.NotNull(SvgContentValidator.ValidateGraphicFragment("<rect width=\"1\" height=\"1\">text</rect>"));
        Assert.NotNull(SvgContentValidator.ValidateGraphicFragment("<?pi value?><rect width=\"1\" height=\"1\" />"));
        Assert.NotNull(SvgContentValidator.ValidateGraphicFragment("<title><![CDATA[value]]></title>"));
        Assert.NotNull(SvgContentValidator.ValidateLogo("<?pi value?>" + SvgOpen + "<rect /></svg>"));
        Assert.Null(SvgContentValidator.ValidateGraphicFragment("<!-- comment --><title>title</title><desc>desc</desc><rect width=\"1\" height=\"1\" />"));
        Assert.Null(SvgContentValidator.ValidateGraphicFragment("<g xmlns=\"\"><rect width=\"1\" height=\"1\" /></g>"));
        Assert.Null(SvgContentValidator.ValidateGraphicFragment("<title>valid text</title>"));
    }

    [Theory]
    [InlineData("<x:rect xmlns:x=\"urn:evil\" width=\"1\" height=\"1\" />")]
    [InlineData("<rect width=\"1\" height=\"1\" foo=\"bar\" />")]
    [InlineData("<rect width=\"1\" height=\"1\" foo:bar=\"1\" xmlns:foo=\"urn:foo\" />")]
    [InlineData("<rect width=\"1\" height=\"1\" src=\"x\" />")]
    [InlineData("<rect width=\"1\" height=\"1\" xlink:href=\"x\" xmlns:xlink=\"http://www.w3.org/1999/xlink\" />")]
    [InlineData("<rect width=\"1\" height=\"1\" onload=\"x\" />")]
    [InlineData("<rect width=\"1\" height=\"1\" fill=\"javascript:alert(1)\" />")]
    [InlineData("<rect width=\"1\" height=\"1\" fill=\"data:image/png;base64,AA\" />")]
    [InlineData("<rect width=\"1\" height=\"1\" fill=\"expression(alert(1))\" />")]
    [InlineData("<rect width=\"1\" height=\"1\" fill=\"@import\" />")]
    [InlineData("<rect width=\"1\" height=\"1\" fill=\"behavior:url(x)\" />")]
    [InlineData("<rect width=\"1\" height=\"1\" fill=\"-moz-binding\" />")]
    [InlineData("<rect width=\"1\" height=\"1\" style=\"fill:expression(1)\" />")]
    [InlineData("<rect width=\"1\" height=\"1\" style=\"filter:blur(1px)\" />")]
    [InlineData("<rect width=\"1\" height=\"1\" style=\"fill\" />")]
    [InlineData("<rect width=\"1\" height=\"1\" style=\"fill:\" />")]
    public void UnsafeElementsAttributesAndStylesAreRejected(string fragment)
    {
        InvalidFragment(fragment);
    }

    [Theory]
    [InlineData("fill-rule", "bad")]
    [InlineData("clip-rule", "bad")]
    [InlineData("stroke-linecap", "bad")]
    [InlineData("stroke-linejoin", "bad")]
    [InlineData("stroke-dasharray", "bad")]
    [InlineData("stroke-dasharray", "-1")]
    [InlineData("enable-background", "bad")]
    [InlineData("enable-background", "new x")]
    [InlineData("opacity", "2")]
    [InlineData("opacity", "abc")]
    [InlineData("fill-opacity", "-1")]
    [InlineData("stroke-opacity", "2")]
    [InlineData("stop-opacity", "2")]
    [InlineData("stroke-width", "-1")]
    [InlineData("stroke-width", "abc")]
    [InlineData("stroke-miterlimit", "-1")]
    public void InvalidStyleValuesAreRejected(string property, string value)
    {
        InvalidFragment($"<rect width=\"1\" height=\"1\" style=\"{property}:{value}\" />");
    }

    [Theory]
    [InlineData("fill-rule", "bad")]
    [InlineData("clip-rule", "bad")]
    [InlineData("stroke-linecap", "bad")]
    [InlineData("stroke-linejoin", "bad")]
    [InlineData("stroke-dasharray", "bad")]
    [InlineData("width", "abc")]
    [InlineData("height", "abc")]
    [InlineData("x", "abc")]
    [InlineData("cx", "abc")]
    [InlineData("r", "abc")]
    [InlineData("offset", "abc")]
    [InlineData("fill-opacity", "abc")]
    [InlineData("stroke-opacity", "abc")]
    [InlineData("opacity", "abc")]
    [InlineData("stop-opacity", "abc")]
    [InlineData("stroke-width", "abc")]
    [InlineData("stroke-miterlimit", "abc")]
    [InlineData("viewBox", "0 0 24")]
    [InlineData("viewBox", "0 0 x 24")]
    [InlineData("points", "0,0 bad")]
    public void InvalidAttributeValuesAreRejected(string attribute, string value)
    {
        InvalidFragment($"<rect width=\"1\" height=\"1\" {attribute}=\"{value}\" />");
    }

    [Theory]
    [InlineData("fill-rule=\"evenodd\" clip-rule=\"nonzero\"")]
    [InlineData("stroke-linecap=\"butt\"")]
    [InlineData("stroke-linecap=\"round\"")]
    [InlineData("stroke-linecap=\"square\"")]
    [InlineData("stroke-linejoin=\"miter\"")]
    [InlineData("stroke-linejoin=\"round\"")]
    [InlineData("stroke-linejoin=\"bevel\"")]
    [InlineData("stroke-dasharray=\"none\"")]
    [InlineData("stroke-dasharray=\"1,2 3\"")]
    [InlineData("opacity=\"0.5\"")]
    [InlineData("fill-opacity=\"1\"")]
    [InlineData("stroke-opacity=\"0\"")]
    [InlineData("stop-opacity=\"1\"")]
    [InlineData("stroke-width=\"0\"")]
    [InlineData("stroke-miterlimit=\"4\"")]
    [InlineData("points=\"0,0 10,10\"")]
    [InlineData("viewBox=\"0 0 24 24\"")]
    public void ValidAttributeValuesAreAccepted(string attributes)
    {
        ValidFragment($"<rect width=\"1\" height=\"1\" {attributes} />");
    }

    [Fact]
    public void CompleteSafeStyleIsAccepted()
    {
        ValidFragment(
            "<rect width=\"1\" height=\"1\" style=\"fill:rgb(1, 2, 3);stroke:rgba(1,2,3,0.5);" +
            "fill-rule:evenodd;clip-rule:nonzero;stroke-linecap:butt;stroke-linejoin:miter;" +
            "stroke-dasharray:1 2;enable-background:new 0 0 1 1;opacity:0;fill-opacity:1;" +
            "stroke-opacity:1;stop-color:transparent;stroke-width:0;stroke-miterlimit:1;\" />");
        ValidFragment("<rect width=\"1\" height=\"1\" style=\" ; fill:#fff ; \" />");
    }

    [Theory]
    [InlineData("none")]
    [InlineData("currentColor")]
    [InlineData("transparent")]
    [InlineData("#fff")]
    [InlineData("#ffff")]
    [InlineData("#ffffff")]
    [InlineData("#ffffffff")]
    [InlineData("red")]
    [InlineData("rgb(1, 2, 3)")]
    [InlineData("rgba(1, 2, 3, 0.5)")]
    [InlineData("url(#grad)")]
    public void ValidPaintValuesAreAccepted(string paint)
    {
        ValidFragment($"<defs><linearGradient id=\"grad\" gradientTransform=\"matrix(1,0,0,1,0,0)\" /></defs><rect width=\"1\" height=\"1\" fill=\"{paint}\" />");
    }

    [Theory]
    [InlineData("")]
    [InlineData("#12")]
    [InlineData("#ggg")]
    [InlineData("rgb(1,2)")]
    [InlineData("rgb(1,2,3,4)")]
    [InlineData("rgb(1,2,3")]
    [InlineData("rgb(1,b,c)")]
    [InlineData("rgb(256,0,0)")]
    [InlineData("rgb(-1,0,0)")]
    [InlineData("rgb(1e999,0,0)")]
    [InlineData("rgba(1,2,3)")]
    [InlineData("rgba(1,2,3,2)")]
    [InlineData("rgba(1,2,3,x)")]
    [InlineData("rgba(1,2,3,0.5")]
    [InlineData("url(#)")]
    [InlineData("url(#bad id)")]
    [InlineData("url(#missing)")]
    [InlineData("url(external)")]
    [InlineData("url(#grad")]
    [InlineData("1px")]
    public void InvalidPaintValuesAreRejected(string paint)
    {
        InvalidFragment($"<defs><linearGradient id=\"grad\" /></defs><rect width=\"1\" height=\"1\" fill=\"{paint}\" />");
    }

    [Theory]
    [InlineData("translate(1)")]
    [InlineData("translate(1,2)")]
    [InlineData("scale(2)")]
    [InlineData("scale(2,3)")]
    [InlineData("rotate(45)")]
    [InlineData("rotate(45,1,2)")]
    [InlineData("matrix(1,0,0,1,0,0)")]
    [InlineData("skewX(10)")]
    [InlineData("skewY(10)")]
    [InlineData(", translate(1,2), scale(2)   ")]
    [InlineData("translate (1,2)")]
    public void ValidTransformsAreAccepted(string transform)
    {
        ValidFragment($"<g transform=\"{transform}\"><rect width=\"1\" height=\"1\" /></g>");
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("foo(1)")]
    [InlineData("(1)")]
    [InlineData("translate")]
    [InlineData("translate 1")]
    [InlineData("translate((1))")]
    [InlineData("translate(1")]
    [InlineData("translate(a)")]
    [InlineData("translate()")]
    [InlineData("translate(1,2,3)")]
    [InlineData("scale(1,2,3)")]
    [InlineData("rotate(1,2)")]
    [InlineData("matrix(1,2)")]
    [InlineData("skewX(1,2)")]
    [InlineData("skewY(1,2)")]
    public void InvalidTransformsAreRejected(string transform)
    {
        InvalidFragment($"<g transform=\"{transform}\"><rect width=\"1\" height=\"1\" /></g>");
    }

    [Fact]
    public void OptionalGraphicTransformsValidate()
    {
        Assert.Null(SvgContentValidator.ValidateOptionalTransform(null));
        Assert.Null(SvgContentValidator.ValidateOptionalTransform("  "));
        Assert.Null(SvgContentValidator.ValidateOptionalTransform("translate(1,2)"));
        Assert.Null(SvgContentValidator.ValidateOptionalTransform("translate(0)".PadRight(1000)));
        Assert.NotNull(SvgContentValidator.ValidateOptionalTransform(new string(' ', 1001)));
        Assert.NotNull(SvgContentValidator.ValidateOptionalTransform("url(evil)"));
    }

    [Theory]
    [InlineData("new 0 0 24 24")]
    [InlineData("new 0 0 24")]
    public void EnableBackgroundCases(string value)
    {
        Assert.Null(SvgContentValidator.ValidateLogo(SvgOpen.Replace(">", $" style=\"enable-background:{value};\">", StringComparison.Ordinal) + "</svg>"));
    }

    [Fact]
    public void LogoDimensionBranches()
    {
        ValidLogo("<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"24\" height=\"12\"><rect /></svg>");
        Assert.NotNull(SvgContentValidator.ValidateLogo("<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"24\"><rect /></svg>"));
        Assert.NotNull(SvgContentValidator.ValidateLogo("<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"0\" height=\"12\"><rect /></svg>"));
        Assert.NotNull(SvgContentValidator.ValidateLogo("<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"abc\" height=\"12\"><rect /></svg>"));
        Assert.NotNull(SvgContentValidator.ValidateLogo("<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 NaN 24\"><rect /></svg>"));
        Assert.NotNull(SvgContentValidator.ValidateLogo("<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 -24 24\"><rect /></svg>"));
    }

    [Fact]
    public void GraphicTransformValidatesNestedLargeValuesAndMultipleFunctions()
    {
        ValidFragment("<g transform=\"matrix(1,2,3,4,5,6) scale(-1,1)   \"><rect width=\"1\" height=\"1\" /></g>");
        InvalidFragment("<g transform=\"translate(1,x)\"><rect width=\"1\" height=\"1\" /></g>");
        InvalidFragment("<g transform=\"translate(1,2\"><rect width=\"1\" height=\"1\" /></g>");
    }

    [Fact]
    public void LogoParserRejectsMissingDocumentElement()
    {
        var error = Assert.Throws<InvalidDataException>(() => LogoParser.ParseSvg("<!-- only comment -->"));
        Assert.Contains("SVG logo XML is invalid", error.Message, StringComparison.Ordinal);
        Assert.Throws<ArgumentNullException>(() => LogoParser.Parse(null!, true, null, "name"));
    }
}
