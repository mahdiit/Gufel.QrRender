using System.Globalization;
using Gufel.QrRender.Api.Infrastructure.Storage;
using Gufel.QrRender.Api.Infrastructure.Storage.Entities;
using Gufel.QrRender.Models;
using Gufel.QrRender.Models.Storage;
using Gufel.QrRender.Models.Storage.Model;
using Gufel.QrRender.Providers.Storage;
using Microsoft.EntityFrameworkCore;

namespace Gufel.QrRender.Api.Features.Rendering;

public sealed class RequestLocalResourceRepository : IResourceRepository
{
    private readonly Dictionary<(QrGraphicType Type, string Id), GraphicDataItem> _graphics;
    private readonly Dictionary<int, QrRenderOption> _templates;

    public RequestLocalResourceRepository(
        Dictionary<(QrGraphicType Type, string Id), GraphicDataItem> graphics,
        Dictionary<int, QrRenderOption>? templates = null)
    {
        _graphics = graphics;
        _templates = templates ?? [];
    }

    public GraphicDataItem GetGraphic(string id, QrGraphicType graphicType)
    {
        if (!_graphics.TryGetValue((graphicType, id), out var graphic))
            throw new KeyNotFoundException($"Graphic with type '{graphicType}' and ID '{id}' was not found.");

        return graphic;
    }

    public QrRenderOption GetTemplate(int templateId)
    {
        if (!_templates.TryGetValue(templateId, out var template))
            throw new KeyNotFoundException($"Template with ID {templateId} was not found.");

        return template;
    }
}

public sealed record CatalogAvailability(
    IReadOnlyList<string> FrameIds,
    IReadOnlyList<string> BallIds,
    IReadOnlyList<byte> BodyStyleIds);

public static class RenderCatalogLoader
{
    public static async Task<TemplateEntity?> LoadTemplateAsync(
        CatalogDbContext db,
        int code,
        CancellationToken cancellationToken)
    {
        return await db.Templates
            .AsNoTracking()
            .AsSingleQuery()
            .Include(template => template.FrameAsset)
            .ThenInclude(asset => asset.Graphics)
            .Include(template => template.BallAsset)
            .ThenInclude(asset => asset.Graphics)
            .Include(template => template.BodyAsset)
            .ThenInclude(asset => asset!.Graphics)
            .Include(template => template.LogoAsset)
            .SingleOrDefaultAsync(template => template.Code == code, cancellationToken);
    }

    public static async Task<List<AssetEntity>> LoadAssetsAsync(
        CatalogDbContext db,
        IReadOnlyCollection<string> assetIds,
        CancellationToken cancellationToken)
    {
        if (assetIds.Count == 0)
            return [];

        var ids = assetIds.Distinct(StringComparer.Ordinal).ToArray();
        return await db.Assets
            .AsNoTracking()
            .Include(asset => asset.Graphics)
            .Where(asset => ids.Contains(asset.Id))
            .ToListAsync(cancellationToken);
    }

    public static async Task<CatalogAvailability> LoadAvailabilityAsync(
        CatalogDbContext db,
        CancellationToken cancellationToken)
    {
        var assets = await db.Assets
            .AsNoTracking()
            .Select(asset => new { asset.Kind, asset.Key })
            .ToListAsync(cancellationToken);

        var frameIds = OrderByteKeys(assets.Where(asset => asset.Kind == AssetKind.Frame).Select(asset => asset.Key));
        var ballIds = OrderByteKeys(assets.Where(asset => asset.Kind == AssetKind.Ball).Select(asset => asset.Key));
        var bodyStyles = new SortedSet<byte> { 0 };
        foreach (var key in assets.Where(asset => asset.Kind == AssetKind.Body).Select(asset => asset.Key))
        {
            if (byte.TryParse(key, NumberStyles.None, CultureInfo.InvariantCulture, out var value))
                bodyStyles.Add(value);
        }

        return new CatalogAvailability(frameIds, ballIds, bodyStyles.ToArray());
    }

