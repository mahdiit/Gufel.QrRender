using System.Text.Json;

const string recordOption = "--record-output=";
var outputPath = args
    .FirstOrDefault(arg => arg.StartsWith(recordOption, StringComparison.Ordinal))
    ?[recordOption.Length..];

if (string.IsNullOrEmpty(outputPath))
    return 2;

File.WriteAllText(outputPath, JsonSerializer.Serialize(args));
return 0;
