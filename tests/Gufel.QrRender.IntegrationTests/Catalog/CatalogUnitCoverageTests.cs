using System.Text;
using Gufel.QrRender.Api.Features.Assets;
using Gufel.QrRender.Api.Features.Assets.Validation;
using Gufel.QrRender.Api.Features.Rendering;
using Gufel.QrRender.Api.Features.Templates;
using Gufel.QrRender.Api.Infrastructure;
using Gufel.QrRender.Api.Infrastructure.Storage;
using Gufel.QrRender.Api.Infrastructure.Storage.Entities;
using Gufel.QrRender.Models;
using Gufel.QrRender.Models.Storage;
using Gufel.QrRender.Models.Storage.Model;
using Gufel.QrRender.Providers.Storage;
using ImageMagick;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;

namespace Gufel.QrRender.IntegrationTests.Catalog;

public class CatalogUnitCoverageTests
{
    [Fact]
    public void AssetIdentityParsesValidIdsAndRejectsInvalidOnes()
    {
        Assert.Equal("frame-1", AssetIdentity.BuildId(AssetKind.Frame, "1"));
        Assert.Equal("ball-1", AssetIdentity.BuildId(AssetKind.Ball, "1"));
        Assert.Equal("body-1", AssetIdentity.BuildId(AssetKind.Body, "1"));
        Assert.Equal("logo-a.svg", AssetIdentity.BuildId(AssetKind.Logo, "a.svg"));
        Assert.Throws<ArgumentOutOfRangeException>(() => AssetIdentity.BuildId((AssetKind)99, "1"));

        foreach (var valid in new[]
                 {
                     "frame-0", "frame-255", "ball-255", "body-1", "body-255", "logo-Facebook.SVG"
                 })
        {
            Assert.True(AssetIdentity.TryParseId(valid, out _, out _, out var error), $"{valid}: {error}");
        }

        foreach (var invalid in new[]
                 {
                     null, "", "  ", "frame", "frame-", "-0", "FRAME-0", "bogus-1", "frame-256", "frame-01",
                     "frame-+1", "ball-abc", "body-0", "body-256", "logo-", "logo-.", "logo-..", "logo-a/b",
                     "logo-a\\b", "logo-a:b", "logo-a*b", "logo-a?b", "logo-a\"b", "logo-a<b", "logo-a>b",
                     "logo-a|b", "logo-a\tb", "logo-" + new string('a', 256), "logo- a.svg", "logo-a.svg ",
                     "logo-a.svg."
                 })
        {
            Assert.False(AssetIdentity.TryParseId(invalid, out _, out _, out var error),
                $"Expected '{invalid}' to be rejected.");
            Assert.NotNull(error);
        }

        Assert.False(AssetIdentity.TryParseKey(null, out _));
        Assert.False(AssetIdentity.TryParseKey("01", out _));
        Assert.Equal((byte)255, AssetIdentity.TryParseKey("255", out var value) ? value : (byte)0);
    }

    [Fact]
    public void LogoContentValidatorCoversValidationBranches()
    {
        var validator = new LogoContentValidator(new MagickRasterLogoLoader());
        var png = CatalogApiTestHelpers.RasterBytes(MagickFormat.Png);
        var pngBase64 = Convert.ToBase64String(png);
        var svg = CatalogApiTestHelpers.SimpleSvgLogo();
        var svgBase64 = Convert.ToBase64String(Encoding.UTF8.GetBytes(svg));

        Assert.False(validator.Validate(null, svgBase64).IsValid);
        Assert.True(validator.Validate(null, svgBase64).Errors.ContainsKey("logo.mediaType"));
        Assert.False(validator.Validate("image/bmp2", svgBase64).IsValid);
        Assert.False(validator.Validate("image/svg+xml", null).IsValid);
        Assert.False(validator.Validate("image/svg+xml", "abc").IsValid);
        Assert.False(validator.Validate("image/svg+xml", "A===").IsValid);
        Assert.False(validator.Validate("image/svg+xml", Convert.ToBase64String([0xFF, 0xFE])).IsValid);
        Assert.False(validator.Validate("image/svg+xml", Convert.ToBase64String(Encoding.UTF8.GetBytes("<svg><script /></svg>"))).IsValid);

        var tooLarge = Convert.ToBase64String(new byte[LogoContentValidator.MaxLogoBytes + 1]);
        var largeResult = validator.Validate("image/png", tooLarge);
        Assert.False(largeResult.IsValid);
        Assert.Contains("1000000", largeResult.Errors["logo.contentBase64"][0], StringComparison.Ordinal);

        Assert.True(validator.Validate(" IMAGE/PNG ", pngBase64).IsValid);
        Assert.Equal("image/png", validator.Validate(" IMAGE/PNG ", pngBase64).MediaType);
        Assert.False(validator.Validate("image/png", Convert.ToBase64String([1, 2, 3])).IsValid);
        Assert.False(validator.Validate("image/jpeg", pngBase64).IsValid);
        Assert.False(validator.Validate("image/png", Convert.ToBase64String(
            CatalogApiTestHelpers.RasterBytes(MagickFormat.Png, 8193, 4))).IsValid);
        Assert.True(validator.Validate("image/svg+xml", svgBase64).IsValid);
    }

