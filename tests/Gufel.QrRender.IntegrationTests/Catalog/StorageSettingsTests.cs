using Gufel.QrRender.Api;
using Gufel.QrRender.Api.Infrastructure.Storage;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Xunit;

namespace Gufel.QrRender.IntegrationTests.Catalog;

[Collection("CatalogEnvironment")]
public class StorageSettingsTests
{
    [Theory]
    [InlineData("Sqlite", "Data Source=test.db", typeof(SqliteCatalogDbContext), typeof(PostgreSqlCatalogDbContext))]
    [InlineData("PostgreSql", "Host=localhost;Database=test", typeof(PostgreSqlCatalogDbContext), typeof(SqliteCatalogDbContext))]
    public void OnlyTheConfiguredProviderIsRegistered(string provider, string connection, Type active, Type inactive)
    {
        var configuration = new ConfigurationManager
        {
            [StorageSettings.ProviderKey] = provider,
            [StorageSettings.ConnectionStringKey] = connection
        };
        using var services = new ServiceCollection().AddCatalogStorage(configuration).BuildServiceProvider();
        using var scope = services.CreateScope();
        var scoped = scope.ServiceProvider;
        Assert.Same(scoped.GetRequiredService(active), scoped.GetRequiredService<CatalogDbContext>());
        Assert.Null(scoped.GetService(inactive));
    }

    [Fact]
    public void MissingSettingsDefaultToPersistentLocalSqliteWithForeignKeysEnabled()
    {
        var settings = StorageSettings.Resolve(new ConfigurationManager());

        Assert.Equal(StorageProvider.Sqlite, settings.Provider);
        Assert.Equal(StorageSettings.DefaultSqliteConnectionString, settings.ConnectionString);
        var builder = new SqliteConnectionStringBuilder(settings.BuildSqliteConnectionString());
        Assert.True(builder.ForeignKeys);
        Assert.False(string.IsNullOrWhiteSpace(builder.DataSource));
    }

    [Fact]
    public void EnvironmentDoubleUnderscoreOverridesSelectPostgreSqlAndConnectionString()
    {
        var previousProvider = Environment.GetEnvironmentVariable("Storage__Provider");
        var previousConnection = Environment.GetEnvironmentVariable("ConnectionStrings__QrRender");
        try
        {
            Environment.SetEnvironmentVariable("Storage__Provider", "PostgreSql");
            Environment.SetEnvironmentVariable("ConnectionStrings__QrRender",
                "Host=db.example;Database=qrrender;Username=app;Password=secret");
            var configuration = new ConfigurationManager
            {
                [StorageSettings.ProviderKey] = "Sqlite",
                [StorageSettings.ConnectionStringKey] = "Data Source=local.db"
            };
            configuration.AddEnvironmentVariables();

            var settings = StorageSettings.Resolve(configuration);

            Assert.Equal(StorageProvider.PostgreSql, settings.Provider);
            Assert.Equal("Host=db.example;Database=qrrender;Username=app;Password=secret",
                settings.ConnectionString);
        }
        finally
        {
            Environment.SetEnvironmentVariable("Storage__Provider", previousProvider);
            Environment.SetEnvironmentVariable("ConnectionStrings__QrRender", previousConnection);
        }
    }

    [Fact]
    public void PostgreSqlWithoutConnectionStringFailsWithClearDiagnostic()
    {
        var configuration = new ConfigurationManager
        {
            [StorageSettings.ProviderKey] = "PostgreSql"
        };

        var error = Assert.Throws<InvalidOperationException>(() => StorageSettings.Resolve(configuration));

        Assert.Contains("ConnectionStrings:QrRender", error.Message);
        Assert.Contains("PostgreSql", error.Message);
    }

    [Fact]
    public void UnknownProviderFailsWithoutLeakingConnectionString()
    {
        var configuration = new ConfigurationManager
        {
            [StorageSettings.ProviderKey] = "Oracle",
            [StorageSettings.ConnectionStringKey] = "Password=supersecret"
        };

        var error = Assert.Throws<InvalidOperationException>(() => StorageSettings.Resolve(configuration));

        Assert.Contains("Oracle", error.Message);
        Assert.Contains("Sqlite", error.Message);
        Assert.Contains("PostgreSql", error.Message);
        Assert.DoesNotContain("supersecret", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void FailureDiagnosticsRedactCredentialsAndConnectionString()
    {
        const string connectionString = "Host=db.example;Database=qrrender;Username=operator;Password=s3cretpass";
        var settings = new StorageSettings(StorageProvider.PostgreSql, connectionString);
        var exception = new InvalidOperationException(
            $"Connection failed for '{connectionString}' using operator/s3cretpass.");

        var diagnostic = StorageDiagnostics.DescribeStartupFailure(settings, exception);

        Assert.Contains("PostgreSql", diagnostic);
        Assert.Contains("ConnectionStrings:QrRender", diagnostic);
        Assert.DoesNotContain("s3cretpass", diagnostic, StringComparison.Ordinal);
        Assert.DoesNotContain("operator", diagnostic, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(connectionString, diagnostic, StringComparison.Ordinal);
        Assert.Contains("[REDACTED]", diagnostic);
    }

    [Fact]
    public async Task StartupInitializationFailureIsRedacted()
    {
        const string connectionString =
            "Host=127.0.0.1;Port=1;Database=qrrender;Username=secretoperator;Password=secretpassword;Timeout=1";
        var configuration = new ConfigurationManager
        {
            [StorageSettings.ProviderKey] = "PostgreSql",
            [StorageSettings.ConnectionStringKey] = connectionString
        };
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddCatalogStorage(configuration);
        await using var provider = services.BuildServiceProvider();

        var error = await Assert.ThrowsAsync<InvalidOperationException>(
            () => Program.InitializeCatalogAsync(provider));

        Assert.Contains("PostgreSql", error.Message);
        Assert.DoesNotContain("secretpassword", error.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain("secretoperator", error.ToString(), StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(connectionString, error.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void SqliteConnectionStringParsingFailureDoesNotExposeSecrets()
    {
        var settings = new StorageSettings(StorageProvider.Sqlite, "Data Source=test.db;Mode=InvalidMode");
        var diagnostic = StorageDiagnostics.DescribeStartupFailure(
            settings, new ArgumentException("Invalid Mode for 'Data Source=test.db;Mode=InvalidMode;Password=topsecret'"));

        Assert.Contains("Sqlite", diagnostic);
        Assert.DoesNotContain("topsecret", diagnostic, StringComparison.Ordinal);
    }
}

[CollectionDefinition("CatalogEnvironment", DisableParallelization = true)]
public sealed class CatalogEnvironmentGroup
{
}
