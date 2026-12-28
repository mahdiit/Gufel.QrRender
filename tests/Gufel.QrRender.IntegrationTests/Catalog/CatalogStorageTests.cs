using System.Globalization;
using System.Text.Json;
using Gufel.QrRender.Api.Infrastructure.Storage;
using Gufel.QrRender.Api.Infrastructure.Storage.Entities;
using Gufel.QrRender.Models;
using Gufel.QrRender.Models.Storage.Model;
using Gufel.QrRender.Providers.Storage;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Xunit;

namespace Gufel.QrRender.IntegrationTests.Catalog;

public class CatalogStorageTests
{
    public static TheoryData<StorageProvider> Providers => CatalogProviderTestData.Providers;

    [Theory]
    [MemberData(nameof(Providers))]
    public async Task MigrationsApplyAndConstraintsAreEnforced(StorageProvider provider)
    {
        await using var database = await TestDatabase.CreateAsync(provider);
        await using (var setup = CreateContext(database))
        {
            await setup.Database.MigrateAsync();
        }

        await using (var db = CreateContext(database))
        {
            db.Assets.AddRange(
                new AssetEntity { Id = "frame-0", Kind = AssetKind.Frame, Key = "0" },
                new AssetEntity { Id = "ball-0", Kind = AssetKind.Ball, Key = "0" },
                new AssetEntity
                {
                    Id = "body-1",
                    Kind = AssetKind.Body,
                    Key = "1",
                    Graphics =
                    [
                        new GraphicEntity
                        {
                            AssetId = "body-1",
                            GraphicId = "1-0000",
                            Code = 1,
                            GraphicData = "<rect x=\"0\" y=\"0\" width=\"100\" height=\"100\" />",
                            GraphicSize = 100
                        }
                    ]
                });
            await db.SaveChangesAsync();
            db.Templates.Add(new TemplateEntity
            {
                Code = 1,
                Name = "Baseline",
                BodyColor = "#000000",
                FrameColor = "#000000",
                BallColor = "#000000",
                BackgroundColor = "#FFFFFF",
                FrameAssetId = "frame-0",
                FrameAssetKind = AssetKind.Frame,
                BallAssetId = "ball-0",
                BallAssetKind = AssetKind.Ball,
                BodyAssetId = "body-1",
                BodyAssetKind = AssetKind.Body
            });
            await db.SaveChangesAsync();
        }

        await Assert.ThrowsAsync<DbUpdateException>(async () =>
        {
            await using var db = CreateContext(database);
            db.Templates.Add(NewTemplate(1));
            await db.SaveChangesAsync();
        });

        await Assert.ThrowsAsync<DbUpdateException>(async () =>
        {
            await using var db = CreateContext(database);
            db.Assets.Add(new AssetEntity { Id = "frame-0", Kind = AssetKind.Frame, Key = "0" });
            await db.SaveChangesAsync();
        });

        await Assert.ThrowsAsync<DbUpdateException>(async () =>
        {
            await using var db = CreateContext(database);
            db.Assets.Add(new AssetEntity { Id = "frame-other", Kind = AssetKind.Frame, Key = "0" });
            await db.SaveChangesAsync();
        });

        await Assert.ThrowsAsync<DbUpdateException>(async () =>
        {
            await using var db = CreateContext(database);
            db.Graphics.Add(new GraphicEntity
            {
                AssetId = "body-1",
                GraphicId = "1-0000",
                Code = 9,
                GraphicData = "<rect x=\"0\" y=\"0\" width=\"100\" height=\"100\" />",
                GraphicSize = 100
            });
            await db.SaveChangesAsync();
        });

        await Assert.ThrowsAsync<DbUpdateException>(async () =>
        {
            await using var db = CreateContext(database);
            var template = NewTemplate(2);
            template.FrameAssetId = "ball-0";
            template.FrameAssetKind = AssetKind.Frame;
            db.Templates.Add(template);
            await db.SaveChangesAsync();
        });

        await Assert.ThrowsAsync<DbUpdateException>(async () =>
        {
            await using var db = CreateContext(database);
            var frame = await db.Assets.SingleAsync(asset => asset.Id == "frame-0");
            db.Assets.Remove(frame);
            await db.SaveChangesAsync();
        });

        await using (var verify = CreateContext(database))
        {
            Assert.True(await verify.Assets.AnyAsync(asset => asset.Id == "frame-0"));
            Assert.True(await verify.Templates.AnyAsync(template => template.Code == 1));
        }

        await using (var db = CreateContext(database))
        {
            db.Assets.Add(new AssetEntity
            {
                Id = "frame-99",
                Kind = AssetKind.Frame,
                Key = "99",
                Graphics =
                [
                    new GraphicEntity
                    {
                        AssetId = "frame-99",
                        GraphicId = "99",
                        Code = 99,
                        GraphicData = "<rect x=\"0\" y=\"0\" width=\"100\" height=\"100\" />",
                        GraphicSize = 100
                    }
                ]
            });
            await db.SaveChangesAsync();
        }

        await using (var db = CreateContext(database))
        {
            var unused = await db.Assets.Include(asset => asset.Graphics)
                .SingleAsync(asset => asset.Id == "frame-99");
            db.Assets.Remove(unused);
            await db.SaveChangesAsync();
        }

        await using (var verify = CreateContext(database))
        {
            Assert.False(await verify.Assets.AnyAsync(asset => asset.Id == "frame-99"));
            Assert.False(await verify.Graphics.AnyAsync(graphic => graphic.AssetId == "frame-99"));
        }
    }

