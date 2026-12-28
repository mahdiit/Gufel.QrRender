using System.Text.RegularExpressions;
using Gufel.QrRender.Api;
using Gufel.QrRender.Api.Infrastructure.Storage;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Npgsql;
using Xunit;

namespace Gufel.QrRender.IntegrationTests.Catalog;

public abstract class TestDatabase
{
    public abstract StorageProvider Provider { get; }

    public abstract string ConnectionString { get; }

    public static async Task<TestDatabase> CreateAsync(StorageProvider provider, CancellationToken cancellationToken = default)
    {
        return provider switch
        {
            StorageProvider.Sqlite => await SqliteTestDatabase.CreateAsync(cancellationToken),
            StorageProvider.PostgreSql => await PostgresTestDatabase.CreateAsync(cancellationToken),
            _ => throw new ArgumentOutOfRangeException(nameof(provider), provider, null)
        };
    }

    public abstract Task DisposeAsync();

    public DbContextOptions<SqliteCatalogDbContext> SqliteOptions()
        => new DbContextOptionsBuilder<SqliteCatalogDbContext>()
            .UseSqlite(SqliteConnectionString(ConnectionString))
            .Options;

    public DbContextOptions<PostgreSqlCatalogDbContext> PostgresOptions()
        => new DbContextOptionsBuilder<PostgreSqlCatalogDbContext>()
            .UseNpgsql(ConnectionString)
            .Options;

    public CatalogDbContext CreateContext()
        => Provider == StorageProvider.Sqlite
            ? new SqliteCatalogDbContext(SqliteOptions())
            : new PostgreSqlCatalogDbContext(PostgresOptions());

    public static string SqliteConnectionString(string connectionString)
        => new SqliteConnectionStringBuilder(connectionString) { ForeignKeys = true }.ToString();
}

public sealed class SqliteTestDatabase : TestDatabase
{
    private readonly string _directory;

    private SqliteTestDatabase(string directory, string connectionString)
    {
        _directory = directory;
        ConnectionString = connectionString;
    }

    public override StorageProvider Provider => StorageProvider.Sqlite;

    public override string ConnectionString { get; }

    public static Task<SqliteTestDatabase> CreateAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var directory = Path.Combine(Path.GetTempPath(), "gufel-qrrender-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        var databasePath = Path.Combine(directory, "qrrender.db");
        return Task.FromResult(new SqliteTestDatabase(directory, $"Data Source={databasePath}"));
    }

    public override Task DisposeAsync()
    {
        try
        {
            if (Directory.Exists(_directory))
                Directory.Delete(_directory, recursive: true);
        }
        catch (IOException)
        {
            // Best-effort cleanup for test files still held by a pooled connection.
        }

        return Task.CompletedTask;
    }
}

public sealed class PostgresTestDatabase : TestDatabase
{
    private readonly string _databaseName;
    private readonly string _adminConnectionString;

    private PostgresTestDatabase(string databaseName, string adminConnectionString, string connectionString)
    {
        _databaseName = databaseName;
        _adminConnectionString = adminConnectionString;
        ConnectionString = connectionString;
    }

    public override StorageProvider Provider => StorageProvider.PostgreSql;

    public override string ConnectionString { get; }

    public static async Task<PostgresTestDatabase> CreateAsync(CancellationToken cancellationToken = default)
    {
        var adminConnectionString = PostgresTestEnvironment.RequireAdminConnectionString();
        var databaseName = $"qrrender_test_{Guid.NewGuid():N}";
        PostgresTestEnvironment.EnsureIsolatedTestDatabaseName(databaseName);

        try
        {
            await using var admin = new NpgsqlConnection(adminConnectionString);
            await admin.OpenAsync(cancellationToken);
            await using var command = admin.CreateCommand();
            command.CommandText = $"CREATE DATABASE \"{databaseName}\"";
            await command.ExecuteNonQueryAsync(cancellationToken);
        }
        catch (Exception ex) when (ex is NpgsqlException or InvalidOperationException)
        {
            throw new InvalidOperationException(
                $"PostgreSQL provider tests could not connect to the isolated test server configured by " +
                $"{PostgresTestEnvironment.VariableName}: {StorageDiagnostics.Redact(ex.Message, adminConnectionString)}",
                ex);
        }

        var builder = new NpgsqlConnectionStringBuilder(adminConnectionString)
        {
            Database = databaseName,
            Pooling = false
        };
        return new PostgresTestDatabase(databaseName, adminConnectionString, builder.ConnectionString);
    }

