using Gufel.QrRender.Providers.License;
using Gufel.QrRender.Providers.Storage;
using Gufel.QrRender.Api.Controllers;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using QRCoder;
using Xunit;

namespace Gufel.QrRender.Tests;

[Collection("QrRender")]
public class QrCodeControllerTests
{
    [Theory]
    [InlineData(UiExportType.Svg, "image/svg+xml", "3C737667")]
    [InlineData(UiExportType.Png, "image/png", "89504E47")]
    [InlineData(UiExportType.Pdf, "application/pdf", "25504446")]
    public async Task ExportReturnsFileContentsWithoutAWebRoot(UiExportType type, string mime, string signature)
    {
        LicenseManager.SetLicense(LicenseType.OpenSource);
        var resources = new StaticResourceRepository(new LogoLoader(new StaticLogoRepository()));
        var controller = new QrCodeController(new ConfigurationManager(), resources)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };

        var result = await controller.GetByTemplateId(1, type, UiServiceType.MagicNet, "sample", QRCodeGenerator.ECCLevel.H);

        var file = Assert.IsType<FileContentResult>(result);
        Assert.Equal(mime, file.ContentType);
        Assert.Equal(signature, Convert.ToHexString(file.FileContents.AsSpan(0, 4)));
    }
}