    public static TheoryData<StorageProvider> ImportProviders => CatalogProviderTestData.Providers;

    [Theory]
    [MemberData(nameof(ImportProviders))]
    public async Task InitialImportMatchesShippedCatalog(StorageProvider provider)
    {
        await using var database = await TestDatabase.CreateAsync(provider);
        await using (var db = CreateContext(database))
        {
            await new CatalogInitializer(db).InitializeAsync();
        }

        var pack = BuiltInCatalog.LoadDesignPack();
        var logos = BuiltInCatalog.LoadLogos();
        await using (var db = CreateContext(database))
        {
            Assert.Equal(29, await db.Templates.CountAsync());
            Assert.Equal(81, await db.Assets.CountAsync());
            Assert.Equal(389, await db.Graphics.CountAsync());
            Assert.Equal(25, await db.Assets.CountAsync(a => a.Kind == AssetKind.Frame));
            Assert.Equal(28, await db.Assets.CountAsync(a => a.Kind == AssetKind.Ball));
            Assert.Equal(21, await db.Assets.CountAsync(a => a.Kind == AssetKind.Body));
            Assert.Equal(7, await db.Assets.CountAsync(a => a.Kind == AssetKind.Logo));
            Assert.Equal("1", await db.CatalogMetadata
                .Where(item => item.Key == CatalogInitializer.ImportMarkerKey)
                .Select(item => item.Value)
                .SingleAsync());

            var templates = await db.Templates.AsNoTracking().ToDictionaryAsync(template => template.Code);
            Assert.Equal(pack.Templates.Select(t => t.Code).OrderBy(c => c), templates.Keys.OrderBy(c => c));
            foreach (var expected in pack.Templates)
            {
                var actual = templates[expected.Code];
                Assert.Equal(expected.Name, actual.Name);
                Assert.Equal(expected.BodyColor, actual.BodyColor);
                Assert.Equal(expected.FrameColor, actual.FrameColor);
                Assert.Equal(expected.BallColor, actual.BallColor);
                Assert.Equal(expected.BackgroundColor, actual.BackgroundColor);
                Assert.Equal(expected.QuietZonePixel, actual.QuietZonePixel);
                Assert.Equal(expected.QuietZoneModules, actual.QuietZoneModules);
                Assert.Equal(expected.BodyColorGradient, actual.BodyColorGradient);
                Assert.Equal(expected.GradientOnEyes, actual.GradientOnEyes);
                Assert.Equal(expected.GradientType, actual.GradientType);
                Assert.Equal($"frame-{expected.Frame}", actual.FrameAssetId);
                Assert.Equal(AssetKind.Frame, actual.FrameAssetKind);
                Assert.Equal($"ball-{expected.Ball}", actual.BallAssetId);
                Assert.Equal(AssetKind.Ball, actual.BallAssetKind);
                Assert.Equal(expected.Body == 0 ? null : $"body-{expected.Body}", actual.BodyAssetId);
                Assert.Equal(expected.Body == 0 ? null : AssetKind.Body, actual.BodyAssetKind);
                Assert.Equal(string.IsNullOrEmpty(expected.Logo) ? null : $"logo-{expected.Logo}",
                    actual.LogoAssetId);
                Assert.Equal(string.IsNullOrEmpty(expected.Logo) ? null : AssetKind.Logo, actual.LogoAssetKind);
            }

            var graphics = await db.Graphics.AsNoTracking()
                .ToDictionaryAsync(graphic => (graphic.AssetId, graphic.GraphicId));
            foreach (var expected in pack.Graphics)
            {
                var assetId = (QrGraphicType)expected.GraphicTypeCode switch
                {
                    QrGraphicType.Frame => $"frame-{expected.GraphicID}",
                    QrGraphicType.Ball => $"ball-{expected.GraphicID}",
                    QrGraphicType.Body => $"body-{expected.GraphicID[..expected.GraphicID.IndexOf('-')]}",
                    _ => throw new InvalidOperationException()
                };
                var actual = graphics[(assetId, expected.GraphicID)];
                Assert.Equal(expected.Code, actual.Code);
                Assert.Equal(expected.GraphicData, actual.GraphicData);
                Assert.Equal(expected.GraphicSize, actual.GraphicSize);
                Assert.Equal(expected.TopLeft, actual.TopLeft);
                Assert.Equal(expected.TopRight, actual.TopRight);
                Assert.Equal(expected.BottomLeft, actual.BottomLeft);
            }

            var storedLogos = await db.Assets.AsNoTracking()
                .Where(asset => asset.Kind == AssetKind.Logo)
                .ToDictionaryAsync(asset => asset.Key);
            foreach (var expected in logos)
            {
                var actual = storedLogos[expected.FileName];
                Assert.Equal("image/svg+xml", actual.MediaType);
                Assert.Equal(expected.Content, actual.Content);
            }
        }
    }

