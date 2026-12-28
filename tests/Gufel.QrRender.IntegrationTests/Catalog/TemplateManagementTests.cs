using System.Net;
using System.Text.Json;
using Gufel.QrRender.Api.Features.Templates;
using Gufel.QrRender.Api.Infrastructure.Storage;
using Gufel.QrRender.Api.Infrastructure.Storage.Entities;
using Xunit;

namespace Gufel.QrRender.IntegrationTests.Catalog;

public class TemplateManagementTests
{
    public static TheoryData<StorageProvider> Providers => CatalogProviderTestData.Providers;

    [Theory]
    [MemberData(nameof(Providers))]
    public async Task SeededTemplatesListAscendingAndDetailExposesAllRenderSettings(StorageProvider provider)
    {
        await using var host = await CatalogTestHost.CreateAsync(provider);

        var listResponse = await host.Client.GetAsync("/api/templates");
        Assert.Equal(HttpStatusCode.OK, listResponse.StatusCode);
        var listJson = await listResponse.Content.ReadAsStringAsync();
        var summaries = JsonSerializer.Deserialize<List<TemplateSummaryResponse>>(
            listJson, CatalogApiTestHelpers.JsonOptions)!;
        Assert.Equal(29, summaries.Count);
        Assert.Equal(Enumerable.Range(1, 29), summaries.Select(item => item.Code));
        Assert.Equal("Classic", summaries[0].Name);
        Assert.Equal("Ember", summaries[^1].Name);
        Assert.DoesNotContain("bodyColor", listJson, StringComparison.OrdinalIgnoreCase);

        var classic = await CatalogApiTestHelpers.ReadAsync<TemplateResponse>(
            await host.Client.GetAsync("/api/templates/3"));
        Assert.Equal(3, classic.Code);
        Assert.Equal("Facebook", classic.Name);
        Assert.Equal("#2C4270", classic.BodyColor);
        Assert.Equal("#3B5998", classic.FrameColor);
        Assert.Equal("#3B5998", classic.BallColor);
        Assert.Equal("#FFFFFF", classic.BackgroundColor);
        Assert.Equal(60, classic.QuietZonePixel);
        Assert.Null(classic.QuietZoneModules);
        Assert.Equal(2, classic.Frame);
        Assert.Equal(2, classic.Ball);
        Assert.Equal(15, classic.Body);
        Assert.Equal("facebook.svg", classic.Logo);
        Assert.True(string.IsNullOrEmpty(classic.BodyColorGradient));
        Assert.Null(classic.GradientOnEyes);
        Assert.Null(classic.GradientType);

        var gradient = await CatalogApiTestHelpers.ReadAsync<TemplateResponse>(
            await host.Client.GetAsync("/api/templates/8"));
        Assert.Equal("VK-Gradient", gradient.Name);
        Assert.Equal("#309195", gradient.BodyColorGradient);
        Assert.Equal(1, gradient.GradientOnEyes);
        Assert.Equal(1, gradient.GradientType);
        Assert.Equal("linkedin.svg", gradient.Logo);

        Assert.Equal(HttpStatusCode.NotFound, (await host.Client.GetAsync("/api/templates/999")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await host.Client.GetAsync("/api/templates/0")).StatusCode);
    }

