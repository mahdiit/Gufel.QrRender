using Gufel.QrRender.Api.Infrastructure;
using Gufel.QrRender.Api.Infrastructure.Storage;
using Gufel.QrRender.Models;
using Gufel.QrRender.Models.Storage;
using Gufel.QrRender.Providers;
using Microsoft.AspNetCore.Mvc;
using QRCoder;

namespace Gufel.QrRender.Api.Features.Rendering.GetByTemplateId;

public sealed class GetByTemplateIdHandler(
    CatalogDbContext db,
    IRasterLogoLoader rasterLogoLoader,
    QrExportService exportService)
{
    public async Task<IActionResult> HandleAsync(
        int templateId,
        UiExportType exportType,
        UiServiceType? serviceType,
        string payload,
        QRCodeGenerator.ECCLevel level,
        CancellationToken cancellationToken = default)
    {
        var template = await RenderCatalogLoader.LoadTemplateAsync(db, templateId, cancellationToken);
        if (template is null)
        {
            var availableIds = await RenderCatalogLoader.LoadTemplateCodesAsync(db, cancellationToken);
            return ApiResults.Validation(new Dictionary<string, string[]>
            {
                ["templateId"] =
                [
                    $"Template ID {templateId} is not supported. Available template IDs: {string.Join(", ", availableIds)}."
                ]
            });
        }

        var option = RenderCatalogLoader.ToOption(template, rasterLogoLoader);
        var graphics = RenderCatalogLoader.BuildGraphicLookup(
            new[] { template.FrameAsset, template.BallAsset, template.BodyAsset }
                .Where(asset => asset is not null)
                .Select(asset => asset!));
        var repository = new RequestLocalResourceRepository(
            graphics,
            new Dictionary<int, QrRenderOption> { [template.Code] = option });

        using var qrCodeData = QRCodeGenerator.GenerateQrCode(payload, level);
        using var svgRenderer = new SvgQrCode(repository);
        svgRenderer.SetQRCodeData(qrCodeData);
        var svgContent = svgRenderer.GetGraphic(templateId: templateId).SvgContent;
        return await exportService.RenderAndReturnResultAsync(
            svgContent, exportType, serviceType, cancellationToken);
    }
}
