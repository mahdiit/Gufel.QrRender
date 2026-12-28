using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Gufel.QrRender.Api.Features.Assets;
using Gufel.QrRender.Api.Features.Templates;
using Gufel.QrRender.Api.Infrastructure.Storage;
using Xunit;

namespace Gufel.QrRender.IntegrationTests.Catalog;

public class CatalogDocumentationTests
{
    public static TheoryData<StorageProvider> Providers => CatalogProviderTestData.Providers;

    private static readonly Dictionary<string, (string Method, string Url, HttpStatusCode Expected)> ExampleMap =
        new(StringComparer.Ordinal)
        {
            ["asset-frame-create"] = ("POST", "/api/assets", HttpStatusCode.Created),
            ["asset-frame-replace"] = ("PUT", "/api/assets/frame-30", HttpStatusCode.NoContent),
            ["asset-body-create"] = ("POST", "/api/assets", HttpStatusCode.Created),
            ["asset-logo-create"] = ("POST", "/api/assets", HttpStatusCode.Created),
            ["template-create"] = ("POST", "/api/templates", HttpStatusCode.Created),
            ["template-replace"] = ("PUT", "/api/templates/105", HttpStatusCode.NoContent),
            ["template-plain-create"] = ("POST", "/api/templates", HttpStatusCode.Created)
        };

    [Theory]
    [MemberData(nameof(Providers))]
    public async Task DocumentedAssetAndTemplateExamplesReplayAgainstApi(StorageProvider provider)
    {
        var markdown = await File.ReadAllTextAsync(
            Path.Combine(RepositoryPaths.Root, "docs", "catalog-management.md"));
        var examples = ParseExamples(markdown);
        Assert.Equal(ExampleMap.Keys.OrderBy(key => key), examples.Keys.OrderBy(key => key));

        await using var host = await CatalogTestHost.CreateAsync(provider);
        foreach (var tag in new[]
                 {
                     "asset-frame-create", "asset-frame-replace", "asset-body-create", "asset-logo-create",
                     "template-create", "template-replace", "template-plain-create"
                 })
        {
            var (method, url, expected) = ExampleMap[tag];
            var json = examples[tag];
            using var content = new StringContent(json, Encoding.UTF8, "application/json");
            var response = method == "POST"
                ? await host.Client.PostAsync(url, content)
                : await host.Client.PutAsync(url, content);
            Assert.True(expected == response.StatusCode,
                $"{tag} returned {(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
        }

        var frame = await CatalogApiTestHelpers.ReadAsync<AssetDetailResponse>(
            await host.Client.GetAsync("/api/assets/frame-30"));
        var frameGraphic = Assert.Single(frame.Graphics!);
        Assert.Equal(120, frameGraphic.GraphicSize);
        Assert.Contains("<circle", frameGraphic.GraphicData, StringComparison.Ordinal);
        Assert.Equal("translate(0,100) scale(1,-1)", frameGraphic.BottomLeft);

        var body = await CatalogApiTestHelpers.ReadAsync<AssetDetailResponse>(
            await host.Client.GetAsync("/api/assets/body-22"));
        Assert.Equal(16, body.Graphics!.Count);

        var logo = await CatalogApiTestHelpers.ReadAsync<AssetDetailResponse>(
            await host.Client.GetAsync("/api/assets/logo-custom.svg"));
        Assert.Equal("custom.svg", logo.Logo!.FileName);

        var template = await CatalogApiTestHelpers.ReadAsync<TemplateResponse>(
            await host.Client.GetAsync("/api/templates/105"));
        Assert.Equal("Replaced Preset", template.Name);
        Assert.Equal(6, template.Body);
        Assert.Null(template.Logo);
        Assert.Equal("#123456", template.BodyColorGradient);

        var plain = await CatalogApiTestHelpers.ReadAsync<TemplateResponse>(
            await host.Client.GetAsync("/api/templates/106"));
        Assert.Equal("Plain", plain.Name);
        Assert.Equal(0, plain.Body);
        Assert.Null(plain.Logo);
    }

    [Theory]
    [MemberData(nameof(Providers))]
    public async Task GeneratedOpenApiDocumentsExposeEveryRoute(StorageProvider provider)
    {
        await using var host = await CatalogTestHost.CreateAsync(provider);
        foreach (var documentUrl in new[] { "/openapi/v1.json", "/swagger/v1/swagger.json" })
        {
            var response = await host.Client.GetAsync(documentUrl);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            var paths = document.RootElement.GetProperty("paths");
            foreach (var expected in new[]
                     {
                         "/api/assets", "/api/assets/{id}", "/api/templates", "/api/templates/{code}", "/QrCode"
                     })
            {
                Assert.True(paths.TryGetProperty(expected, out _),
                    $"{documentUrl} is missing path '{expected}'.");
            }
        }
    }

    [Fact]
    public void StorageDocumentationCoversConfigurationMigrationBackupAndRollback()
    {
        var markdown = File.ReadAllText(
            Path.Combine(RepositoryPaths.Root, "docs", "catalog-storage.md"));

        foreach (var required in new[]
                 {
                     "Storage__Provider", "ConnectionStrings__QrRender", "dotnet ef migrations add",
                     "dotnet ef database update", "InitialCatalogVersion", "pg_dump", "pg_restore",
                     "docker-compose.sqlite.yml", "docker-compose.postgresql.yml", "Rollback"
                 })
        {
            Assert.Contains(required, markdown, StringComparison.Ordinal);
        }
    }

    private static Dictionary<string, string> ParseExamples(string markdown)
    {
        var examples = new Dictionary<string, string>(StringComparer.Ordinal);
        var matches = Regex.Matches(
            markdown,
            @"```json\s+(?<tag>[a-z0-9-]+)\s*\r?\n(?<json>.*?)\r?\n```",
            RegexOptions.Singleline);
        foreach (Match match in matches)
        {
            examples[match.Groups["tag"].Value] = match.Groups["json"].Value;
        }

        return examples;
    }
}
