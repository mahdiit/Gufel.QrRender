using System.Text.Json;
using System.Text.Json.Serialization;

namespace Gufel.QrRender.Models.Storage.Model;

public sealed record DesignPack
{
    public const int CurrentVersion = 1;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        NumberHandling = JsonNumberHandling.AllowReadingFromString,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    private readonly IReadOnlyList<TemplateDataItem> _templates = [];
    private readonly IReadOnlyList<GraphicDataItem> _graphics = [];

    public int Version { get; init; } = CurrentVersion;

    public IReadOnlyList<TemplateDataItem> Templates
    {
        get => _templates;
        init => _templates = value ?? [];
    }

    public IReadOnlyList<GraphicDataItem> Graphics
    {
        get => _graphics;
        init => _graphics = value ?? [];
    }

    public static DesignPack FromJson(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
            throw new ArgumentException("Design pack JSON must not be empty.", nameof(json));

        DesignPack? pack;
        try
        {
            pack = JsonSerializer.Deserialize<DesignPack>(json, JsonOptions);
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException($"Design pack JSON is invalid: {ex.Message}", ex);
        }

        if (pack is null)
            throw new InvalidDataException("Design pack JSON must contain a design pack object.");

        pack.ValidateVersion();
        return pack;
    }

    public void ValidateVersion()
    {
        if (Version == CurrentVersion)
            return;

        throw new NotSupportedException(
            $"Design pack version {Version} is not supported. Supported design pack version: {CurrentVersion}. " +
            $"Update the pack to version {CurrentVersion}, or use a Gufel.QrRender release that supports version {Version}.");
    }
}