    [Fact]
    public void LogoContentValidatorReportsLoaderFailure()
    {
        var validator = new LogoContentValidator(new ThrowingRasterLoader());
        var result = validator.Validate("image/png", Convert.ToBase64String(CatalogApiTestHelpers.RasterBytes(MagickFormat.Png)));
        Assert.False(result.IsValid);
        Assert.Contains("loader failed", result.Errors["logo.contentBase64"][0], StringComparison.Ordinal);
    }

    [Fact]
    public void AssetWriteValidatorCoversStructuralErrors()
    {
        var validator = new AssetWriteValidator(new LogoContentValidator(new MagickRasterLogoLoader()));

        Assert.Throws<ArgumentNullException>(() => validator.Validate(null!));
        Assert.False(validator.Validate(new AssetWriteRequest { Id = "frame-30" }).IsValid);

        var nullGraphic = validator.Validate(new AssetWriteRequest
        {
            Id = "frame-30",
            Graphics = [null!]
        });
        Assert.True(nullGraphic.Errors.ContainsKey("graphics[0]"));

        var graphicWithLogo = validator.Validate(new AssetWriteRequest
        {
            Id = "frame-30",
            Graphics = [CatalogApiTestHelpers.Graphic("30")],
            Logo = new LogoWriteRequest { FileName = "custom.svg", MediaType = "image/svg+xml", ContentBase64 = "AA==" }
        });
        Assert.True(graphicWithLogo.Errors.ContainsKey("logo"));

        var blankGraphicId = validator.Validate(new AssetWriteRequest
        {
            Id = "frame-30",
            Graphics = [CatalogApiTestHelpers.Graphic(" ")]
        });
        Assert.True(blankGraphicId.Errors.ContainsKey("graphics[0].graphicId"));

        var twoGraphics = validator.Validate(new AssetWriteRequest
        {
            Id = "frame-30",
            Graphics = [CatalogApiTestHelpers.Graphic("30"), CatalogApiTestHelpers.Graphic("30")]
        });
        Assert.True(twoGraphics.Errors.ContainsKey("graphics"));

        var badBodyPattern = CatalogApiTestHelpers.BodyRequest("body-22", 22, graphics =>
        {
            graphics[0] = CatalogApiTestHelpers.Graphic("22-0002");
        });
        var bodyResult = validator.Validate(badBodyPattern);
        Assert.True(bodyResult.Errors.ContainsKey("graphics[0].graphicId"));

        var transforms = CatalogApiTestHelpers.FrameRequest("frame-30");
        transforms = transforms with
        {
            Graphics =
            [
                transforms.Graphics![0] with
                {
                    TopLeft = "url(evil)",
                    TopRight = "url(evil)",
                    BottomLeft = "url(evil)"
                }
            ]
        };
        var transformResult = validator.Validate(transforms);
        Assert.True(transformResult.Errors.ContainsKey("graphics[0].topLeft"));
        Assert.True(transformResult.Errors.ContainsKey("graphics[0].topRight"));
        Assert.True(transformResult.Errors.ContainsKey("graphics[0].bottomLeft"));

        var logoWithGraphics = validator.Validate(new AssetWriteRequest
        {
            Id = "logo-custom.svg",
            Graphics = [CatalogApiTestHelpers.Graphic("1")],
            Logo = new LogoWriteRequest
            {
                FileName = "custom.svg",
                MediaType = "image/svg+xml",
                ContentBase64 = Convert.ToBase64String(CatalogApiTestHelpers.SvgLogoBytes(CatalogApiTestHelpers.SimpleSvgLogo()))
            }
        });
        Assert.True(logoWithGraphics.Errors.ContainsKey("graphics"));

        var missingLogoFields = validator.Validate(new AssetWriteRequest
        {
            Id = "logo-custom.svg",
            Logo = new LogoWriteRequest { FileName = "other.svg", MediaType = "bad", ContentBase64 = "bad" }
        });
        Assert.True(missingLogoFields.Errors.ContainsKey("logo.fileName"));
        Assert.True(missingLogoFields.Errors.ContainsKey("logo.mediaType"));
        Assert.True(missingLogoFields.Errors.ContainsKey("logo.contentBase64"));

        var nullLogo = validator.Validate(new AssetWriteRequest { Id = "logo-custom.svg" });
        Assert.True(nullLogo.Errors.ContainsKey("logo"));

        var mismatchRoute = validator.Validate(CatalogApiTestHelpers.FrameRequest("frame-30"), routeId: "frame-31");
        Assert.True(mismatchRoute.Errors.ContainsKey("id"));

        var invalidRoute = validator.Validate(CatalogApiTestHelpers.FrameRequest("frame-30"), routeId: "bogus");
        Assert.True(invalidRoute.Errors.ContainsKey("id"));
    }