    [Theory]
    [MemberData(nameof(ImportProviders))]
    public async Task InterruptedImportRollsBackAndRetriesOnce(StorageProvider provider)
    {
        await using var database = await TestDatabase.CreateAsync(provider);
        await using (var migrate = CreateContext(database))
        {
            await migrate.Database.MigrateAsync();
        }

        var interceptor = new FailOnMarkerSaveInterceptor();
        await using (var failing = CreateContext(database, interceptor))
        {
            var error = await Assert.ThrowsAsync<InvalidOperationException>(
                () => new CatalogInitializer(failing).ImportDefaultsIfNeededAsync());
            Assert.Contains("simulated", error.Message, StringComparison.OrdinalIgnoreCase);
        }

        await using (var verify = CreateContext(database))
        {
            Assert.Equal(0, await verify.Assets.CountAsync());
            Assert.Equal(0, await verify.Graphics.CountAsync());
            Assert.Equal(0, await verify.Templates.CountAsync());
            Assert.Equal(0, await verify.CatalogMetadata.CountAsync());
        }

        await using (var retry = CreateContext(database))
        {
            await new CatalogInitializer(retry).ImportDefaultsIfNeededAsync();
        }

        await using (var retryAgain = CreateContext(database))
        {
            await new CatalogInitializer(retryAgain).ImportDefaultsIfNeededAsync();
            Assert.Equal(29, await retryAgain.Templates.CountAsync());
            Assert.Equal(81, await retryAgain.Assets.CountAsync());
            Assert.Equal(389, await retryAgain.Graphics.CountAsync());
            Assert.Equal(1, await retryAgain.CatalogMetadata.CountAsync());
        }
    }

    [Theory]
    [MemberData(nameof(ImportProviders))]
    public async Task RestartPreservesEditsDeletionsAndEmptiedCatalog(StorageProvider provider)
    {
        await using var database = await TestDatabase.CreateAsync(provider);
        await using (var host = await CatalogTestHost.CreateAsync(database))
        {
            var list = await host.Client.GetStringAsync("/api/templates");
            Assert.Contains("\"code\":1", list, StringComparison.Ordinal);
        }

        await using (var db = CreateContext(database))
        {
            var template = await db.Templates.SingleAsync(item => item.Code == 1);
            template.Name = "Edited After Import";
            var deleted = await db.Templates.SingleAsync(item => item.Code == 29);
            db.Templates.Remove(deleted);
            db.Assets.Add(new AssetEntity
            {
                Id = "frame-200",
                Kind = AssetKind.Frame,
                Key = "200",
                Graphics =
                [
                    new GraphicEntity
                    {
                        AssetId = "frame-200",
                        GraphicId = "200",
                        Code = 200,
                        GraphicData = "<rect x=\"0\" y=\"0\" width=\"100\" height=\"100\" />",
                        GraphicSize = 100
                    }
                ]
            });
            await db.SaveChangesAsync();
            var added = await db.Assets.Include(asset => asset.Graphics)
                .SingleAsync(asset => asset.Id == "frame-200");
            db.Assets.Remove(added);
            await db.SaveChangesAsync();
        }

        await using (var host = await CatalogTestHost.CreateAsync(database))
        {
            var list = await host.Client.GetStringAsync("/api/templates");
            Assert.Contains("Edited After Import", list, StringComparison.Ordinal);
            Assert.DoesNotContain("\"code\":29", list, StringComparison.Ordinal);
            Assert.Equal(28, CountJsonArrayElements(list));
            var assets = await host.Client.GetStringAsync("/api/assets");
            Assert.Equal(81, CountJsonArrayElements(assets));
        }

        await using (var db = CreateContext(database))
        {
            db.Templates.RemoveRange(db.Templates);
            await db.SaveChangesAsync();
            db.Assets.RemoveRange(db.Assets);
            await db.SaveChangesAsync();
        }

        await using (var host = await CatalogTestHost.CreateAsync(database))
        {
            Assert.Empty(JsonDocument.Parse(await host.Client.GetStringAsync("/api/templates")).RootElement
                .EnumerateArray());
            Assert.Empty(JsonDocument.Parse(await host.Client.GetStringAsync("/api/assets")).RootElement
                .EnumerateArray());
        }

        await using (var verify = CreateContext(database))
        {
            Assert.Equal(0, await verify.Templates.CountAsync());
            Assert.Equal(0, await verify.Assets.CountAsync());
            Assert.Equal(0, await verify.Graphics.CountAsync());
            Assert.Equal(1, await verify.CatalogMetadata.CountAsync());
        }
    }