    public static async Task<IReadOnlyList<int>> LoadTemplateCodesAsync(
        CatalogDbContext db,
        CancellationToken cancellationToken)
    {
        return await db.Templates
            .AsNoTracking()
            .OrderBy(template => template.Code)
            .Select(template => template.Code)
            .ToListAsync(cancellationToken);
    }

    public static Dictionary<(QrGraphicType Type, string Id), GraphicDataItem> BuildGraphicLookup(
        IEnumerable<AssetEntity> assets)
    {
        var lookup = new Dictionary<(QrGraphicType Type, string Id), GraphicDataItem>();
        foreach (var asset in assets)
        {
            var graphicType = asset.Kind switch
            {
                AssetKind.Frame => QrGraphicType.Frame,
                AssetKind.Ball => QrGraphicType.Ball,
                AssetKind.Body => QrGraphicType.Body,
                _ => (QrGraphicType?)null
            };
            if (graphicType is null)
                continue;

            foreach (var graphic in asset.Graphics)
            {
                lookup[(graphicType.Value, graphic.GraphicId)] = new GraphicDataItem
                {
                    Code = graphic.Code,
                    GraphicID = graphic.GraphicId,
                    GraphicTypeCode = (byte)graphicType.Value,
                    GraphicData = graphic.GraphicData,
                    GraphicSize = graphic.GraphicSize,
                    TopLeft = graphic.TopLeft,
                    TopRight = graphic.TopRight,
                    BottomLeft = graphic.BottomLeft
                };
            }
        }

        return lookup;
    }

    public static TemplateDataItem ToDataItem(TemplateEntity template)
    {
        return new TemplateDataItem
        {
            Code = template.Code,
            Name = template.Name,
            BodyColor = template.BodyColor,
            FrameColor = template.FrameColor,
            BallColor = template.BallColor,
            BackgroundColor = template.BackgroundColor,
            QuietZonePixel = template.QuietZonePixel,
            QuietZoneModules = template.QuietZoneModules,
            BodyColorGradient = template.BodyColorGradient,
            GradientOnEyes = template.GradientOnEyes,
            GradientType = template.GradientType,
            Frame = ParseByte(template.FrameAsset.Key),
            Ball = ParseByte(template.BallAsset.Key),
            Body = template.BodyAsset is null ? (byte)0 : ParseByte(template.BodyAsset.Key),
            Logo = template.LogoAsset?.Key,
            LogoBackground = template.LogoBackground,
            LogoPadding = template.LogoPadding
        };
    }

    public static QrRenderOption ToOption(TemplateEntity template, IRasterLogoLoader rasterLogoLoader)
    {
        var data = ToDataItem(template);
        var logo = template.LogoAsset is null
            ? null
            : ParseLogo(template.LogoAsset, rasterLogoLoader);
        return TemplateOptionMapper.ToOption(data, _ => logo);
    }

    public static QrLogo? ParseLogo(AssetEntity logoAsset, IRasterLogoLoader rasterLogoLoader)
    {
        var mediaType = logoAsset.MediaType ?? "image/svg+xml";
        var isSvg = mediaType.Equals("image/svg+xml", StringComparison.OrdinalIgnoreCase);
        return LogoParser.Parse(logoAsset.Content ?? [], isSvg, rasterLogoLoader, logoAsset.Key);
    }

    private static byte ParseByte(string value)
        => byte.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var parsed) ? parsed : (byte)0;

    private static List<string> OrderByteKeys(IEnumerable<string> keys)
    {
        return keys
            .OrderBy(key => byte.TryParse(key, NumberStyles.None, CultureInfo.InvariantCulture, out var value)
                ? value
                : byte.MaxValue)
            .ThenBy(key => key, StringComparer.Ordinal)
            .ToList();
    }
}
