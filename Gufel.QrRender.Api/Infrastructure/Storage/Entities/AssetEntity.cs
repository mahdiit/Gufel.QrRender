namespace Gufel.QrRender.Api.Infrastructure.Storage.Entities;

public sealed class AssetEntity
{
    public string Id { get; set; } = string.Empty;

    public AssetKind Kind { get; set; }

    public string Key { get; set; } = string.Empty;

    public string? MediaType { get; set; }

    public byte[]? Content { get; set; }

    public List<GraphicEntity> Graphics { get; set; } = [];
}
