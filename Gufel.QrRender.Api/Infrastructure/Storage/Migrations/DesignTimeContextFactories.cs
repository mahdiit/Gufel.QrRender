using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Gufel.QrRender.Api.Infrastructure.Storage.Migrations;

public sealed class SqliteCatalogDesignTimeFactory : IDesignTimeDbContextFactory<SqliteCatalogDbContext>
{
    public SqliteCatalogDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<SqliteCatalogDbContext>()
            .UseSqlite("Data Source=qrrender-design.db")
            .Options;
        return new SqliteCatalogDbContext(options);
    }
}

public sealed class PostgreSqlCatalogDesignTimeFactory : IDesignTimeDbContextFactory<PostgreSqlCatalogDbContext>
{
    public PostgreSqlCatalogDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<PostgreSqlCatalogDbContext>()
            .UseNpgsql("Host=localhost;Database=qrrender_design;Username=postgres;Password=postgres")
            .Options;
        return new PostgreSqlCatalogDbContext(options);
    }
}
