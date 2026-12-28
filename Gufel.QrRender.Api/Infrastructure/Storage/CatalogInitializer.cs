using Gufel.QrRender.Api.Infrastructure.Storage.Entities;
using Gufel.QrRender.Models;
using Gufel.QrRender.Providers.Storage;
using Microsoft.EntityFrameworkCore;

namespace Gufel.QrRender.Api.Infrastructure.Storage;

public sealed class CatalogInitializer(CatalogDbContext db)
{
    public const string ImportMarkerKey = "InitialCatalogVersion";
    public const int InitialCatalogVersion = 1;

    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        await db.Database.MigrateAsync(cancellationToken);
        await ImportDefaultsIfNeededAsync(cancellationToken);
    }

    public async Task ImportDefaultsIfNeededAsync(CancellationToken cancellationToken = default)
    {
        if (await db.CatalogMetadata.AnyAsync(item => item.Key == ImportMarkerKey, cancellationToken))
            return;

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        if (await db.CatalogMetadata.AnyAsync(item => item.Key == ImportMarkerKey, cancellationToken))
        {
            await transaction.CommitAsync(cancellationToken);
            return;
        }

        try
        {
            var pack = BuiltInCatalog.LoadDesignPack();
            var assets = BuildAssets(pack);
            db.Assets.AddRange(assets);
            await db.SaveChangesAsync(cancellationToken);

            db.Templates.AddRange(pack.Templates.Select(BuildTemplate));
            db.CatalogMetadata.Add(new CatalogMetadataEntity
            {
                Key = ImportMarkerKey,
                Value = InitialCatalogVersion.ToString(System.Globalization.CultureInfo.InvariantCulture)
            });
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch
        {
            db.ChangeTracker.Clear();
            throw;
        }
    }

    private static List<AssetEntity> BuildAssets(Models.Storage.Model.DesignPack pack)
    {
        var assets = new List<AssetEntity>();

        foreach (var graphic in pack.Graphics)
        {
            switch ((QrGraphicType)graphic.GraphicTypeCode)
            {
                case QrGraphicType.Frame:
                    assets.Add(CreateGraphicAsset(AssetKind.Frame, graphic.GraphicID, [graphic]));
                    break;
                case QrGraphicType.Ball:
                    assets.Add(CreateGraphicAsset(AssetKind.Ball, graphic.GraphicID, [graphic]));
                    break;
                case QrGraphicType.Body:
                    break;
                default:
                    throw new InvalidDataException(
                        $"Unsupported graphic type code {graphic.GraphicTypeCode} for graphic '{graphic.GraphicID}'.");
            }
        }

        var bodyGroups = pack.Graphics
            .Where(graphic => graphic.GraphicTypeCode == (byte)QrGraphicType.Body)
            .GroupBy(graphic => BodyStyleKey(graphic.GraphicID), StringComparer.Ordinal)
            .OrderBy(group => int.Parse(group.Key, System.Globalization.CultureInfo.InvariantCulture))
            .ToArray();

        foreach (var group in bodyGroups)
        {
            assets.Add(CreateGraphicAsset(AssetKind.Body, group.Key, group.ToArray()));
        }

        foreach (var logo in BuiltInCatalog.LoadLogos())
        {
            assets.Add(new AssetEntity
            {
                Id = $"logo-{logo.FileName}",
                Kind = AssetKind.Logo,
                Key = logo.FileName,
                MediaType = "image/svg+xml",
                Content = logo.Content
            });
        }

        return assets;
    }

    private static AssetEntity CreateGraphicAsset(
        AssetKind kind,
        string key,
        IReadOnlyList<Models.Storage.Model.GraphicDataItem> graphics)
    {
        var prefix = kind.ToString().ToLowerInvariant();
        var id = $"{prefix}-{key}";
        return new AssetEntity
        {
            Id = id,
            Kind = kind,
            Key = key,
            Graphics = graphics.Select(graphic => new GraphicEntity
            {
                AssetId = id,
                GraphicId = graphic.GraphicID,
                Code = graphic.Code,
                GraphicData = graphic.GraphicData,
                GraphicSize = graphic.GraphicSize,
                TopLeft = graphic.TopLeft,
                TopRight = graphic.TopRight,
                BottomLeft = graphic.BottomLeft
            }).ToList()
        };
    }

    private static string BodyStyleKey(string graphicId)
    {
        var separator = graphicId.IndexOf('-');
        if (separator <= 0)
            throw new InvalidDataException($"Body graphic '{graphicId}' has an invalid ID.");

        return graphicId[..separator];
    }

    private static TemplateEntity BuildTemplate(Models.Storage.Model.TemplateDataItem template)
    {
        return new TemplateEntity
        {
            Code = template.Code,
            Name = template.Name ?? string.Empty,
            BodyColor = template.BodyColor,
            FrameColor = template.FrameColor,
            BallColor = template.BallColor,
            BackgroundColor = template.BackgroundColor,
            QuietZonePixel = template.QuietZonePixel,
            QuietZoneModules = template.QuietZoneModules,
            BodyColorGradient = template.BodyColorGradient,
            GradientOnEyes = template.GradientOnEyes,
            GradientType = template.GradientType,
            LogoBackground = template.LogoBackground,
            LogoPadding = template.LogoPadding,
            FrameAssetId = $"frame-{template.Frame}",
            FrameAssetKind = AssetKind.Frame,
            BallAssetId = $"ball-{template.Ball}",
            BallAssetKind = AssetKind.Ball,
            BodyAssetId = template.Body == 0 ? null : $"body-{template.Body}",
            BodyAssetKind = template.Body == 0 ? null : AssetKind.Body,
            LogoAssetId = string.IsNullOrEmpty(template.Logo) ? null : $"logo-{template.Logo}",
            LogoAssetKind = string.IsNullOrEmpty(template.Logo) ? null : AssetKind.Logo
        };
    }
}
