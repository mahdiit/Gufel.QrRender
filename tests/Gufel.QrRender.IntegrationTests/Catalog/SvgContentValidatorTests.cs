using System.Text;
using Gufel.QrRender.Api.Features.Assets.Validation;
using Gufel.QrRender.Providers.Storage;
using Gufel.QrRender.Models;
using Xunit;

namespace Gufel.QrRender.IntegrationTests.Catalog;

public class SvgContentValidatorTests
{
    [Fact]
    public void BundledGraphicsAndLogosPassValidation()
    {
        var pack = BuiltInCatalog.LoadDesignPack();
        foreach (var graphic in pack.Graphics)
        {
            var error = SvgContentValidator.ValidateGraphicFragment(graphic.GraphicData);
            Assert.True(error is null,
                $"Bundled {graphic.GraphicTypeCode}/{graphic.GraphicID} failed validation: {error}");
        }

        foreach (var logo in BuiltInCatalog.LoadLogos())
        {
            var svg = Encoding.UTF8.GetString(logo.Content);
            var error = SvgContentValidator.ValidateLogo(svg);
            Assert.True(error is null, $"Bundled logo {logo.FileName} failed validation: {error}");
        }
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("<rect")]
    [InlineData("<rect></path>")]
    public void GraphicFragmentRequiresWellFormedMarkup(string fragment)
    {
        Assert.NotNull(SvgContentValidator.ValidateGraphicFragment(fragment));
    }

    [Theory]
    [InlineData("<script>alert(1)</script>")]
    [InlineData("<g onclick=\"alert(1)\"><rect width=\"10\" height=\"10\" /></g>")]
    [InlineData("<rect width=\"10\" height=\"10\" style=\"fill:url(http://example.com/x.svg)\" />")]
    [InlineData("<rect width=\"10\" height=\"10\" transform=\"rotate(10deg)\" />")]
    [InlineData("<image href=\"https://example.com/x.png\" />")]
    [InlineData("<rect width=\"abc\" height=\"10\" />")]
    [InlineData("""<rect width="40"height="40"/>""")]
    [InlineData("<!DOCTYPE svg [<!ENTITY x \"boom\">]><rect width=\"10\" height=\"10\"><![CDATA[x]]></rect>")]
    public void GraphicFragmentRejectsUnsafeOrMalformedContent(string fragment)
    {
        Assert.NotNull(SvgContentValidator.ValidateGraphicFragment(fragment));
    }

    [Theory]
    [InlineData("<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 24 24\"><g transform=\"translate(1,2) scale(-1,1)\"><rect width=\"24\" height=\"24\" fill=\"url(#g)\" /></g><defs><linearGradient id=\"g\"><stop offset=\"0%\" stop-color=\"#fff\" /></linearGradient></defs></svg>")]
    [InlineData("<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"24\" height=\"24\"><rect width=\"24\" height=\"24\" style=\"fill:#fff;stroke:none\" /></svg>")]
    [InlineData("<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"10 20 24 24\"><g transform=\"translate(-10,-20)\"><circle cx=\"10\" cy=\"10\" r=\"5\" /></g></svg>")]
    public void LogoValidationAcceptsSafeSvg(string svg)
    {
        Assert.Null(SvgContentValidator.ValidateLogo(svg));
    }

    [Theory]
    [InlineData("<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 24\"><rect /></svg>")]
    [InlineData("<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 -24 24\"><rect /></svg>")]
    [InlineData("<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"0\" height=\"24\"><rect /></svg>")]
    [InlineData("<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"abc\" height=\"24\"><rect /></svg>")]
    [InlineData("<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 24 24\"><rect width=\"24\" height=\"24\" style=\"filter:blur(2px)\" /></svg>")]
    [InlineData("<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 24 24\"><rect width=\"24\" height=\"24\" fill=\"url(#missing)\" /></svg>")]
    [InlineData("<html><svg viewBox=\"0 0 24 24\" /></html>")]
    public void LogoValidationRejectsInvalidContent(string svg)
    {
        Assert.NotNull(SvgContentValidator.ValidateLogo(svg));
    }

    [Fact]
    public void SvgLogoParsingAndValidationRoundTrip()
    {
        var svg = "<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 24 24\"><rect width=\"24\" height=\"24\" /></svg>";
        Assert.Null(SvgContentValidator.ValidateLogo(svg));
        var logo = LogoParser.ParseSvg(svg);
        Assert.True(logo.IsSvg);
        Assert.Equal(new System.Drawing.SizeF(24, 24), logo.LogoSize);
    }
}
