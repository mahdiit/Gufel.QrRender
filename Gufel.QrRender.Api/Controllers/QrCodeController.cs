using Gufel.QrRender.Models;
using Gufel.QrRender.Models.Storage;
using Gufel.QrRender.Providers;
using Gufel.QrRender.Providers.Export.Inkscape;
using Gufel.QrRender.Providers.Export.Magick;
using Gufel.QrRender.Providers.Export.Skia;
using Microsoft.AspNetCore.Mvc;
using QRCoder;
using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Text;

namespace Gufel.QrRender.Api.Controllers
{
    /// <summary>
    /// Controller for QR code related operations
    /// </summary>
    [ApiController]
    [Route("[controller]")]
    public class QrCodeController(
        IConfiguration configuration,
        IResourceRepository resourceStorage,
        IResourceCatalog resourceCatalog)
        : ControllerBase
    {
        /// <summary>
        /// Renders a QR code using one of the templates exposed by the resource catalog
        /// </summary>
        [HttpGet(Name = "GetByTemplateId")]
        public async Task<IActionResult> GetByTemplateId(
            int templateId,
            [Required] UiExportType exportType,
            UiServiceType? serviceType,
            [Required] string payload,
            [Required] QRCodeGenerator.ECCLevel level)
        {
            if (!resourceCatalog.ContainsTemplate(templateId))
            {
                var availableIds = string.Join(", ", resourceCatalog.Templates.Select(template => template.Code));
                return ValidationError(new Dictionary<string, string[]>
                {
                    ["templateId"] =
                    [
                        $"Template ID {templateId} is not supported. Available template IDs: {availableIds}."
                    ]
                });
            }

            using var qrCodeData = QRCodeGenerator.GenerateQrCode(payload, level);
            using var svgRenderer = new SvgQrCode(resourceStorage);
            svgRenderer.SetQRCodeData(qrCodeData);

            var svgContent = svgRenderer.GetGraphic(templateId: templateId).SvgContent;
            return await RenderAndReturnResult(svgContent, exportType, serviceType);
        }

        [HttpPost(Name = "GetByOption")]
        public async Task<IActionResult> GetByOption(QrRenderByOption request)
        {
            if (request.Option is null)
            {
                return ValidationError(new Dictionary<string, string[]>
                {
                    ["Option"] = ["Option is required."]
                });
            }

            var validationError = ValidateOption(request.Option);
            if (validationError != null)
                return validationError;

            var renderOption = Cast(request.Option);
            using var qrCodeData = QRCodeGenerator.GenerateQrCode(request.Payload, request.Level);
            using var svgRenderer = new SvgQrCode(resourceStorage);
            svgRenderer.SetQRCodeData(qrCodeData);

            var svgContent = svgRenderer.GetGraphic(option: renderOption).SvgContent;
            return await RenderAndReturnResult(svgContent, request.ExportType, request.ServiceType);
        }

        private IActionResult? ValidateOption(QrRenderOptionViewModel option)
        {
            var errors = new Dictionary<string, string[]>();

            if (!resourceCatalog.ContainsBodyStyle(option.Body))
            {
                errors["Option.Body"] =
                [
                    $"Body style {option.Body} is not supported. Supported body style IDs: {string.Join(", ", resourceCatalog.GetBodyStyleIds())}."
                ];
            }

            ValidateEye(option.Eyes.UpperLeft, "Option.Eyes.UpperLeft", errors);
            ValidateEye(option.Eyes.UpperRight, "Option.Eyes.UpperRight", errors);
            ValidateEye(option.Eyes.LowerLeft, "Option.Eyes.LowerLeft", errors);

            return errors.Count == 0 ? null : ValidationError(errors);
        }

        private void ValidateEye(QrEyeViewModel eye, string prefix, Dictionary<string, string[]> errors)
        {
            var frameId = eye.Frame.ToString(CultureInfo.InvariantCulture);
            if (!resourceCatalog.ContainsGraphic(frameId, QrGraphicType.Frame))
            {
                errors[$"{prefix}.Frame"] =
                [
                    $"Frame ID {frameId} is not supported. Supported frame IDs: {string.Join(", ", resourceCatalog.GetGraphicIds(QrGraphicType.Frame))}."
                ];
            }

            var ballId = eye.Ball.ToString(CultureInfo.InvariantCulture);
            if (!resourceCatalog.ContainsGraphic(ballId, QrGraphicType.Ball))
            {
                errors[$"{prefix}.Ball"] =
                [
                    $"Ball ID {ballId} is not supported. Supported ball IDs: {string.Join(", ", resourceCatalog.GetGraphicIds(QrGraphicType.Ball))}."
                ];
            }
        }

        private static BadRequestObjectResult ValidationError(Dictionary<string, string[]> errors)
        {
            return new BadRequestObjectResult(new ValidationProblemDetails(errors)
            {
                Status = StatusCodes.Status400BadRequest
            });
        }

        private static QrRenderOption Cast(QrRenderOptionViewModel requestOption)
        {
            var option = new QrRenderOption
            {
                Body = requestOption.Body,
                BoxSize = requestOption.BoxSize,
                Colors = new QrColors
                {
                    Body = requestOption.Colors.Body.FromHtml(),
                    Background = requestOption.Colors.Background.FromHtml(),
                    BackgroundType = requestOption.Colors.BackgroundType,
                    Gradient = requestOption.Colors.Gradient?.FromHtml()
                },
                Eyes = new QrEyes
                {
                    HasGradient = requestOption.Eyes.HasGradient,
                    LowerLeft = Cast(requestOption.Eyes.LowerLeft),
                    UpperLeft = Cast(requestOption.Eyes.UpperLeft),
                    UpperRight = Cast(requestOption.Eyes.UpperRight)
                }
            };

            if (requestOption.QuietZone is { } quietZone)
                option.QuietZone = quietZone;
            if (requestOption.QuietZoneModules is { } quietZoneModules)
                option.QuietZoneModules = quietZoneModules;

            return option;
        }

        private static QrEye Cast(QrEyeViewModel eye)
        {
            return new QrEye
            {
                Ball = eye.Ball,
                BallColor = eye.BallColor.FromHtml(),
                Frame = eye.Frame,
                FrameColor = eye.FrameColor.FromHtml()
            };
        }

        private async Task<IActionResult> RenderAndReturnResult(string svgContent, UiExportType exportType, UiServiceType? serviceType)
        {
            if (exportType == UiExportType.Svg)
                return File(Encoding.UTF8.GetBytes(svgContent), "image/svg+xml", "output.svg");

            var effectiveService = serviceType ?? UiServiceType.SkiaSharp;
            if (effectiveService == UiServiceType.SkiaSharp)
                return RenderWithSkiaSharp(svgContent, exportType);

            if (effectiveService == UiServiceType.Inkscape && configuration["INKSCAPE_PATH"] == null)
                return NotFound(new { Error = "INKSCAPE_PATH variable not found" });

            var dir = Directory.CreateTempSubdirectory("qrrender-");
            try
            {
                var svgPath = Path.Combine(dir.FullName, "output.svg");
                var png = exportType == UiExportType.Png;
                var exportFile = Path.ChangeExtension(svgPath, png ? ".png" : ".pdf");
                await System.IO.File.WriteAllTextAsync(svgPath, svgContent, HttpContext.RequestAborted);
                await ConvertSvg(svgPath, exportFile, exportType, effectiveService);
                var bytes = await System.IO.File.ReadAllBytesAsync(exportFile, HttpContext.RequestAborted);
                return File(bytes, png ? "image/png" : "application/pdf", Path.GetFileName(exportFile));
            }
            finally
            {
                dir.Delete(recursive: true);
            }
        }

        private static FileContentResult RenderWithSkiaSharp(string svgContent, UiExportType exportType)
        {
            using var svgStream = new MemoryStream(Encoding.UTF8.GetBytes(svgContent), writable: false);
            using var output = new MemoryStream();

            if (exportType == UiExportType.Png)
            {
                SkiaSharpExport.SvgToPng(svgStream, output, "output.svg");
                return new FileContentResult(output.ToArray(), "image/png") { FileDownloadName = "output.png" };
            }

            SkiaSharpExport.SvgToPdf(svgStream, output, "output.svg");
            return new FileContentResult(output.ToArray(), "application/pdf") { FileDownloadName = "output.pdf" };
        }

        private async Task ConvertSvg(string svgPath, string exportFile, UiExportType exportType, UiServiceType serviceType)
        {
            switch (serviceType)
            {
                case UiServiceType.Inkscape:
                    {
                        var inkscape = new InkscapeExportBuilder(configuration["INKSCAPE_PATH"]!);
                        inkscape.ExportType([exportType == UiExportType.Pdf ? InkscapeExportTypes.pdf : InkscapeExportTypes.png]);
                        inkscape.InputFile(svgPath);
                        await inkscape.Execute();
                        break;
                    }
                case UiServiceType.MagicNet when exportType == UiExportType.Pdf:
                    MagickNetExport.SvgToPdf(svgPath, exportFile);
                    break;
                case UiServiceType.MagicNet:
                    MagickNetExport.SvgToPng(svgPath, exportFile);
                    break;
                case UiServiceType.SkiaSharp when exportType == UiExportType.Pdf:
                    SkiaSharpExport.SvgToPdf(svgPath, exportFile);
                    break;
                case UiServiceType.SkiaSharp:
                    SkiaSharpExport.SvgToPng(svgPath, exportFile);
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(serviceType), serviceType, null);
            }
        }
    }
}
