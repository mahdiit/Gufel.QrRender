using Microsoft.EntityFrameworkCore;

namespace Gufel.QrRender.Api.Infrastructure.Storage;

public static class CatalogStorageServiceCollectionExtensions
{
    public static IServiceCollection AddCatalogStorage(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        var settings = StorageSettings.Resolve(configuration);
        services.AddSingleton(settings);

        if (settings.Provider == StorageProvider.Sqlite)
        {
            services.AddDbContext<SqliteCatalogDbContext>(options =>
                options.UseSqlite(settings.BuildSqliteConnectionString()));
            services.AddScoped<CatalogDbContext>(provider => provider.GetRequiredService<SqliteCatalogDbContext>());
        }
        else
        {
            services.AddDbContext<PostgreSqlCatalogDbContext>(options =>
                options.UseNpgsql(settings.ConnectionString));
            services.AddScoped<CatalogDbContext>(provider => provider.GetRequiredService<PostgreSqlCatalogDbContext>());
        }

        services.AddScoped<CatalogInitializer>();
        return services;
    }
}
