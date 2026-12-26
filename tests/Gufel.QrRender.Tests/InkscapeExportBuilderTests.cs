using System.Globalization;
using Gufel.QrRender.Providers.Export.Inkscape;
using Xunit;

namespace Gufel.QrRender.Tests;

public class InkscapeExportBuilderTests
{
    [Theory]
    [InlineData("de-DE")]
    [InlineData("fa-IR")]
    [InlineData("fr-FR")]
    public void FractionalExportArgumentsUseInvariantCulture(string cultureName)
    {
        var originalCulture = CultureInfo.CurrentCulture;
        var originalUiCulture = CultureInfo.CurrentUICulture;
        try
        {
            var builder = new InkscapeExportBuilder("inkscape")
                .InputFile("qr.svg")
                .Margin(1.5f)
                .BackgroundOpacity(0.5f);

            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            CultureInfo.CurrentUICulture = CultureInfo.InvariantCulture;
            var expected = builder.Build();

            var culture = CultureInfo.GetCultureInfo(cultureName);
            CultureInfo.CurrentCulture = culture;
            CultureInfo.CurrentUICulture = culture;
            var actual = builder.Build();

            Assert.Equal(expected, actual);
            Assert.Contains("--export-margin=1.5 ", actual);
            Assert.Contains("--export-background-opacity=0.5 ", actual);
        }
        finally
        {
            CultureInfo.CurrentCulture = originalCulture;
            CultureInfo.CurrentUICulture = originalUiCulture;
        }
    }
}
