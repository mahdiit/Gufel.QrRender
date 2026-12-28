using Gufel.QrRender.Api.Infrastructure.Storage.Entities;
using Microsoft.EntityFrameworkCore;

namespace Gufel.QrRender.Api.Infrastructure.Storage;

public abstract class CatalogDbContext(DbContextOptions options) : DbContext(options)
{
    public DbSet<AssetEntity> Assets => Set<AssetEntity>();

    public DbSet<GraphicEntity> Graphics => Set<GraphicEntity>();

    public DbSet<TemplateEntity> Templates => Set<TemplateEntity>();

    public DbSet<CatalogMetadataEntity> CatalogMetadata => Set<CatalogMetadataEntity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<AssetEntity>(entity =>
        {
            entity.ToTable("Assets");
            entity.HasKey(asset => asset.Id);
            entity.Property(asset => asset.Id).HasMaxLength(300);
            entity.Property(asset => asset.Kind).HasConversion<string>().HasMaxLength(16);
            entity.Property(asset => asset.Key).HasMaxLength(255);
            entity.Property(asset => asset.MediaType).HasMaxLength(100);
            entity.HasIndex(asset => new { asset.Kind, asset.Key }).IsUnique();
            entity.HasAlternateKey(asset => new { asset.Id, asset.Kind });
        });

        modelBuilder.Entity<GraphicEntity>(entity =>
        {
            entity.ToTable("Graphics");
            entity.HasKey(graphic => new { graphic.AssetId, graphic.GraphicId });
            entity.Property(graphic => graphic.AssetId).HasMaxLength(300);
            entity.Property(graphic => graphic.GraphicId).HasMaxLength(64);
            entity.Property(graphic => graphic.GraphicData).IsRequired();
            entity.Property(graphic => graphic.TopLeft).HasMaxLength(GraphicEntity.MaxTransformLength);
            entity.Property(graphic => graphic.TopRight).HasMaxLength(GraphicEntity.MaxTransformLength);
            entity.Property(graphic => graphic.BottomLeft).HasMaxLength(GraphicEntity.MaxTransformLength);
            entity.HasOne(graphic => graphic.Asset)
                .WithMany(asset => asset.Graphics)
                .HasForeignKey(graphic => graphic.AssetId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<TemplateEntity>(entity =>
        {
            entity.ToTable("Templates");
            entity.HasKey(template => template.Code);
            entity.Property(template => template.Code).ValueGeneratedNever();
            entity.Property(template => template.Name).HasMaxLength(200).IsRequired();
            entity.Property(template => template.BodyColor).HasMaxLength(32);
            entity.Property(template => template.FrameColor).HasMaxLength(32);
            entity.Property(template => template.BallColor).HasMaxLength(32);
            entity.Property(template => template.BackgroundColor).HasMaxLength(32);
            entity.Property(template => template.BodyColorGradient).HasMaxLength(32);
            entity.Property(template => template.LogoBackground).HasMaxLength(32);
            entity.Property(template => template.FrameAssetId).HasMaxLength(300);
            entity.Property(template => template.BallAssetId).HasMaxLength(300);
            entity.Property(template => template.BodyAssetId).HasMaxLength(300);
            entity.Property(template => template.LogoAssetId).HasMaxLength(300);
            entity.Property(template => template.FrameAssetKind).HasConversion<string>().HasMaxLength(16);
            entity.Property(template => template.BallAssetKind).HasConversion<string>().HasMaxLength(16);
            entity.Property(template => template.BodyAssetKind).HasConversion<string>().HasMaxLength(16);
            entity.Property(template => template.LogoAssetKind).HasConversion<string>().HasMaxLength(16);

            entity.HasOne(template => template.FrameAsset)
                .WithMany()
                .HasForeignKey(template => new { template.FrameAssetId, template.FrameAssetKind })
                .HasPrincipalKey(asset => new { asset.Id, asset.Kind })
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(template => template.BallAsset)
                .WithMany()
                .HasForeignKey(template => new { template.BallAssetId, template.BallAssetKind })
                .HasPrincipalKey(asset => new { asset.Id, asset.Kind })
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(template => template.BodyAsset)
                .WithMany()
                .HasForeignKey(template => new { template.BodyAssetId, template.BodyAssetKind })
                .HasPrincipalKey(asset => new { asset.Id, asset.Kind })
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(template => template.LogoAsset)
                .WithMany()
                .HasForeignKey(template => new { template.LogoAssetId, template.LogoAssetKind })
                .HasPrincipalKey(asset => new { asset.Id, asset.Kind })
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(template => template.FrameAssetId);
            entity.HasIndex(template => template.BallAssetId);
            entity.HasIndex(template => template.BodyAssetId);
            entity.HasIndex(template => template.LogoAssetId);
        });

        modelBuilder.Entity<CatalogMetadataEntity>(entity =>
        {
            entity.ToTable("CatalogMetadata");
            entity.HasKey(metadata => metadata.Key);
            entity.Property(metadata => metadata.Key).HasMaxLength(100);
            entity.Property(metadata => metadata.Value).HasMaxLength(200);
        });
    }
}

public sealed class SqliteCatalogDbContext(DbContextOptions<SqliteCatalogDbContext> options)
    : CatalogDbContext(options);

public sealed class PostgreSqlCatalogDbContext(DbContextOptions<PostgreSqlCatalogDbContext> options)
    : CatalogDbContext(options);
