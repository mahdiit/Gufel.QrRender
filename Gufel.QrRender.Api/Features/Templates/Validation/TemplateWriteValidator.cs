using System.Globalization;
using System.Text.RegularExpressions;
using Gufel.QrRender.Api.Features.Assets;
using Gufel.QrRender.Api.Infrastructure.Storage;
using Gufel.QrRender.Api.Infrastructure.Storage.Entities;
using Microsoft.EntityFrameworkCore;

namespace Gufel.QrRender.Api.Features.Templates.Validation;

public sealed class TemplateWriteValidator(CatalogDbContext db)
{
    private static readonly Regex ColorPattern = new(
        @"^#?(?:[0-9A-Fa-f]{3}|[0-9A-Fa-f]{6})\z",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);

    public async Task<TemplateWriteValidationResult> ValidateAsync(
        TemplateWriteRequest request,
        int? routeCode = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);

        if (request.Code <= 0)
            errors["code"] = ["Template code must be greater than zero."];
        if (routeCode is not null && request.Code != routeCode.Value)
            errors["code"] = ["Template code in the request body must match the route code."];

        var name = request.Name;
        if (string.IsNullOrWhiteSpace(name))
            errors["name"] = ["Template name is required."];
        else if (name.Length > 200)
            errors["name"] = ["Template name must not exceed 200 characters."];

        ValidateColor(request.BodyColor, "bodyColor", errors);
        ValidateColor(request.FrameColor, "frameColor", errors);
        ValidateColor(request.BallColor, "ballColor", errors);
        ValidateColor(request.BackgroundColor, "backgroundColor", errors);
        ValidateOptionalColor(request.LogoBackground, "logoBackground", errors);

        if (request.LogoPadding is { } logoPadding && (!double.IsFinite(logoPadding) || logoPadding < 0))
            errors["logoPadding"] = ["Logo padding must be finite and zero or greater."];

        var hasGradientColor = !string.IsNullOrWhiteSpace(request.BodyColorGradient);
        if (hasGradientColor)
            ValidateColor(request.BodyColorGradient, "bodyColorGradient", errors);

        if (request.GradientType is not null and not (0 or 1 or 2))
            errors["gradientType"] = ["Gradient type must be 0 (Solid), 1 (LinearGradient), or 2 (RadialGradient)."];

        if (request.GradientOnEyes is not null and not (0 or 1))
            errors["gradientOnEyes"] = ["Gradient on eyes must be 0 or 1."];

        if (request.GradientType is 1 or 2 && !hasGradientColor)
            errors["bodyColorGradient"] = ["A gradient color is required for linear and radial gradients."];

        if (request.QuietZonePixel is < 0)
            errors["quietZonePixel"] = ["Quiet zone pixel value must be zero or greater."];
        if (request.QuietZoneModules is < 0)
            errors["quietZoneModules"] = ["Quiet zone module value must be zero or greater."];

        var frame = request.Frame ?? 0;
        if (frame is < 0 or > 255)
            errors["frame"] = ["Frame key must be between 0 and 255."];

        var ball = request.Ball ?? 0;
        if (ball is < 0 or > 255)
            errors["ball"] = ["Ball key must be between 0 and 255."];

        var body = request.Body ?? 0;
        if (body is < 0 or > 255)
            errors["body"] = ["Body style key must be between 0 and 255."];

        var logo = string.IsNullOrWhiteSpace(request.Logo) ? null : request.Logo;
        if (logo is not null)
        {
            var logoNameError = AssetIdentity.ValidateLogoFileName(logo);
            if (logoNameError is not null)
                errors["logo"] = [logoNameError];
        }

        if (errors.Count == 0)
            await ValidateReferencesAsync(
                frame, ball, body, logo, errors, cancellationToken);