    [Fact]
    public void ResponseMappersHandleFallbackValues()
    {
        var logo = new AssetEntity
        {
            Id = "logo-empty.svg",
            Kind = AssetKind.Logo,
            Key = "empty.svg",
            MediaType = null,
            Content = null
        };
        var detail = AssetResponseMapper.ToDetail(logo);
        Assert.Equal(string.Empty, detail.Logo!.MediaType);
        Assert.Equal(string.Empty, detail.Logo.ContentBase64);
        Assert.Null(detail.Graphics);

        var template = new TemplateEntity
        {
            Code = 1,
            Name = "Fallback",
            FrameAssetId = "frame-bad",
            BallAssetId = "ball-256",
            BodyAssetId = "body-6",
            LogoAssetId = "custom.svg"
        };
        var response = TemplateResponseMapper.ToResponse(template);
        Assert.Equal(0, response.Frame);
        Assert.Equal(0, response.Ball);
        Assert.Equal(6, response.Body);
        Assert.Equal("custom.svg", response.Logo);
    }

    [Fact]
    public void CatalogDatabaseErrorsDetectSqliteAndPostgresConflicts()
    {
        Assert.Throws<ArgumentNullException>(() => CatalogDatabaseErrors.IsConflict(null!));
        Assert.False(CatalogDatabaseErrors.IsConflict(new InvalidOperationException("else")));

        SqliteException sqlite;
        using (var connection = new SqliteConnection("Data Source=:memory:"))
        {
            connection.Open();
            using var create = connection.CreateCommand();
            create.CommandText = "CREATE TABLE T (Id INTEGER PRIMARY KEY); INSERT INTO T VALUES (1);";
            create.ExecuteNonQuery();
            using var duplicate = connection.CreateCommand();
            duplicate.CommandText = "INSERT INTO T VALUES (1);";
            sqlite = Assert.Throws<SqliteException>(() => duplicate.ExecuteNonQuery());
        }

        Assert.True(CatalogDatabaseErrors.IsConflict(new InvalidOperationException("wrap", sqlite)));
        Assert.True(CatalogDatabaseErrors.IsConflict(new PostgresException("dup", "ERROR", "ERROR", "23505")));
        Assert.True(CatalogDatabaseErrors.IsConflict(new PostgresException("fk", "ERROR", "ERROR", "23503")));
        Assert.False(CatalogDatabaseErrors.IsConflict(new PostgresException("other", "ERROR", "ERROR", "40001")));
    }

