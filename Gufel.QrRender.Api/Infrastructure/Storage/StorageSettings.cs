using Microsoft.Data.Sqlite;

namespace Gufel.QrRender.Api.Infrastructure.Storage;

public enum StorageProvider
{
    Sqlite,
    PostgreSql
}

public sealed record StorageSettings(StorageProvider Provider, string ConnectionString)
{
    public const string DefaultSqliteConnectionString = "Data Source=qrrender.db";
    public const string ProviderKey = "Storage:Provider";
    public const string ConnectionStringKey = "ConnectionStrings:QrRender";

    public static StorageSettings Resolve(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        var providerValue = configuration[ProviderKey];
        var provider = ParseProvider(providerValue);
        var configuredConnection = configuration[ConnectionStringKey];

        if (provider == StorageProvider.PostgreSql)
        {
            if (string.IsNullOrWhiteSpace(configuredConnection))
                throw new InvalidOperationException(
                    $"ConnectionStrings:QrRender is required when Storage:Provider is '{StorageProvider.PostgreSql}'.");

            return new StorageSettings(provider, configuredConnection);
        }

        var connection = string.IsNullOrWhiteSpace(configuredConnection)
            ? DefaultSqliteConnectionString
            : configuredConnection;
        return new StorageSettings(provider, connection);
    }

    public static StorageProvider ParseProvider(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return StorageProvider.Sqlite;

        foreach (var candidate in Enum.GetValues<StorageProvider>())
        {
            if (string.Equals(candidate.ToString(), value.Trim(), StringComparison.OrdinalIgnoreCase))
                return candidate;
        }

        throw new InvalidOperationException(
            $"Unsupported storage provider '{value}'. Supported values: {string.Join(", ", Enum.GetNames<StorageProvider>())}.");
    }

    public string BuildSqliteConnectionString()
    {
        var builder = new SqliteConnectionStringBuilder(ConnectionString)
        {
            ForeignKeys = true
        };
        return builder.ToString();
    }
}
