using System.Text;
using Gufel.QrRender.Providers.Export.Inkscape;
using Gufel.QrRender.Providers.Export.Magick;
using Gufel.QrRender.Providers.Export.Skia;
using Microsoft.AspNetCore.Mvc;

namespace Gufel.QrRender.Api.Features.Rendering;

public sealed class QrExportService(IConfiguration configuration)
{
    public async Task<IActionResult> RenderAndReturnResultAsync(
        string svgContent,
        UiExportType exportType,
        UiServiceType? serviceType,
        CancellationToken cancellationToken = default)
    {
        if (exportType == UiExportType.Svg)
            return FileBytes(Encoding.UTF8.GetBytes(svgContent), "image/svg+xml", "output.svg");

        var effectiveService = serviceType ?? UiServiceType.SkiaSharp;
        if (effectiveService == UiServiceType.SkiaSharp)
            return RenderWithSkiaSharp(svgContent, exportType);

        if (effectiveService == UiServiceType.Inkscape && configuration["INKSCAPE_PATH"] == null)
            return new NotFoundObjectResult(new { Error = "INKSCAPE_PATH variable not found" });

        var dir = Directory.CreateTempSubdirectory("qrrender-");
        try
        {
            var svgPath = Path.Combine(dir.FullName, "output.svg");
            var png = exportType == UiExportType.Png;
            var exportFile = Path.ChangeExtension(svgPath, png ? ".png" : ".pdf");
            await System.IO.File.WriteAllTextAsync(svgPath, svgContent, cancellationToken);
            await ConvertSvgAsync(svgPath, exportFile, exportType, effectiveService);
            var bytes = await System.IO.File.ReadAllBytesAsync(exportFile, cancellationToken);
            return FileBytes(bytes, png ? "image/png" : "application/pdf", Path.GetFileName(exportFile));
        }
        finally
        {
            dir.Delete(recursive: true);
        }
    }

    private static FileContentResult FileBytes(byte[] content, string contentType, string fileName)
    {
        return new FileContentResult(content, contentType) { FileDownloadName = fileName };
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

    private async Task ConvertSvgAsync(
        string svgPath,
        string exportFile,
        UiExportType exportType,
        UiServiceType serviceType)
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
            default:
                throw new ArgumentOutOfRangeException(nameof(serviceType), serviceType, null);
        }
    }
}