    [Fact]
    public void StorageDiagnosticsHandlesEmptyAndMalformedConnectionStrings()
    {
        Assert.Equal(string.Empty, StorageDiagnostics.Redact(string.Empty, "Password=secret"));
        Assert.Equal("Password=[REDACTED]", StorageDiagnostics.Redact("Password=secret", null));
        var diagnostic = StorageDiagnostics.Redact(
            "failed Password=secret; User Id=user",
            "not a connection string");
        Assert.DoesNotContain("secret", diagnostic, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RenderCatalogLoaderHandlesEmptyAssetsLogosAndRasterLogos()
    {
        await using var database = await TestDatabase.CreateAsync(StorageProvider.Sqlite);
        await using (var setup = database.CreateContext())
        {
            await new CatalogInitializer(setup).InitializeAsync();
        }

        await using var db = database.CreateContext();
        Assert.Empty(await RenderCatalogLoader.LoadAssetsAsync(db, [], CancellationToken.None));
        var availability = await RenderCatalogLoader.LoadAvailabilityAsync(db, CancellationToken.None);
        Assert.NotEmpty(availability.FrameIds);
        Assert.NotEmpty(availability.BallIds);
        Assert.Contains((byte)0, availability.BodyStyleIds);

        var withLogo = new AssetEntity
        {
            Id = "logo-ignore.svg",
            Kind = AssetKind.Logo,
            Key = "ignore.svg",
            MediaType = "image/svg+xml",
            Content = [1]
        };
        Assert.Empty(RenderCatalogLoader.BuildGraphicLookup([withLogo]));

        var template = await RenderCatalogLoader.LoadTemplateAsync(db, 3, CancellationToken.None);
        Assert.NotNull(template);
        var option = RenderCatalogLoader.ToOption(template, new MagickRasterLogoLoader());
        Assert.NotNull(option.Logo);

        var rasterTemplate = new TemplateEntity
        {
            Code = 900,
            Name = "Raster",
            FrameAsset = new AssetEntity { Id = "frame-0", Kind = AssetKind.Frame, Key = "0" },
            BallAsset = new AssetEntity { Id = "ball-0", Kind = AssetKind.Ball, Key = "0" },
            BodyAsset = new AssetEntity { Id = "body-1", Kind = AssetKind.Body, Key = "1" },
            LogoAsset = new AssetEntity
            {
                Id = "logo-raster.png",
                Kind = AssetKind.Logo,
                Key = "raster.png",
                MediaType = "image/png",
                Content = CatalogApiTestHelpers.RasterBytes(MagickFormat.Png)
            }
        };
        var rasterOption = RenderCatalogLoader.ToOption(rasterTemplate, new MagickRasterLogoLoader());
        Assert.NotNull(rasterOption.Logo);
        Assert.False(rasterOption.Logo.IsSvg);

        var fallback = new TemplateEntity
        {
            Code = 901,
            Name = "Fallback",
            FrameAsset = new AssetEntity { Id = "frame-x", Key = "x" },
            BallAsset = new AssetEntity { Id = "ball-x", Key = "x" },
            BodyAsset = new AssetEntity { Id = "body-x", Key = "x" },
            LogoAsset = new AssetEntity
            {
                Id = "logo-empty.svg",
                Key = "empty.svg",
                MediaType = null,
                Content = CatalogApiTestHelpers.SvgLogoBytes(CatalogApiTestHelpers.SimpleSvgLogo())
            }
        };
        var data = RenderCatalogLoader.ToDataItem(fallback);
        Assert.Equal((byte)0, data.Frame);
        Assert.Equal((byte)0, data.Ball);
        Assert.Equal((byte)0, data.Body);
        Assert.Equal("empty.svg", data.Logo);
        var fallbackOption = RenderCatalogLoader.ToOption(fallback, new MagickRasterLogoLoader());
        Assert.NotNull(fallbackOption.Logo);
        Assert.True(fallbackOption.Logo!.IsSvg);
    }

    [Fact]
    public void RequestLocalResourceRepositoryThrowsForMissingEntries()
    {
        var repository = new RequestLocalResourceRepository([]);
        Assert.Throws<KeyNotFoundException>(() => repository.GetGraphic("missing", QrGraphicType.Frame));
        Assert.Throws<KeyNotFoundException>(() => repository.GetTemplate(99));
    }

    [Fact]
    public void TemplateOptionMapperRequiresLogoLoaderOnlyWhenLogoExists()
    {
        var template = new TemplateDataItem { Code = 1, Name = "With Logo", Logo = "facebook.svg" };
        Assert.Throws<InvalidOperationException>(() => TemplateOptionMapper.ToOption(template));
        var withoutLogo = new TemplateDataItem { Code = 2, Name = "Plain" };
        Assert.NotNull(TemplateOptionMapper.ToOption(withoutLogo));
        Assert.Throws<ArgumentNullException>(() => TemplateOptionMapper.ToOption(null!));
    }

    [Fact]
    public void AssetContextAndSettingsBranches()
    {
        var settings = new StorageSettings(StorageProvider.Sqlite, "Data Source=:memory:");
        Assert.True(new SqliteConnectionStringBuilder(settings.BuildSqliteConnectionString()).ForeignKeys);
        Assert.Equal(StorageProvider.Sqlite, StorageSettings.ParseProvider(null));
        Assert.Equal(StorageProvider.PostgreSql, StorageSettings.ParseProvider(" postgresql "));
        Assert.Throws<InvalidOperationException>(() => StorageSettings.ParseProvider("unknown"));
    }

    private sealed class ThrowingRasterLoader : IRasterLogoLoader
    {
        public QrLogo Load(byte[] imageData)
            => throw new InvalidDataException("loader failed");
    }
}
