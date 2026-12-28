using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Gufel.QrRender.Models.Storage;
using Gufel.QrRender.Providers.Storage;
using ImageMagick;

namespace Gufel.QrRender.Api.Features.Assets.Validation;

public sealed class LogoContentValidator(IRasterLogoLoader rasterLogoLoader)
{
    public const int MaxLogoBytes = 1_000_000;

    private static readonly Regex Base64Pattern = new(
        @"^[A-Za-z0-9+/]*={0,2}$",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);

    private static readonly HashSet<string> SupportedMediaTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "image/svg+xml", "image/png", "image/jpeg", "image/gif", "image/bmp", "image/webp", "image/tiff"
    };

    public LogoValidationResult Validate(string? mediaType, string? contentBase64)
    {
        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);
        if (string.IsNullOrWhiteSpace(mediaType))
        {
            errors["logo.mediaType"] = ["Logo media type is required."];
        }
        else if (!SupportedMediaTypes.Contains(mediaType.Trim()))
        {
            errors["logo.mediaType"] =
            [
                $"Unsupported logo media type '{mediaType}'. Supported media types: " +
                "image/svg+xml, image/png, image/jpeg, image/gif, image/bmp, image/webp, image/tiff."
            ];
        }

        if (string.IsNullOrWhiteSpace(contentBase64))
        {
            errors["logo.contentBase64"] = ["Logo content is required."];
            return new LogoValidationResult(null, null, errors);
        }

        if (contentBase64.Length % 4 != 0 || !Base64Pattern.IsMatch(contentBase64))
        {
            errors["logo.contentBase64"] = ["Logo content must be valid base64."];
            return new LogoValidationResult(null, null, errors);
        }

        byte[] content;
        try
        {
            content = Convert.FromBase64String(contentBase64);
        }
        catch (FormatException)
        {
            errors["logo.contentBase64"] = ["Logo content must be valid base64."];
            return new LogoValidationResult(null, null, errors);
        }

        if (content.Length > MaxLogoBytes)
        {
            errors["logo.contentBase64"] = [$"Logo content must not exceed {MaxLogoBytes} bytes."];
            return new LogoValidationResult(null, null, errors);
        }

        if (errors.Count > 0)
            return new LogoValidationResult(null, null, errors);

        var normalizedMediaType = mediaType!.Trim().ToLowerInvariant();
        if (normalizedMediaType == "image/svg+xml")
        {
            if (!TryDecodeUtf8(content, out var svg))
            {
                errors["logo.contentBase64"] = ["SVG logo content must be valid UTF-8."];
                return new LogoValidationResult(null, null, errors);
            }

            var svgError = SvgContentValidator.ValidateLogo(svg);
            if (svgError is not null)
            {
                errors["logo.contentBase64"] = [svgError];
                return new LogoValidationResult(null, null, errors);
            }

            try
            {
                LogoParser.ParseSvg(svg);
            }
            catch (Exception ex) when (ex is ArgumentException or InvalidDataException or FormatException or OverflowException)
            {
                errors["logo.contentBase64"] = [$"SVG logo content is invalid: {ex.Message}"];
                return new LogoValidationResult(null, null, errors);
            }

            return new LogoValidationResult(normalizedMediaType, content, errors);
        }

        var detected = MagickFormatInfo.Create(content)?.Format;
        var detectedMediaType = detected switch
        {
            MagickFormat.Jpeg => "image/jpeg",
            MagickFormat.Png => "image/png",
            MagickFormat.Gif => "image/gif",
            MagickFormat.Bmp or MagickFormat.Bmp2 or MagickFormat.Bmp3 => "image/bmp",
            MagickFormat.WebP => "image/webp",
            MagickFormat.Tiff => "image/tiff",
            _ => null
        };
        if (detectedMediaType is null)
        {
            errors["logo.contentBase64"] = ["Unsupported raster logo format."];
            return new LogoValidationResult(null, null, errors);
        }

        if (!string.Equals(detectedMediaType, normalizedMediaType, StringComparison.OrdinalIgnoreCase))
        {
            errors["logo.mediaType"] =
            [
                $"Logo media type '{normalizedMediaType}' does not match the uploaded content ('{detectedMediaType}')."
            ];
            return new LogoValidationResult(null, null, errors);
        }

        try
        {
            rasterLogoLoader.Load(content);
        }
        catch (Exception ex) when (ex is InvalidDataException or ArgumentException or OverflowException)
        {
            errors["logo.contentBase64"] = [ex.Message];
            return new LogoValidationResult(null, null, errors);
        }

        return new LogoValidationResult(normalizedMediaType, content, errors);
    }

    private static bool TryDecodeUtf8(byte[] content, out string text)
    {
        try
        {
            text = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true)
                .GetString(content);
            return true;
        }
        catch (DecoderFallbackException)
        {
            text = string.Empty;
            return false;
        }
    }
}

public sealed record LogoValidationResult(
    string? MediaType,
    byte[]? Content,
    IReadOnlyDictionary<string, string[]> Errors)
{
    public bool IsValid => Errors.Count == 0;
}
