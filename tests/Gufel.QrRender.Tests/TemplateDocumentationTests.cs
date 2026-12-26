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
    [InlineData("Guided-Automatic", 140)]
    [InlineData("Guided-Explicit-Zero", 0)]
    [InlineData("Guided-Explicit-Positive", 60)]
    public void DocumentedQuietZoneExamplesMatchMapperBehavior(string name, int expectedQuietZone)
    {
        var guide = File.ReadAllText(Path.Combine(RepositoryPaths.Root, "Asset", "template.md"));
        var template = FindDocumentedTemplate(guide, name);
        var repository = new StaticResourceRepository(
            new LogoLoader(new StaticLogoRepository()), [], [template]);

        var option = repository.GetTemplate(template.Code);

        Assert.Equal(expectedQuietZone, option.QuietZone);
    }

    private static TemplateDataItem FindDocumentedTemplate(string guide, string name)
    {
        var pattern = $@"```json\s*(?<json>\{{[^`]*?""Name"":\s*""{Regex.Escape(name)}""[^`]*?\}})\s*```";
        var match = Regex.Match(guide, pattern, RegexOptions.Singleline);
        Assert.True(match.Success, $"Asset/template.md must document the '{name}' QuietZonePixel example.");
        return JsonSerializer.Deserialize<TemplateDataItem>(match.Groups["json"].Value, JsonOptions)!;
    }
}
