using System.Text;
using Gufel.QrRender.Api.Features.Rendering;
using Gufel.QrRender.Providers;
using Gufel.QrRender.Providers.Export.Skia;
using Gufel.QrRender.Providers.License;
using Gufel.QrRender.Providers.Storage;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using QRCoder;
using Xunit;

namespace Gufel.QrRender.IntegrationTests;

[Collection("QrRender")]
public class QrCodeControllerTests
{
    private static string CreateSvg()
    {
        LicenseManager.SetLicense(LicenseType.OpenSource);
        using var data = QRCodeGenerator.GenerateQrCode("sample", QRCodeGenerator.ECCLevel.H);
        using var renderer = new SvgQrCode(
            new StaticResourceRepository(new LogoLoader(new StaticLogoRepository())));
        renderer.SetQRCodeData(data);
        return renderer.GetGraphic(templateId: 1).SvgContent;
    }

    [Theory]
    [InlineData(UiExportType.Svg, "image/svg+xml", "3C737667")]
    [InlineData(UiExportType.Png, "image/png", "89504E47")]
    [InlineData(UiExportType.Pdf, "application/pdf", "25504446")]
    public async Task ExportReturnsFileContentsForEachFormat(
        UiExportType type,
        string mime,
        string signature)
    {
        var service = new QrExportService(new ConfigurationManager());

        var result = await service.RenderAndReturnResultAsync(
            CreateSvg(), type, UiServiceType.MagicNet);

        var file = Assert.IsType<FileContentResult>(result);
        Assert.Equal(mime, file.ContentType);
        Assert.Equal(signature, Convert.ToHexString(file.FileContents.AsSpan(0, 4)));
    }

    [Theory]
    [InlineData(UiExportType.Png, "image/png", "89504E47")]
    [InlineData(UiExportType.Pdf, "application/pdf", "25504446")]
    public async Task DefaultServiceTypeUsesSkiaSharpForConvertedResponses(
        UiExportType type,
        string mime,
        string signature)
    {
        var service = new QrExportService(new ConfigurationManager());
        var svg = CreateSvg();

        var result = await service.RenderAndReturnResultAsync(svg, type, null);

        var file = Assert.IsType<FileContentResult>(result);
        Assert.Equal(mime, file.ContentType);
        Assert.Equal(type == UiExportType.Png ? "output.png" : "output.pdf", file.FileDownloadName);
        Assert.Equal(signature, Convert.ToHexString(file.FileContents.AsSpan(0, 4)));
        using var svgStream = new MemoryStream(Encoding.UTF8.GetBytes(svg));
        using var output = new MemoryStream();
        if (type == UiExportType.Png)
            SkiaSharpExport.SvgToPng(svgStream, output, "output.svg");
        else
            SkiaSharpExport.SvgToPdf(svgStream, output, "output.svg");
        Assert.Equal(output.ToArray(), file.FileContents);
    }

    [Fact]
    public async Task SvgExportReturnsOutputSvgDirectly()
    {
        var service = new QrExportService(new ConfigurationManager());
        var svg = CreateSvg();

        var result = await service.RenderAndReturnResultAsync(svg, UiExportType.Svg, null);

        var file = Assert.IsType<FileContentResult>(result);
        Assert.Equal("image/svg+xml", file.ContentType);
        Assert.Equal("output.svg", file.FileDownloadName);
        Assert.Equal(svg, Encoding.UTF8.GetString(file.FileContents));
    }

    [Theory]
    [InlineData(UiExportType.Png)]
    [InlineData(UiExportType.Pdf)]
    public async Task InkscapeServiceWithoutConfiguredPathReturnsNotFound(UiExportType exportType)
    {
        var service = new QrExportService(new ConfigurationManager());

        var result = await service.RenderAndReturnResultAsync(
            CreateSvg(), exportType, UiServiceType.Inkscape);

        var notFound = Assert.IsType<NotFoundObjectResult>(result);
        Assert.Contains("INKSCAPE_PATH", notFound.Value?.ToString() ?? string.Empty);
    }

    [Theory]
    [InlineData(UiExportType.Png)]
    [InlineData(UiExportType.Pdf)]
    public async Task ConfiguredInkscapeServiceInvokesExecutable(UiExportType exportType)
    {
        var missingExecutable = Path.Combine(Path.GetTempPath(), $"missing-inkscape-{Guid.NewGuid():N}");
        var configuration = new ConfigurationManager
        {
            ["INKSCAPE_PATH"] = missingExecutable
        };
        var service = new QrExportService(configuration);

        await Assert.ThrowsAnyAsync<Exception>(() =>
            service.RenderAndReturnResultAsync(CreateSvg(), exportType, UiServiceType.Inkscape));
    }

    [Fact]
    public async Task UnknownServiceTypeIsRejected()
    {
        var service = new QrExportService(new ConfigurationManager());

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
            service.RenderAndReturnResultAsync(
                CreateSvg(), UiExportType.Png, (UiServiceType)999));
    }
}
