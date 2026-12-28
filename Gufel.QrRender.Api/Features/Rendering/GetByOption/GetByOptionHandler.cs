using System.Globalization;
using Gufel.QrRender.Api.Infrastructure;
using Gufel.QrRender.Api.Infrastructure.Storage;
using Gufel.QrRender.Api.Infrastructure.Storage.Entities;
using Gufel.QrRender.Models;
using Gufel.QrRender.Providers;
using Microsoft.AspNetCore.Mvc;
using QRCoder;

namespace Gufel.QrRender.Api.Features.Rendering.GetByOption;

public sealed class GetByOptionHandler(
    CatalogDbContext db,
    QrExportService exportService)
{
    public async Task<IActionResult> HandleAsync(
        QrRenderByOption request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (request.Option is null)
        {
            return ApiResults.Validation(new Dictionary<string, string[]>
            {
                ["Option"] = ["Option is required."]
            });
        }

        var option = request.Option;
        var assetIds = CollectAssetIds(option);
        var assets = await RenderCatalogLoader.LoadAssetsAsync(db, assetIds, cancellationToken);
        var assetsById = assets.ToDictionary(asset => asset.Id, StringComparer.Ordinal);

        var errors = new Dictionary<string, string[]>();
        var availability = new Lazy<Task<CatalogAvailability>>(
            () => RenderCatalogLoader.LoadAvailabilityAsync(db, cancellationToken));

        var hasBodyError = option.Body != 0
                           && !HasAsset(assetsById, $"body-{option.Body}", AssetKind.Body);
        if (hasBodyError)
        {
            var current = await availability.Value;
            errors["Option.Body"] =
            [
                $"Body style {option.Body} is not supported. Supported body style IDs: {string.Join(", ", current.BodyStyleIds)}."
            ];
        }

        await ValidateEyeAsync(
            option.Eyes.UpperLeft,
            "Option.Eyes.UpperLeft",
            assetsById,
            availability,
            errors);
        await ValidateEyeAsync(
            option.Eyes.UpperRight,
            "Option.Eyes.UpperRight",
            assetsById,
            availability,
            errors);
        await ValidateEyeAsync(
            option.Eyes.LowerLeft,
            "Option.Eyes.LowerLeft",
            assetsById,
            availability,
            errors);

        if (option.Colors.BackgroundType is QrColorType.LinearGradient or QrColorType.RadialGradient
            && string.IsNullOrWhiteSpace(option.Colors.Gradient))
        {
            errors["Option.Colors.Gradient"] = ["Colors.Gradient is required for linear and radial gradients."];
        }
        else if (!Enum.IsDefined(option.Colors.BackgroundType))
        {
            errors["Option.Colors.BackgroundType"] =
            [
                $"Unsupported background type '{option.Colors.BackgroundType}'. Supported values: Solid, LinearGradient, RadialGradient."
            ];
        }

        if (errors.Count > 0)
            return ApiResults.Validation(errors);

        var renderOption = Cast(option);
        var graphics = RenderCatalogLoader.BuildGraphicLookup(assets);
        var repository = new RequestLocalResourceRepository(graphics);

        using var qrCodeData = QRCodeGenerator.GenerateQrCode(request.Payload, request.Level);
        using var svgRenderer = new SvgQrCode(repository);
        svgRenderer.SetQRCodeData(qrCodeData);
        var svgContent = svgRenderer.GetGraphic(option: renderOption).SvgContent;
        return await exportService.RenderAndReturnResultAsync(
            svgContent, request.ExportType, request.ServiceType, cancellationToken);
    }

    private static bool HasAsset(
        Dictionary<string, AssetEntity> assets,
        string id,
        AssetKind kind)
    {
        return assets.TryGetValue(id, out var asset) && asset.Kind == kind;
    }

    private static HashSet<string> CollectAssetIds(QrRenderOptionViewModel option)
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        if (option.Body != 0)
            ids.Add($"body-{option.Body}");

        AddEye(ids, option.Eyes.UpperLeft);
        AddEye(ids, option.Eyes.UpperRight);
        AddEye(ids, option.Eyes.LowerLeft);
        return ids;
    }

    private static void AddEye(HashSet<string> ids, QrEyeViewModel eye)
    {
        ids.Add($"frame-{eye.Frame.ToString(CultureInfo.InvariantCulture)}");
        ids.Add($"ball-{eye.Ball.ToString(CultureInfo.InvariantCulture)}");
    }

    private static async Task ValidateEyeAsync(
        QrEyeViewModel eye,
        string prefix,
        Dictionary<string, AssetEntity> assets,
        Lazy<Task<CatalogAvailability>> availability,
        Dictionary<string, string[]> errors)
    {
        var frameId = eye.Frame.ToString(CultureInfo.InvariantCulture);
        if (!HasAsset(assets, $"frame-{frameId}", AssetKind.Frame))
        {
            var current = await availability.Value;
            errors[$"{prefix}.Frame"] =
            [
                $"Frame ID {frameId} is not supported. Supported frame IDs: {string.Join(", ", current.FrameIds)}."
            ];
        }

        var ballId = eye.Ball.ToString(CultureInfo.InvariantCulture);
        if (!HasAsset(assets, $"ball-{ballId}", AssetKind.Ball))
        {
            var current = await availability.Value;
            errors[$"{prefix}.Ball"] =
            [
                $"Ball ID {ballId} is not supported. Supported ball IDs: {string.Join(", ", current.BallIds)}."
            ];
        }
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
}
