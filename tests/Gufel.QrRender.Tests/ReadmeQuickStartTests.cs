using Gufel.QrRender.Providers.License;
using Gufel.QrRender.Providers.Storage;
using QRCoder;
using Xunit;

namespace Gufel.QrRender.Tests;

[Collection("QrRender")]
public class ReadmeQuickStartTests
{
    [Fact]
    public void QuickStartInitializesLicenseBeforeFirstRender()
    {
        var readme = File.ReadAllText(Path.Combine(RepositoryPaths.Root, "README.md"));

        var licenseIndex = readme.IndexOf("LicenseManager.SetLicense", StringComparison.Ordinal);
        var renderIndex = readme.IndexOf("GetGraphic", StringComparison.Ordinal);

        Assert.True(licenseIndex >= 0, "README quick start must initialize the license before rendering.");
        Assert.True(renderIndex > licenseIndex, "README must initialize the license before the first GetGraphic call.");
        Assert.Contains("LicenseType.OpenSource", readme);
        Assert.Contains("LicenseType.Commercial", readme);
        Assert.Contains("blob/master/LICENSE", readme);
        Assert.Contains("blob/master/COMMERCIAL-LICENSE.md", readme);
    }

    [Fact]
    public void QuickStartWithLicenseInitializationRendersInCleanProcessState()
    {
        LicenseManager.Reset();
        LicenseManager.SetLicense(LicenseType.OpenSource);

        using var qrCodeData = QRCodeGenerator.GenerateQrCode("https://github.com/mahdiit", QRCodeGenerator.ECCLevel.M);
        using var svgRenderer = new Gufel.QrRender.Providers.SvgQrCode(
            new StaticResourceRepository(new LogoLoader(new StaticLogoRepository())));
        svgRenderer.SetQRCodeData(qrCodeData);

        var svg = svgRenderer.GetGraphic(templateId: 1).SvgContent;

        Assert.NotEmpty(svg);
    }
}
