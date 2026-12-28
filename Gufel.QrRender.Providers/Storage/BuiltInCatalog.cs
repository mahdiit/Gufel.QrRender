using System.Text.Json;
using System.Text.Json.Serialization;
using Gufel.QrRender.Models.Storage.Model;

namespace Gufel.QrRender.Providers.Storage;

/// <summary>
/// Exposes the catalog shipped inside the core package so the API host can seed its database
/// without duplicating resource files.
/// </summary>
public static class BuiltInCatalog
{
    private static readonly JsonSerializerOptions Options = new()
    {
        NumberHandling = JsonNumberHandling.AllowReadingFromString
    };

    public static IReadOnlyList<string> LogoFileNames { get; } =
    [
        "bitcoin.svg",
        "facebook.svg",
        "instagram.svg",
        "like.svg",
        "linkedin.svg",
        "twitter.svg",
        "youtube.svg"
    ];

    public static DesignPack LoadDesignPack()
    {
        return new DesignPack
        {
            Version = DesignPack.CurrentVersion,
            Graphics = JsonSerializer.Deserialize<IReadOnlyList<GraphicDataItem>>(
                Properties.Resources.GraphicData, Options)!,
            Templates = JsonSerializer.Deserialize<IReadOnlyList<TemplateDataItem>>(
                Properties.Resources.Template, Options)!
        };
    }

    public static IReadOnlyList<BuiltInLogo> LoadLogos()
    {
        var logos = new List<BuiltInLogo>(LogoFileNames.Count);
        foreach (var fileName in LogoFileNames)
        {
            if (!StaticLogoRepository.TryGetEmbeddedContent(fileName, out var content))
                throw new InvalidDataException($"Built-in logo '{fileName}' was not found in the embedded resources.");

            logos.Add(new BuiltInLogo(fileName, content));
        }

        return logos;
    }
}

public sealed record BuiltInLogo(string FileName, byte[] Content);
