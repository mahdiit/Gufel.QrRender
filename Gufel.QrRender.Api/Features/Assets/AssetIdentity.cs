using System.Globalization;
using System.Text.RegularExpressions;
using Gufel.QrRender.Api.Infrastructure.Storage;

namespace Gufel.QrRender.Api.Features.Assets;

public static class AssetIdentity
{
    private static readonly Regex CanonicalBytePattern = new(
        @"^(0|[1-9][0-9]{0,2})$",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);

    public static string BuildId(AssetKind kind, string key)
    {
        var prefix = kind switch
        {
            AssetKind.Frame => "frame",
            AssetKind.Ball => "ball",
            AssetKind.Body => "body",
            AssetKind.Logo => "logo",
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unsupported asset kind.")
        };
        return $"{prefix}-{key}";
    }

    public static bool TryParseId(string? id, out AssetKind kind, out string key, out string? error)
    {
        kind = default;
        key = string.Empty;
        error = null;

        if (string.IsNullOrWhiteSpace(id))
        {
            error = "Asset ID is required.";
            return false;
        }

        var separator = id.IndexOf('-', StringComparison.Ordinal);
        if (separator <= 0 || separator == id.Length - 1)
        {
            error = "Asset ID must use one of the prefixes frame-, ball-, body-, or logo-.";
            return false;
        }

        var prefix = id[..separator];
        key = id[(separator + 1)..];

        switch (prefix)
        {
            case "frame":
                kind = AssetKind.Frame;
                break;
            case "ball":
                kind = AssetKind.Ball;
                break;
            case "body":
                kind = AssetKind.Body;
                break;
            case "logo":
                kind = AssetKind.Logo;
                error = ValidateLogoFileName(key);
                return error is null;
            default:
                error = $"Unsupported asset ID prefix '{prefix}'. Supported prefixes: frame-, ball-, body-, logo-.";
                return false;
        }

        if (!TryParseKey(key, out var value))
        {
            error = kind == AssetKind.Body
                ? "Body asset key must be a canonical byte between 1 and 255."
                : $"{kind} asset key must be a canonical byte between 0 and 255.";
            return false;
        }

        if (kind == AssetKind.Body && value == 0)
        {
            error = "Body style zero is rendered directly and cannot be stored as an asset.";
            return false;
        }

        return true;
    }

    public static bool TryParseKey(string? key, out byte value)
    {
        value = 0;
        return !string.IsNullOrEmpty(key)
               && CanonicalBytePattern.IsMatch(key)
               && byte.TryParse(key, NumberStyles.None, CultureInfo.InvariantCulture, out value);
    }

    public static string? ValidateLogoFileName(string? fileName)
    {
        if (string.IsNullOrEmpty(fileName))
            return "Logo file name is required.";

        if (fileName.Length > 255)
            return "Logo file name must not exceed 255 characters.";

        if (!string.Equals(fileName, fileName.Trim(), StringComparison.Ordinal))
            return "Logo file name must not contain leading or trailing whitespace.";

        if (fileName is "." or "..")
            return "Logo file name must be a simple file name.";

        foreach (var character in fileName)
        {
            if (char.IsControl(character) || character is '/' or '\\' or ':' or '*' or '?' or '"' or '<' or '>' or '|')
                return "Logo file name must be a simple file name without path separators or reserved characters.";
        }

        if (fileName.EndsWith('.'))
            return "Logo file name must not end with a dot.";

        return null;
    }
}
