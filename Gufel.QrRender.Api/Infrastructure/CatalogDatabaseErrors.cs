using Microsoft.Data.Sqlite;
using Npgsql;

namespace Gufel.QrRender.Api.Infrastructure;

public static class CatalogDatabaseErrors
{
    public static bool IsConflict(Exception exception)
    {
        ArgumentNullException.ThrowIfNull(exception);

        for (var current = exception; current is not null; current = current.InnerException)
        {
            if (current is SqliteException { SqliteErrorCode: 19 }
                or PostgresException { SqlState: "23505" or "23503" })
                return true;
        }

        return false;
    }
}