    private static TemplateEntity NewTemplate(int code)
    {
        return new TemplateEntity
        {
            Code = code,
            Name = "Template",
            BodyColor = "#000000",
            FrameColor = "#000000",
            BallColor = "#000000",
            BackgroundColor = "#FFFFFF",
            FrameAssetId = "frame-0",
            FrameAssetKind = AssetKind.Frame,
            BallAssetId = "ball-0",
            BallAssetKind = AssetKind.Ball
        };
    }

    private static CatalogDbContext CreateContext(TestDatabase database, IInterceptor? interceptor = null)
    {
        if (database.Provider == StorageProvider.Sqlite)
        {
            var builder = new DbContextOptionsBuilder<SqliteCatalogDbContext>()
                .UseSqlite(TestDatabase.SqliteConnectionString(database.ConnectionString));
            if (interceptor is not null)
                builder.AddInterceptors(interceptor);
            return new SqliteCatalogDbContext(builder.Options);
        }

        var npgsqlBuilder = new DbContextOptionsBuilder<PostgreSqlCatalogDbContext>()
            .UseNpgsql(database.ConnectionString);
        if (interceptor is not null)
            npgsqlBuilder.AddInterceptors(interceptor);
        return new PostgreSqlCatalogDbContext(npgsqlBuilder.Options);
    }

    private static int CountJsonArrayElements(string json)
        => JsonDocument.Parse(json).RootElement.EnumerateArray().Count();

    private sealed class FailOnMarkerSaveInterceptor : SaveChangesInterceptor
    {
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
        {
            if (eventData.Context is not null
                && eventData.Context.ChangeTracker.Entries<CatalogMetadataEntity>().Any())
            {
                throw new InvalidOperationException("Simulated import failure before commit.");
            }

            return ValueTask.FromResult(result);
        }
    }
}

public class PostgresTestEnvironmentTests
{
    [Fact]
    public void MissingEnvironmentVariableFailsWithClearMessage()
    {
        var error = Assert.Throws<InvalidOperationException>(
            () => PostgresTestEnvironment.RequireAdminConnectionString(string.Empty));

        Assert.Contains(PostgresTestEnvironment.VariableName, error.Message);
        Assert.Contains("isolated", error.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void InvalidConnectionStringFailsWithoutEchoingSecrets()
    {
        const string invalid = "Host=localhost;Password=topsecret;InvalidKeyword=1";

        var error = Assert.Throws<InvalidOperationException>(
            () => PostgresTestEnvironment.RequireAdminConnectionString(invalid));

        Assert.Contains(PostgresTestEnvironment.VariableName, error.Message);
        Assert.DoesNotContain("topsecret", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AdminConnectionAlwaysTargetsMaintenanceDatabase()
    {
        var connectionString = PostgresTestEnvironment.RequireAdminConnectionString(
            "Host=localhost;Port=5432;Database=operator_production;Username=operator;Password=secret");

        var builder = new Npgsql.NpgsqlConnectionStringBuilder(connectionString);
        Assert.Equal("postgres", builder.Database);
    }

    [Fact]
    public void GuardRejectsNonTestDatabaseNames()
    {
        var error = Assert.Throws<InvalidOperationException>(
            () => PostgresTestEnvironment.EnsureIsolatedTestDatabaseName("QrRender"));

        Assert.Contains("Refusing", error.Message);
        PostgresTestEnvironment.EnsureIsolatedTestDatabaseName($"qrrender_test_{Guid.NewGuid():N}");
    }

    [Fact]
    public async Task UnavailableServerFailsWithClearRedactedMessage()
    {
        const string connectionString =
            "Host=127.0.0.1;Port=1;Database=qrrender;Username=operator;Password=secretpassword;Timeout=1";

        var error = await Assert.ThrowsAsync<InvalidOperationException>(
            () => PostgresTestEnvironment.EnsureServerAvailableAsync(connectionString));

        Assert.Contains(PostgresTestEnvironment.VariableName, error.Message);
        Assert.DoesNotContain("secretpassword", error.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain("operator", error.ToString(), StringComparison.OrdinalIgnoreCase);
    }
}