    public override async Task DisposeAsync()
    {
        NpgsqlConnection.ClearAllPools();
        try
        {
            await using var admin = new NpgsqlConnection(_adminConnectionString);
            await admin.OpenAsync();
            await using var command = admin.CreateCommand();
            PostgresTestEnvironment.EnsureIsolatedTestDatabaseName(_databaseName);
            command.CommandText = $"DROP DATABASE IF EXISTS \"{_databaseName}\" WITH (FORCE)";
            await command.ExecuteNonQueryAsync();
        }
        catch (NpgsqlException)
        {
            // Best-effort cleanup; the test database is uniquely named.
        }
    }
}

public static class PostgresTestEnvironment
{
    public const string VariableName = "QRRENDER_TEST_POSTGRES";
    private static readonly Regex TestDatabaseNamePattern = new(
        @"^qrrender_test_[0-9a-f]{32}$",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);

    public static string RequireAdminConnectionString(string? configuredValue = null)
    {
        var raw = configuredValue ?? Environment.GetEnvironmentVariable(VariableName);
        if (string.IsNullOrWhiteSpace(raw))
        {
            throw new InvalidOperationException(
                $"PostgreSQL provider tests require the {VariableName} environment variable to contain a connection " +
                "string for an isolated PostgreSQL test server. Tests create and drop uniquely named " +
                "'qrrender_test_*' databases there and never target an operator database.");
        }

        NpgsqlConnectionStringBuilder builder;
        try
        {
            builder = new NpgsqlConnectionStringBuilder(raw);
        }
        catch (Exception ex) when (ex is ArgumentException or FormatException)
        {
            throw new InvalidOperationException(
                $"The {VariableName} environment variable does not contain a valid PostgreSQL connection string.");
        }

        builder.Database = "postgres";
        builder.Timeout = 5;
        builder.CommandTimeout = 5;
        builder.Pooling = false;
        return builder.ConnectionString;
    }

    public static void EnsureIsolatedTestDatabaseName(string databaseName)
    {
        if (string.IsNullOrEmpty(databaseName) || !TestDatabaseNamePattern.IsMatch(databaseName))
        {
            throw new InvalidOperationException(
                $"Refusing to use database '{databaseName}'. Provider tests only target isolated " +
                "'qrrender_test_<guid>' databases.");
        }
    }

    public static async Task EnsureServerAvailableAsync(
        string? configuredValue = null,
        CancellationToken cancellationToken = default)
    {
        var adminConnectionString = RequireAdminConnectionString(configuredValue);
        try
        {
            await using var admin = new NpgsqlConnection(adminConnectionString);
            await admin.OpenAsync(cancellationToken);
        }
        catch (Exception ex) when (ex is NpgsqlException or InvalidOperationException or TimeoutException)
        {
            throw new InvalidOperationException(
                $"PostgreSQL provider tests could not connect to the isolated test server configured by " +
                $"{VariableName}: {StorageDiagnostics.Redact(ex.Message, adminConnectionString)}",
                ex);
        }
    }
}

public sealed class CatalogTestHost : IAsyncDisposable
{
    private readonly WebApplicationFactory<Program> _factory;
    private readonly TestDatabase _database;
    private readonly bool _ownsDatabase;
    private readonly HttpClient _client;

    private CatalogTestHost(
        WebApplicationFactory<Program> factory,
        TestDatabase database,
        bool ownsDatabase,
        HttpClient client)
    {
        _factory = factory;
        _database = database;
        _ownsDatabase = ownsDatabase;
        _client = client;
    }

    public TestDatabase Database => _database;

    public HttpClient Client => _client;

    public IServiceProvider Services => _factory.Services;

    public static async Task<CatalogTestHost> CreateAsync(
        StorageProvider provider,
        CancellationToken cancellationToken = default)
    {
        var database = await TestDatabase.CreateAsync(provider, cancellationToken);
        return await CreateAsync(database, ownsDatabase: true);
    }

    public static async Task<CatalogTestHost> CreateAsync(TestDatabase database, bool ownsDatabase = false)
    {
        var factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder =>
            {
                builder.UseSetting(StorageSettings.ProviderKey, database.Provider.ToString());
                builder.UseSetting(StorageSettings.ConnectionStringKey, database.ConnectionString);
                builder.ConfigureLogging(logging => logging.ClearProviders());
            });

        var client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false
        });
        return await Task.FromResult(new CatalogTestHost(factory, database, ownsDatabase, client));
    }

    public async ValueTask DisposeAsync()
    {
        _client.Dispose();
        await _factory.DisposeAsync();
        if (_ownsDatabase)
            await _database.DisposeAsync();
    }
}

public static class CatalogProviderTestData
{
    public static TheoryData<StorageProvider> Providers => new()
    {
        StorageProvider.Sqlite,
        StorageProvider.PostgreSql
    };
}
