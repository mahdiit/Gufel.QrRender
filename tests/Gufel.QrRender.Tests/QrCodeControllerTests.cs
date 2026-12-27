using Gufel.QrRender.Api.Controllers;
using Gufel.QrRender.Models;
using Gufel.QrRender.Models.Storage.Model;
using Gufel.QrRender.Providers.License;
using Gufel.QrRender.Providers.Storage;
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
        var resources = CreateRepository();
        var controller = CreateController(resources);

        var result = await controller.GetByTemplateId(1, type, UiServiceType.MagicNet, "sample", QRCodeGenerator.ECCLevel.H);

        var file = Assert.IsType<FileContentResult>(result);
        Assert.Equal(mime, file.ContentType);
        Assert.Equal(signature, Convert.ToHexString(file.FileContents.AsSpan(0, 4)));
    }

    [Theory]
    [InlineData(UiExportType.Png, "image/png", "89504E47")]
    [InlineData(UiExportType.Pdf, "application/pdf", "25504446")]
    public async Task DefaultServiceTypeUsesSkiaSharpForConvertedResponses(
        UiExportType type, string mime, string signature)
    {
        LicenseManager.SetLicense(LicenseType.OpenSource);
        var controller = CreateController(CreateRepository());

        var result = await controller.GetByTemplateId(1, type, null, "sample", QRCodeGenerator.ECCLevel.H);

        var file = Assert.IsType<FileContentResult>(result);
        Assert.Equal(mime, file.ContentType);
        Assert.Equal(type == UiExportType.Png ? "output.png" : "output.pdf", file.FileDownloadName);
        Assert.Equal(signature, Convert.ToHexString(file.FileContents.AsSpan(0, 4)));

        var svgResult = await controller.GetByTemplateId(1, UiExportType.Svg, null,
            "sample", QRCodeGenerator.ECCLevel.H);
        var svg = System.Text.Encoding.UTF8.GetString(Assert.IsType<FileContentResult>(svgResult).FileContents);
        using var svgStream = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(svg));
        using var output = new MemoryStream();

        if (type == UiExportType.Png)
        {
            Gufel.QrRender.Providers.Export.Skia.SkiaSharpExport.SvgToPng(svgStream, output, "output.svg");
            Assert.Equal(output.ToArray(), file.FileContents);
        }
        else
        {
            Gufel.QrRender.Providers.Export.Skia.SkiaSharpExport.SvgToPdf(svgStream, output, "output.svg");
            Assert.Equal(output.ToArray(), file.FileContents);
        }
    }

    [Theory]
    [InlineData(UiExportType.Png, "image/png", "89504E47")]
    [InlineData(UiExportType.Pdf, "application/pdf", "25504446")]
    public async Task OptionEndpointDefaultsToSkiaSharpWhenServiceIsOmitted(
        UiExportType type, string mime, string signature)
    {
        LicenseManager.SetLicense(LicenseType.OpenSource);
        var controller = CreateController(CreateRepository());

        var result = await controller.GetByOption(CreateRequest(exportType: type, serviceType: null));

        var file = Assert.IsType<FileContentResult>(result);
        Assert.Equal(mime, file.ContentType);
        Assert.Equal(signature, Convert.ToHexString(file.FileContents.AsSpan(0, 4)));
    }

    [Fact]
    public async Task MissingTemplateIdFailsValidationWithAvailableIds()
    {
        LicenseManager.SetLicense(LicenseType.OpenSource);
        var controller = CreateController(CreateRepository());

        var result = await controller.GetByTemplateId(30, UiExportType.Svg, UiServiceType.MagicNet,
            "sample", QRCodeGenerator.ECCLevel.M);

        var badRequest = Assert.IsType<BadRequestObjectResult>(result);
        var problem = Assert.IsType<ValidationProblemDetails>(badRequest.Value);
        Assert.Equal(400, problem.Status);
        Assert.True(problem.Errors.ContainsKey("templateId"));
        Assert.Contains("30", problem.Errors["templateId"][0]);
        Assert.Contains("1", problem.Errors["templateId"][0]);
        Assert.Contains("29", problem.Errors["templateId"][0]);
    }

    [Fact]
    public async Task DesignPackTemplateWithNonconsecutiveIdIsAccepted()
    {
        LicenseManager.SetLicense(LicenseType.OpenSource);
        var pack = DesignPack.FromJson(
            """
            {
              "Version": 1,
              "Templates": [
                { "Code": 105, "Name": "Pack Preset", "Body": 0, "Frame": 40, "Ball": 0 }
              ],
              "Graphics": [
                {
                  "GraphicID": "40",
                  "GraphicTypeCode": 1,
                  "GraphicData": "<rect x=\"15\" y=\"15\" width=\"70\" height=\"70\" style=\"fill:none;\" />",
                  "TopLeft": "",
                  "TopRight": "",
                  "BottomLeft": "",
                  "GraphicSize": 100
                }
              ]
            }
            """);
        var resources = new StaticResourceRepository(new LogoLoader(new StaticLogoRepository()), pack);
        var controller = CreateController(resources);

        var validResult = await controller.GetByTemplateId(105, UiExportType.Svg, UiServiceType.MagicNet,
            "sample", QRCodeGenerator.ECCLevel.M);

        Assert.IsType<FileContentResult>(validResult);

        var missingResult = await controller.GetByTemplateId(106, UiExportType.Svg, UiServiceType.MagicNet,
            "sample", QRCodeGenerator.ECCLevel.M);

        var badRequest = Assert.IsType<BadRequestObjectResult>(missingResult);
        var problem = Assert.IsType<ValidationProblemDetails>(badRequest.Value);
        Assert.Contains("106", problem.Errors["templateId"][0]);
        Assert.Contains("105", problem.Errors["templateId"][0]);
    }

    [Fact]
    public async Task DesignPackBodyStyleIsAcceptedByOptionValidation()
    {
        LicenseManager.SetLicense(LicenseType.OpenSource);
        var bodyGraphics = Enumerable.Range(0, 16)
            .Select(bits => new GraphicDataItem
            {
                GraphicID = $"22-{Convert.ToString(bits, 2).PadLeft(4, '0')}",
                GraphicTypeCode = (byte)QrGraphicType.Body,
                GraphicData = "<rect x=\"10\" y=\"10\" width=\"80\" height=\"80\" />",
                GraphicSize = 100
            })
            .ToArray();
        var pack = new DesignPack
        {
            Version = DesignPack.CurrentVersion,
            Graphics = bodyGraphics
        };
        var resources = new StaticResourceRepository(new LogoLoader(new StaticLogoRepository()), pack);
        var controller = CreateController(resources);

        var result = await controller.GetByOption(CreateRequest(body: 22));

        Assert.IsType<FileContentResult>(result);
    }

    [Theory]
    [InlineData(22, 0, 0, "Option.Body", "22")]
    [InlineData(0, 25, 0, "Option.Eyes.UpperLeft.Frame", "25")]
    [InlineData(0, 0, 28, "Option.Eyes.UpperLeft.Ball", "28")]
    public async Task UnsupportedOptionGraphicIdsFailValidation(byte body, byte frame, byte ball,
        string errorKey, string expectedId)
    {
        LicenseManager.SetLicense(LicenseType.OpenSource);
        var controller = CreateController(CreateRepository());
        var request = CreateRequest(body, frame, ball);

        var result = await controller.GetByOption(request);

        var badRequest = Assert.IsType<BadRequestObjectResult>(result);
        var problem = Assert.IsType<ValidationProblemDetails>(badRequest.Value);
        Assert.Equal(400, problem.Status);
        Assert.True(problem.Errors.ContainsKey(errorKey));
        Assert.Contains(expectedId, problem.Errors[errorKey][0]);
    }

    [Fact]
    public async Task MissingOptionFailsValidation()
    {
        LicenseManager.SetLicense(LicenseType.OpenSource);
        var controller = CreateController(CreateRepository());
        var request = CreateRequest() with { Option = null! };

        var result = await controller.GetByOption(request);

        var badRequest = Assert.IsType<BadRequestObjectResult>(result);
        var problem = Assert.IsType<ValidationProblemDetails>(badRequest.Value);
        Assert.True(problem.Errors.ContainsKey("Option"));
        Assert.Contains("required", problem.Errors["Option"][0], StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task OptionGradientIsMappedToRenderedSvg()
    {
        LicenseManager.SetLicense(LicenseType.OpenSource);
        var controller = CreateController(CreateRepository());
        var request = CreateRequest(backgroundType: QrColorType.LinearGradient, gradient: "#FF0000");

        var result = await controller.GetByOption(request);

        var file = Assert.IsType<FileContentResult>(result);
        var svg = System.Text.Encoding.UTF8.GetString(file.FileContents);
        Assert.Contains("<linearGradient", svg);
        Assert.Contains("rgb(255, 0, 0)", svg);
    }

    [Theory]
    [InlineData(UiExportType.Png)]
    [InlineData(UiExportType.Pdf)]
    public async Task InkscapeServiceWithoutConfiguredPathReturnsNotFound(UiExportType exportType)
    {
        LicenseManager.SetLicense(LicenseType.OpenSource);
        var controller = CreateController(CreateRepository());
        var request = CreateRequest(exportType: exportType, serviceType: UiServiceType.Inkscape);

        var result = await controller.GetByOption(request);

        var notFound = Assert.IsType<NotFoundObjectResult>(result);
        Assert.Contains("INKSCAPE_PATH", notFound.Value?.ToString() ?? string.Empty);
    }

    [Theory]
    [InlineData(UiExportType.Png)]
    [InlineData(UiExportType.Pdf)]
    public async Task ConfiguredInkscapeServiceInvokesExecutable(UiExportType exportType)
    {
        LicenseManager.SetLicense(LicenseType.OpenSource);
        var missingExecutable = Path.Combine(Path.GetTempPath(), $"missing-inkscape-{Guid.NewGuid():N}");
        var configuration = new ConfigurationManager
        {
            ["INKSCAPE_PATH"] = missingExecutable
        };
        var repository = CreateRepository();
        var controller = new QrCodeController(configuration, repository, repository)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };
        var request = CreateRequest(exportType: exportType, serviceType: UiServiceType.Inkscape);

        await Assert.ThrowsAnyAsync<Exception>(() => controller.GetByOption(request));
    }

    [Fact]
    public async Task UnknownServiceTypeIsRejected()
    {
        LicenseManager.SetLicense(LicenseType.OpenSource);
        var controller = CreateController(CreateRepository());
        var request = CreateRequest(exportType: UiExportType.Png, serviceType: (UiServiceType)999);

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => controller.GetByOption(request));
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData(null, 6)]
    [InlineData(0, 9)]
    [InlineData(40, 9)]
    public async Task OptionQuietZoneResolutionIsUsedForRenderedSvg(
        int? quietZone, int? quietZoneModules)
    {
        LicenseManager.SetLicense(LicenseType.OpenSource);
        var controller = CreateController(CreateRepository());
        using var data = QRCodeGenerator.GenerateQrCode("sample", QRCodeGenerator.ECCLevel.M);
        var moduleCount = data.ModuleMatrix.Count - 8;
        var boxSize = 512;
        var expectedMarginPixels = quietZone.HasValue
            ? quietZone.Value
            : (quietZoneModules ?? 4) * (boxSize / (double)moduleCount);

        var result = await controller.GetByOption(
            CreateRequest(quietZone: quietZone, quietZoneModules: quietZoneModules));

        var file = Assert.IsType<FileContentResult>(result);
        var root = System.Xml.Linq.XElement.Parse(System.Text.Encoding.UTF8.GetString(file.FileContents));
        var width = (double)root.Attribute("width")!;
        var height = (double)root.Attribute("height")!;

        Assert.Equal(boxSize + expectedMarginPixels * 2, width, 10);
        Assert.Equal(width, height, 10);
    }

    private static StaticResourceRepository CreateRepository()
    {
        return new StaticResourceRepository(new LogoLoader(new StaticLogoRepository()));
    }

    private static QrCodeController CreateController(StaticResourceRepository resources)
    {
        return new QrCodeController(new ConfigurationManager(), resources, resources)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };
    }

    private static QrRenderByOption CreateRequest(
        byte body = 0, byte frame = 0, byte ball = 0, int? quietZone = null, int? quietZoneModules = null,
        UiExportType exportType = UiExportType.Svg, UiServiceType? serviceType = UiServiceType.MagicNet,
        QrColorType backgroundType = QrColorType.Solid, string? gradient = null)
    {
        QrEyeViewModel Eye() => new()
        {
            Frame = frame,
            Ball = ball,
            FrameColor = "#000000",
            BallColor = "#000000"
        };

        return new QrRenderByOption
        {
            Payload = "sample",
            ExportType = exportType,
            ServiceType = serviceType,
            Level = QRCodeGenerator.ECCLevel.M,
            Option = new QrRenderOptionViewModel
            {
                Body = body,
                BoxSize = 512,
                QuietZone = quietZone,
                QuietZoneModules = quietZoneModules,
                Eyes = new QrEyesViewModel
                {
                    UpperLeft = Eye(),
                    UpperRight = Eye(),
                    LowerLeft = Eye()
                },
                Colors = new QrColorsViewModel
                {
                    Body = "#000000",
                    Background = "#FFFFFF",
                    BackgroundType = backgroundType,
                    Gradient = gradient
                }
            }
        };
    }
}
