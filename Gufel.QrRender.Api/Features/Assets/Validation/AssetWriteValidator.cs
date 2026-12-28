using Gufel.QrRender.Api.Infrastructure.Storage;
using Gufel.QrRender.Api.Infrastructure.Storage.Entities;

namespace Gufel.QrRender.Api.Features.Assets.Validation;

public sealed class AssetWriteValidator(LogoContentValidator logoContentValidator)
{
    public AssetWriteValidationResult Validate(AssetWriteRequest request, string? routeId = null)
    {
        ArgumentNullException.ThrowIfNull(request);

        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);

        if (routeId is not null
            && !string.Equals(request.Id, routeId, StringComparison.Ordinal))
        {
            errors["id"] = ["Asset ID in the request body must match the route ID."];
        }

        if (!AssetIdentity.TryParseId(request.Id, out var kind, out var key, out var idError))
        {
            errors["id"] = [idError ?? "Asset ID is invalid."];
            return new AssetWriteValidationResult(null, errors);
        }

        if (kind == AssetKind.Logo)
            ValidateLogo(request, kind, key, errors);
        else
            ValidateGraphics(request, kind, key, errors);

        return new AssetWriteValidationResult(
            errors.Count == 0 ? BuildEntity(request, kind, key) : null,
            errors);
    }

    private static void ValidateGraphics(
        AssetWriteRequest request,
        AssetKind kind,
        string key,
        Dictionary<string, string[]> errors)
    {
        if (request.Logo is not null)
            errors["logo"] = ["Logo content is only allowed for logo assets."];

        var graphics = request.Graphics;
        if (graphics is null || graphics.Count == 0)
        {
            errors["graphics"] = ["At least one graphic is required."];
            return;
        }

        if (kind is AssetKind.Frame or AssetKind.Ball && graphics.Count != 1)
        {
            errors["graphics"] = [$"{kind} asset must contain exactly one graphic."];
        }
        else if (kind == AssetKind.Body && graphics.Count != 16)
        {
            errors["graphics"] = ["Body style asset must contain exactly 16 variants (0000 through 1111)."];
        }

        var seen = new HashSet<string>(StringComparer.Ordinal);
        for (var index = 0; index < graphics.Count; index++)
        {
            var graphic = graphics[index];
            var prefix = $"graphics[{index}]";
            if (graphic is null)
            {
                errors[prefix] = ["Graphic entry is required."];
                continue;
            }

            var graphicId = graphic.GraphicId;
            if (string.IsNullOrWhiteSpace(graphicId))
            {
                errors[$"{prefix}.graphicId"] = ["Graphic ID is required."];
            }
            else if (kind is AssetKind.Frame or AssetKind.Ball)
            {
                if (!string.Equals(graphicId, key, StringComparison.Ordinal))
                {
                    errors[$"{prefix}.graphicId"] =
                    [
                        $"{kind} graphic ID must match the asset key '{key}'."
                    ];
                }
            }
            else
            {
                var expectedPrefix = $"{key}-";
                if (!graphicId.StartsWith(expectedPrefix, StringComparison.Ordinal)
                    || graphicId.Length != expectedPrefix.Length + 4
                    || graphicId.AsSpan(expectedPrefix.Length).IndexOfAnyExcept('0', '1') >= 0)
                {
                    errors[$"{prefix}.graphicId"] =
                    [
                        $"Body graphic ID must use the style '{key}' prefix and a four-bit suffix (for example '{key}-0000')."
                    ];
                }
                else if (!seen.Add(graphicId))
                {
                    errors[$"{prefix}.graphicId"] = [$"Duplicate body variant '{graphicId}'."];
                }
            }

            if (graphic.GraphicSize <= 0)
            {
                errors[$"{prefix}.graphicSize"] = ["Graphic size must be greater than zero."];
            }

            var svgError = SvgContentValidator.ValidateGraphicFragment(graphic.GraphicData);
            if (svgError is not null)
                errors[$"{prefix}.graphicData"] = [svgError];

            AddTransformError(errors, prefix, "topLeft", graphic.TopLeft);
            AddTransformError(errors, prefix, "topRight", graphic.TopRight);
            AddTransformError(errors, prefix, "bottomLeft", graphic.BottomLeft);
        }

        if (kind == AssetKind.Body)
        {
            var missing = new List<string>();
            for (var bits = 0; bits < 16; bits++)
            {
                var suffix = Convert.ToString(bits, 2).PadLeft(4, '0');
                var expectedId = $"{key}-{suffix}";
                if (!seen.Contains(expectedId))
                    missing.Add(expectedId);
            }

            if (missing.Count > 0)
            {
                var existing = errors.TryGetValue("graphics", out var current) ? current.ToList() : [];
                existing.Add($"Missing body variants: {string.Join(", ", missing)}.");
                errors["graphics"] = [.. existing];
            }
        }
    }

    private void ValidateLogo(
        AssetWriteRequest request,
        AssetKind kind,
        string key,
        Dictionary<string, string[]> errors)
    {
        if (request.Graphics is { Count: > 0 })
            errors["graphics"] = ["Logo assets must not include graphics."];

        var logo = request.Logo;
        if (logo is null)
        {
            errors["logo"] = ["Logo content is required."];
            return;
        }

        var fileNameError = AssetIdentity.ValidateLogoFileName(logo.FileName);
        if (fileNameError is not null)
            errors["logo.fileName"] = [fileNameError];
        else if (!string.Equals(logo.FileName, key, StringComparison.Ordinal))
            errors["logo.fileName"] = ["Logo file name must match the asset ID."];

        var result = logoContentValidator.Validate(logo.MediaType, logo.ContentBase64);
        foreach (var pair in result.Errors)
            errors[pair.Key] = pair.Value;
    }

    private static void AddTransformError(
        Dictionary<string, string[]> errors,
        string prefix,
        string property,
        string? value)
    {
        var error = SvgContentValidator.ValidateOptionalTransform(value);
        if (error is not null)
            errors[$"{prefix}.{property}"] = [error];
    }

    private static AssetEntity BuildEntity(AssetWriteRequest request, AssetKind kind, string key)
    {
        if (kind == AssetKind.Logo)
        {
            var logo = request.Logo!;
            return new AssetEntity
            {
                Id = request.Id!,
                Kind = kind,
                Key = key,
                MediaType = logo.MediaType!.Trim().ToLowerInvariant(),
                Content = Convert.FromBase64String(logo.ContentBase64!)
            };
        }

        var graphics = request.Graphics!
            .OrderBy(graphic => graphic.GraphicId, StringComparer.Ordinal)
            .Select(graphic => new GraphicEntity
            {
                AssetId = request.Id!,
                GraphicId = graphic.GraphicId!,
                Code = graphic.Code,
                GraphicData = graphic.GraphicData!,
                GraphicSize = graphic.GraphicSize,
                TopLeft = graphic.TopLeft,
                TopRight = graphic.TopRight,
                BottomLeft = graphic.BottomLeft
            })
            .ToList();
        return new AssetEntity
        {
            Id = request.Id!,
            Kind = kind,
            Key = key,
            Graphics = graphics
        };
    }
}

public sealed record AssetWriteValidationResult(
    AssetEntity? Entity,
    IReadOnlyDictionary<string, string[]> Errors)
{
    public bool IsValid => Errors.Count == 0 && Entity is not null;

    public Dictionary<string, string[]> ToErrorDictionary()
        => Errors.ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal);
}
