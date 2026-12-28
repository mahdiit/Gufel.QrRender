using System.Data.Common;
using System.Globalization;
using System.Text.RegularExpressions;

namespace Gufel.QrRender.Api.Infrastructure.Storage;

public static class StorageDiagnostics
{
    private static readonly string[] SensitiveKeyFragments =
    [
        "password",
        "pwd",
        "user",
        "uid",
        "secret"
    ];

    private static readonly Regex SensitivePairPattern = new(
        @"(?<key>\b(?:password|pwd|username|user\s+id|user|uid|secret)\b)\s*=\s*[^;""'\s]*",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

    public static string DescribeStartupFailure(StorageSettings settings, Exception exception)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(exception);

        var reason = Redact(exception.GetBaseException().Message, settings.ConnectionString);
        return $"Failed to initialize the {settings.Provider} catalog database. " +
               $"Check Storage:Provider and ConnectionStrings:QrRender and ensure the database is available. {reason}";
    }

    public static string Redact(string message, string? connectionString)
    {
        if (string.IsNullOrEmpty(message))
            return message;

        var redacted = message;
        if (!string.IsNullOrWhiteSpace(connectionString))
        {
            redacted = redacted.Replace(connectionString, "[REDACTED]", StringComparison.OrdinalIgnoreCase);
            try
            {
                var builder = new DbConnectionStringBuilder { ConnectionString = connectionString };
                foreach (string key in builder.Keys)
                {
                    if (!IsSensitive(key))
                        continue;

                    var value = Convert.ToString(builder[key], CultureInfo.InvariantCulture);
                    if (!string.IsNullOrEmpty(value))
                        redacted = redacted.Replace(value, "[REDACTED]", StringComparison.OrdinalIgnoreCase);
                }
            }
            catch (ArgumentException)
            {
                // The connection string itself is already redacted above.
            }
        }

        redacted = SensitivePairPattern.Replace(
            redacted,
            match => match.Groups["key"].Value + "=[REDACTED]");
        return redacted;
    }

    private static bool IsSensitive(string key)
        => SensitiveKeyFragments.Any(fragment => key.Contains(fragment, StringComparison.OrdinalIgnoreCase));
}