        return new TemplateWriteValidationResult(
            errors.Count == 0
                ? BuildEntity(request, frame, ball, body, logo)
                : null,
            errors);
    }

    private async Task ValidateReferencesAsync(
        int frame,
        int ball,
        int body,
        string? logo,
        Dictionary<string, string[]> errors,
        CancellationToken cancellationToken)
    {
        var frameId = $"frame-{frame}";
        var ballId = $"ball-{ball}";
        var bodyId = body == 0 ? null : $"body-{body}";
        var logoId = logo is null ? null : $"logo-{logo}";

        var referencedIds = new[] { frameId, ballId, bodyId, logoId }
            .Where(id => id is not null)
            .Select(id => id!)
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        var assets = await db.Assets
            .AsNoTracking()
            .Where(asset => referencedIds.Contains(asset.Id))
            .Select(asset => new { asset.Id, asset.Kind })
            .ToDictionaryAsync(asset => asset.Id, asset => asset.Kind, StringComparer.Ordinal,
                cancellationToken);

        if (!assets.TryGetValue(frameId, out var frameKind) || frameKind != AssetKind.Frame)
            errors["frame"] = [$"Referenced frame asset '{frameId}' was not found or is not a frame asset."];

        if (!assets.TryGetValue(ballId, out var ballKind) || ballKind != AssetKind.Ball)
            errors["ball"] = [$"Referenced ball asset '{ballId}' was not found or is not a ball asset."];

        if (bodyId is not null
            && (!assets.TryGetValue(bodyId, out var bodyKind) || bodyKind != AssetKind.Body))
            errors["body"] = [$"Referenced body asset '{bodyId}' was not found or is not a body asset."];

        if (logoId is not null
            && (!assets.TryGetValue(logoId, out var logoKind) || logoKind != AssetKind.Logo))
            errors["logo"] = [$"Referenced logo asset '{logoId}' was not found or is not a logo asset."];
    }

    private static void ValidateColor(string? value, string field, Dictionary<string, string[]> errors)
    {
        if (string.IsNullOrWhiteSpace(value))
            errors[field] = ["A color value is required."];
        else if (!ColorPattern.IsMatch(value))
            errors[field] = ["Color must be a 3- or 6-digit hexadecimal HTML color."];
    }

    private static void ValidateOptionalColor(string? value, string field, Dictionary<string, string[]> errors)
    {
        if (string.IsNullOrWhiteSpace(value))
            return;
        if (!ColorPattern.IsMatch(value))
            errors[field] = ["Color must be a 3- or 6-digit hexadecimal HTML color."];
    }

    private static TemplateEntity BuildEntity(
        TemplateWriteRequest request,
        int frame,
        int ball,
        int body,
        string? logo)
    {
        return new TemplateEntity
        {
            Code = request.Code,
            Name = request.Name!,
            BodyColor = request.BodyColor,
            FrameColor = request.FrameColor,
            BallColor = request.BallColor,
            BackgroundColor = request.BackgroundColor,
            QuietZonePixel = request.QuietZonePixel,
            QuietZoneModules = request.QuietZoneModules,
            BodyColorGradient = string.IsNullOrWhiteSpace(request.BodyColorGradient)
                ? null
                : request.BodyColorGradient,
            GradientOnEyes = request.GradientOnEyes is null ? null : (byte)request.GradientOnEyes.Value,
            GradientType = request.GradientType is null ? null : (byte)request.GradientType.Value,
            LogoBackground = string.IsNullOrWhiteSpace(request.LogoBackground) ? null : request.LogoBackground,
            LogoPadding = request.LogoPadding,
            FrameAssetId = $"frame-{frame}",
            FrameAssetKind = AssetKind.Frame,
            BallAssetId = $"ball-{ball}",
            BallAssetKind = AssetKind.Ball,
            BodyAssetId = body == 0 ? null : $"body-{body}",
            BodyAssetKind = body == 0 ? null : AssetKind.Body,
            LogoAssetId = logo is null ? null : $"logo-{logo}",
            LogoAssetKind = logo is null ? null : AssetKind.Logo
        };
    }
}

public sealed record TemplateWriteValidationResult(
    TemplateEntity? Entity,
    IReadOnlyDictionary<string, string[]> Errors)
{
    public bool IsValid => Errors.Count == 0 && Entity is not null;

    public Dictionary<string, string[]> ToErrorDictionary()
        => Errors.ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal);
}