    [Theory]
    [MemberData(nameof(Providers))]
    public async Task TemplateCrudLifecycleCreatesReplacesClearsLogoAndDeletes(StorageProvider provider)
    {
        await using var host = await CatalogTestHost.CreateAsync(provider);

        var request = CatalogApiTestHelpers.TemplateRequest(
            105, "Custom Preset", frame: 12, ball: 13, body: 6, logo: "facebook.svg") with
        {
            BodyColor = "#112233",
            FrameColor = "#223344",
            BallColor = "#334455",
            BackgroundColor = "#FFFFFF",
            BodyColorGradient = "#123456",
            GradientType = 2,
            GradientOnEyes = 1,
            QuietZonePixel = null,
            QuietZoneModules = 6
        };
        var create = await CatalogApiTestHelpers.PostJsonAsync(host.Client, "/api/templates", request);
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        Assert.Equal("/api/templates/105", create.Headers.Location?.ToString());
        var created = await CatalogApiTestHelpers.ReadAsync<TemplateResponse>(create);
        Assert.Equal(105, created.Code);
        Assert.Equal("Custom Preset", created.Name);

        var detail = await CatalogApiTestHelpers.ReadAsync<TemplateResponse>(
            await host.Client.GetAsync("/api/templates/105"));
        Assert.Equal("#112233", detail.BodyColor);
        Assert.Equal("#123456", detail.BodyColorGradient);
        Assert.Equal(2, detail.GradientType);
        Assert.Equal(1, detail.GradientOnEyes);
        Assert.Null(detail.QuietZonePixel);
        Assert.Equal(6, detail.QuietZoneModules);
        Assert.Equal(12, detail.Frame);
        Assert.Equal(13, detail.Ball);
        Assert.Equal(6, detail.Body);
        Assert.Equal("facebook.svg", detail.Logo);

        var list = await CatalogApiTestHelpers.ReadAsync<List<TemplateSummaryResponse>>(
            await host.Client.GetAsync("/api/templates"));
        Assert.Equal(30, list.Count);
        Assert.Equal(105, list[^1].Code);

        var replacement = request with
        {
            Code = 105,
            Name = "Replaced Preset",
            BodyColor = "#445566",
            FrameColor = "#556677",
            BallColor = "#667788",
            BackgroundColor = "#FAFAFA",
            BodyColorGradient = null,
            GradientType = null,
            GradientOnEyes = null,
            QuietZonePixel = 0,
            QuietZoneModules = null,
            Frame = 0,
            Ball = 0,
            Body = 0,
            Logo = null
        };
        var replace = await CatalogApiTestHelpers.PutJsonAsync(host.Client, "/api/templates/105", replacement);
        Assert.Equal(HttpStatusCode.NoContent, replace.StatusCode);
        var replaced = await CatalogApiTestHelpers.ReadAsync<TemplateResponse>(
            await host.Client.GetAsync("/api/templates/105"));
        Assert.Equal("Replaced Preset", replaced.Name);
        Assert.Equal("#445566", replaced.BodyColor);
        Assert.Equal(0, replaced.QuietZonePixel);
        Assert.Null(replaced.QuietZoneModules);
        Assert.Equal(0, replaced.Frame);
        Assert.Equal(0, replaced.Ball);
        Assert.Equal(0, replaced.Body);
        Assert.Null(replaced.Logo);
        Assert.Null(replaced.BodyColorGradient);

        var clearLogo = await CatalogApiTestHelpers.PutJsonAsync(
            host.Client,
            "/api/templates/105",
            replacement with { Name = "With Logo", Logo = "facebook.svg" });
        Assert.Equal(HttpStatusCode.NoContent, clearLogo.StatusCode);
        Assert.Equal("facebook.svg",
            (await CatalogApiTestHelpers.ReadAsync<TemplateResponse>(
                await host.Client.GetAsync("/api/templates/105"))).Logo);
        var removeLogo = await CatalogApiTestHelpers.PutJsonAsync(
            host.Client,
            "/api/templates/105",
            replacement with { Name = "Without Logo", Logo = null });
        Assert.Equal(HttpStatusCode.NoContent, removeLogo.StatusCode);
        Assert.Null((await CatalogApiTestHelpers.ReadAsync<TemplateResponse>(
            await host.Client.GetAsync("/api/templates/105"))).Logo);

        var duplicate = await CatalogApiTestHelpers.PostJsonAsync(host.Client, "/api/templates", request);
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        Assert.Equal("Without Logo",
            (await CatalogApiTestHelpers.ReadAsync<TemplateResponse>(
                await host.Client.GetAsync("/api/templates/105"))).Name);

        var mismatchedCode = await CatalogApiTestHelpers.PutJsonAsync(
            host.Client, "/api/templates/105", replacement with { Code = 106 });
        Assert.Equal(HttpStatusCode.BadRequest, mismatchedCode.StatusCode);
        Assert.True((await CatalogApiTestHelpers.ReadValidationErrorsAsync(mismatchedCode)).ContainsKey("code"));

        Assert.Equal(HttpStatusCode.NotFound,
            (await CatalogApiTestHelpers.PutJsonAsync(
                host.Client, "/api/templates/999", replacement with { Code = 999 })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await host.Client.DeleteAsync("/api/templates/999")).StatusCode);

        var delete = await host.Client.DeleteAsync("/api/templates/105");
        Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await host.Client.GetAsync("/api/templates/105")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await host.Client.DeleteAsync("/api/templates/105")).StatusCode);
        var listAfterDelete = await CatalogApiTestHelpers.ReadAsync<List<TemplateSummaryResponse>>(
            await host.Client.GetAsync("/api/templates"));
        Assert.Equal(29, listAfterDelete.Count);
    }

    [Theory]
    [MemberData(nameof(Providers))]
    public async Task DeleteTemplatePreservesAssets(StorageProvider provider)
    {
        await using var host = await CatalogTestHost.CreateAsync(provider);

        var delete = await host.Client.DeleteAsync("/api/templates/3");
        Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);

        Assert.Equal(HttpStatusCode.OK, (await host.Client.GetAsync("/api/assets/frame-2")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await host.Client.GetAsync("/api/assets/ball-2")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await host.Client.GetAsync("/api/assets/body-15")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await host.Client.GetAsync("/api/assets/logo-facebook.svg")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await host.Client.DeleteAsync("/api/templates/3")).StatusCode);
    }

    [Theory]
    [MemberData(nameof(Providers))]
    public async Task InvalidTemplateWritesReturnFieldErrorsAndLeaveCatalogUnchanged(StorageProvider provider)
    {
        await using var host = await CatalogTestHost.CreateAsync(provider);
        var baseline = await host.Client.GetStringAsync("/api/templates/1");

        async Task AssertInvalid(TemplateWriteRequest request, string expectedField)
        {
            var response = await CatalogApiTestHelpers.PostJsonAsync(host.Client, "/api/templates", request);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            var errors = await CatalogApiTestHelpers.ReadValidationErrorsAsync(response);
            Assert.True(errors.ContainsKey(expectedField),
                $"Expected error '{expectedField}', got [{string.Join(", ", errors.Keys)}].");
        }

        var baseRequest = CatalogApiTestHelpers.TemplateRequest(107);
        await AssertInvalid(baseRequest with { Code = 0 }, "code");
        await AssertInvalid(baseRequest with { Name = "   " }, "name");
        await AssertInvalid(baseRequest with { BodyColor = "red" }, "bodyColor");
        await AssertInvalid(baseRequest with { FrameColor = "#12345" }, "frameColor");
        await AssertInvalid(baseRequest with { BallColor = "" }, "ballColor");
        await AssertInvalid(baseRequest with { BackgroundColor = "#GGGGGG" }, "backgroundColor");
        await AssertInvalid(baseRequest with { GradientType = 3 }, "gradientType");
        await AssertInvalid(baseRequest with { GradientOnEyes = 2 }, "gradientOnEyes");
        await AssertInvalid(baseRequest with { GradientType = 1 }, "bodyColorGradient");
        await AssertInvalid(baseRequest with { GradientType = 2, BodyColorGradient = null }, "bodyColorGradient");
        await AssertInvalid(baseRequest with { QuietZonePixel = -1 }, "quietZonePixel");
        await AssertInvalid(baseRequest with { QuietZoneModules = -1 }, "quietZoneModules");
        await AssertInvalid(baseRequest with { Frame = 300 }, "frame");
        await AssertInvalid(baseRequest with { Ball = 300 }, "ball");
        await AssertInvalid(baseRequest with { Body = 300 }, "body");
        await AssertInvalid(baseRequest with { Frame = 77 }, "frame");
        await AssertInvalid(baseRequest with { Ball = 77 }, "ball");
        await AssertInvalid(baseRequest with { Body = 22 }, "body");
        await AssertInvalid(baseRequest with { Logo = "absent.svg" }, "logo");
        await AssertInvalid(baseRequest with { Logo = "../facebook.svg" }, "logo");

        Assert.Equal(HttpStatusCode.NotFound, (await host.Client.GetAsync("/api/templates/107")).StatusCode);
        Assert.Equal(baseline, await host.Client.GetStringAsync("/api/templates/1"));

        await using (var db = host.Database.CreateContext())
        {
            db.Assets.AddRange(
                new AssetEntity { Id = "frame-30", Kind = AssetKind.Ball, Key = "30" },
                new AssetEntity { Id = "ball-30", Kind = AssetKind.Frame, Key = "30" },
                new AssetEntity { Id = "body-22", Kind = AssetKind.Frame, Key = "body-22-key" },
                new AssetEntity { Id = "logo-bad.svg", Kind = AssetKind.Frame, Key = "bad.svg-key" });
            await db.SaveChangesAsync();
        }

        var wrongKinds = baseRequest with
        {
            Frame = 30,
            Ball = 30,
            Body = 22,
            Logo = "bad.svg"
        };
        var wrongKindResponse = await CatalogApiTestHelpers.PostJsonAsync(host.Client, "/api/templates", wrongKinds);
        Assert.Equal(HttpStatusCode.BadRequest, wrongKindResponse.StatusCode);
        var wrongKindErrors = await CatalogApiTestHelpers.ReadValidationErrorsAsync(wrongKindResponse);
        Assert.True(wrongKindErrors.ContainsKey("frame"));
        Assert.True(wrongKindErrors.ContainsKey("ball"));
        Assert.True(wrongKindErrors.ContainsKey("body"));
        Assert.True(wrongKindErrors.ContainsKey("logo"));
        Assert.Equal(HttpStatusCode.NotFound, (await host.Client.GetAsync("/api/templates/107")).StatusCode);
    }

    [Theory]
    [MemberData(nameof(Providers))]
    public async Task ConcurrentTemplateReferenceAndAssetDeletionCannotLeaveDanglingReferences(StorageProvider provider)
    {
        await using var host = await CatalogTestHost.CreateAsync(provider);

        for (var iteration = 0; iteration < 3; iteration++)
        {
            var assetKey = 30 + iteration;
            var templateCode = 107 + iteration;
            var createAsset = await CatalogApiTestHelpers.PostJsonAsync(
                host.Client,
                "/api/assets",
                CatalogApiTestHelpers.FrameRequest($"frame-{assetKey}"));
            Assert.Equal(HttpStatusCode.Created, createAsset.StatusCode);

            var createTemplateTask = CatalogApiTestHelpers.PostJsonAsync(
                host.Client,
                "/api/templates",
                CatalogApiTestHelpers.TemplateRequest(templateCode, $"Race {iteration}", frame: assetKey));
            var deleteAssetTask = host.Client.DeleteAsync($"/api/assets/frame-{assetKey}");
            await Task.WhenAll(createTemplateTask, deleteAssetTask);
            var createTemplate = await createTemplateTask;
            var deleteAsset = await deleteAssetTask;

            var templateCreated = createTemplate.StatusCode == HttpStatusCode.Created;
            var assetDeleted = deleteAsset.StatusCode == HttpStatusCode.NoContent;
            Assert.False(templateCreated && assetDeleted,
                $"Template creation and asset deletion both succeeded for iteration {iteration}.");

            if (templateCreated)
            {
                Assert.Equal(HttpStatusCode.Conflict, deleteAsset.StatusCode);
                Assert.Equal(HttpStatusCode.OK, (await host.Client.GetAsync($"/api/assets/frame-{assetKey}")).StatusCode);
                Assert.Equal(HttpStatusCode.OK, (await host.Client.GetAsync($"/api/templates/{templateCode}")).StatusCode);
            }
            else
            {
                Assert.Contains(createTemplate.StatusCode, new[]
                {
                    HttpStatusCode.BadRequest,
                    HttpStatusCode.Conflict
                });
                Assert.Equal(HttpStatusCode.NotFound, (await host.Client.GetAsync($"/api/templates/{templateCode}")).StatusCode);
                if (assetDeleted)
                    Assert.Equal(HttpStatusCode.NotFound,
                        (await host.Client.GetAsync($"/api/assets/frame-{assetKey}")).StatusCode);
                else
                    Assert.Equal(HttpStatusCode.OK,
                        (await host.Client.GetAsync($"/api/assets/frame-{assetKey}")).StatusCode);
            }
        }
    }
}
