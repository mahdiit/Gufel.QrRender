using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Gufel.QrRender.Models.Storage.Model;
using Gufel.QrRender.Providers.Storage;
using Xunit;

namespace Gufel.QrRender.Tests;

public class TemplateDocumentationTests
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        NumberHandling = JsonNumberHandling.AllowReadingFromString
    };

    [Theory]
    [InlineData("Guided-Automatic", null, 4)]
    [InlineData("Guided-Explicit-Zero", 0, 4)]
    [InlineData("Guided-Explicit-Positive", 60, 4)]
    [InlineData("Guided-Modules", null, 6)]
    public void DocumentedQuietZoneExamplesMatchMapperBehavior(
        string name, int? expectedQuietZonePixel, int expectedQuietZoneModules)
    {
        var guide = File.ReadAllText(Path.Combine(RepositoryPaths.Root, "Asset", "template.md"));
        var template = FindDocumentedTemplate(guide, name);
        var repository = new StaticResourceRepository(
            new LogoLoader(new StaticLogoRepository()), [], [template]);

        var option = repository.GetTemplate(template.Code);

        Assert.Equal(expectedQuietZonePixel.HasValue, option.HasExplicitQuietZone);
        if (expectedQuietZonePixel.HasValue)
            Assert.Equal(expectedQuietZonePixel.Value, option.QuietZone);
        Assert.Equal(expectedQuietZoneModules, option.QuietZoneModules);
    }

    private static TemplateDataItem FindDocumentedTemplate(string guide, string name)
    {
        var pattern = $@"```json\s*(?<json>\{{[^`]*?""Name"":\s*""{Regex.Escape(name)}""[^`]*?\}})\s*```";
        var match = Regex.Match(guide, pattern, RegexOptions.Singleline);
        Assert.True(match.Success, $"Asset/template.md must document the '{name}' QuietZonePixel example.");
        return JsonSerializer.Deserialize<TemplateDataItem>(match.Groups["json"].Value, JsonOptions)!;
    }
}
