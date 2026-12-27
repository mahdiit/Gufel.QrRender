using System.Globalization;
using Gufel.QrRender.Models;
using Gufel.QrRender.Models.Storage.Model;
using SkiaSharp;
using Xunit;

namespace Gufel.QrRender.Tests.TemplateRegression;

[Collection("QrRender")]
[Trait(TemplateRegressionSupport.TraitCategoryName, TemplateRegressionSupport.TraitCategoryValue)]
public class TemplateVisualRegressionTests
{
    public static IEnumerable<object[]> CatalogTemplates
    {
        get
        {
            var repository = TemplateRegressionSupport.CreateRepository();
            return repository.Templates.Select(template => new object[] { template.Code });
        }
    }

    [Fact]
    public void VisualBaselineManifestCoversCornersGradientsLogosAndEveryTemplate()
    {
        if (TemplateRegressionSupport.UpdateVisualBaselines)
            Assert.Skip("Visual baseline update mode regenerates the manifest.");

        var repository = TemplateRegressionSupport.CreateRepository();
        var manifest = TemplateRegressionSupport.LoadVisualBaselineManifest();

        Assert.Equal(1, manifest.Version);
        Assert.Equal(TemplateRegressionSupport.BaselinePayloadCase, manifest.PayloadCase);
        Assert.Equal(TemplateRegressionSupport.UrlPayload, manifest.Payload);
        Assert.Equal(TemplateRegressionSupport.BaselineEcc, manifest.Ecc);
        Assert.Equal(TemplateRegressionSupport.BaselineBoxSize, manifest.BoxSize);
        Assert.Equal(TemplateRegressionSupport.ExporterName, manifest.Exporter);
        Assert.Equal(
            repository.Templates.Select(template => template.Code).OrderBy(code => code),
            manifest.Baselines.Select(entry => entry.TemplateId).OrderBy(code => code));
        Assert.Equal(
            manifest.Baselines.Count,
            manifest.Baselines.Select(entry => entry.TemplateId).Distinct().Count());

        Assert.True(
            manifest.Baselines.Count(entry => entry.HasLogo) >= 5,
            "Visual baselines must include logo templates.");
        Assert.Contains(manifest.Baselines, entry => entry.BackgroundType == nameof(QrColorType.LinearGradient));
        Assert.Contains(manifest.Baselines, entry => entry.BackgroundType == nameof(QrColorType.RadialGradient));
        Assert.Contains(manifest.Baselines, entry => entry.GradientOnEyes);
        Assert.True(
            manifest.Baselines.Select(entry => entry.Frame).Distinct().Count() >= 10,
            "Visual baselines must cover varied corner frames.");
        Assert.True(
            manifest.Baselines.Select(entry => entry.Ball).Distinct().Count() >= 10,
            "Visual baselines must cover varied corner centers.");

        foreach (var entry in manifest.Baselines)
        {
            Assert.Equal(TemplateRegressionSupport.BaselinePayloadCase, entry.PayloadCase);
            Assert.Equal(TemplateRegressionSupport.BaselineBoxSize, entry.BoxSize);
            Assert.Equal(TemplateRegressionSupport.ExporterName, entry.Exporter);
            Assert.True(entry.Width > 0 && entry.Height > 0, $"Baseline for template {entry.TemplateId} has invalid dimensions.");
            Assert.False(string.IsNullOrWhiteSpace(entry.Sha256), $"Baseline for template {entry.TemplateId} has no SHA-256 hash.");

            var baselinePath = TemplateRegressionSupport.BaselineFilePath(entry.File);
            Assert.True(File.Exists(baselinePath), $"Baseline image for template {entry.TemplateId} was not found at '{baselinePath}'.");
            var baselineBytes = File.ReadAllBytes(baselinePath);
            Assert.Equal(entry.Sha256, TemplateRegressionSupport.Sha256(baselineBytes));
        }
    }

    [Theory]
    [MemberData(nameof(CatalogTemplates))]
    public void TemplateMatchesVisualBaseline(int templateId)
    {
        var repository = TemplateRegressionSupport.CreateRepository();
        var template = repository.Templates.Single(candidate => candidate.Code == templateId);
        var (svg, _, option) = TemplateRegressionSupport.RenderTemplate(
            repository,
            templateId,
            TemplateRegressionSupport.UrlPayload,
            TemplateRegressionSupport.BaselineBoxSize);
        var pngBytes = TemplateRegressionSupport.ExportPng(
            svg,
            string.Create(CultureInfo.InvariantCulture, $"template-{templateId:00}-baseline.svg"));
        using var currentBitmap = SKBitmap.Decode(pngBytes)
            ?? throw new InvalidDataException($"Exported PNG for template {templateId} could not be decoded.");

        if (TemplateRegressionSupport.UpdateVisualBaselines)
        {
            UpdateBaseline(template, option, pngBytes, currentBitmap.Width, currentBitmap.Height);
            return;
        }

        var manifest = TemplateRegressionSupport.LoadVisualBaselineManifest();
        var entry = manifest.Baselines.SingleOrDefault(candidate => candidate.TemplateId == templateId)
            ?? throw new InvalidDataException(
                $"No visual baseline entry exists for template ID {templateId} ({template.Name}) in " +
                $"'{TemplateRegressionSupport.VisualBaselineManifestPath}'. " +
                "Run the visual baseline update command documented in docs/template-regression-tests.md and review the changed images.");

        var failureDetails = string.Create(
            CultureInfo.InvariantCulture,
            $"template ID {templateId} ({template.Name}), payload case '{TemplateRegressionSupport.BaselinePayloadCase}', " +
            $"boxSize {TemplateRegressionSupport.BaselineBoxSize}px, image {currentBitmap.Width}x{currentBitmap.Height}, " +
            $"exporter {TemplateRegressionSupport.ExporterName}");

        var baselinePath = TemplateRegressionSupport.BaselineFilePath(entry.File);
        Assert.True(File.Exists(baselinePath), $"Baseline image for {failureDetails} was not found at '{baselinePath}'.");

        var baselineBytes = File.ReadAllBytes(baselinePath);
        Assert.True(
            string.Equals(entry.Sha256, TemplateRegressionSupport.Sha256(baselineBytes), StringComparison.Ordinal),
            $"Baseline SHA-256 mismatch for {failureDetails}. The baseline image was modified outside the reviewed update flow; " +
            "restore it or regenerate baselines and review the changed PNGs and manifest.");

        using var baselineBitmap = SKBitmap.Decode(baselineBytes)
            ?? throw new InvalidDataException($"Baseline PNG for template {templateId} could not be decoded.");
        if (baselineBitmap.Width != currentBitmap.Width || baselineBitmap.Height != currentBitmap.Height)
        {
            var dimensionArtifacts = TemplateRegressionSupport.SaveVisualFailureArtifacts(
                entry,
                baselineBytes,
                pngBytes,
                null,
                currentBitmap.Width,
                currentBitmap.Height,
                new PixelComparison(0, 0, 0, 0, 0));
            Assert.Fail(
                $"Visual baseline dimensions changed for {failureDetails}: expected {baselineBitmap.Width}x{baselineBitmap.Height}, " +
                $"actual {currentBitmap.Width}x{currentBitmap.Height}. Generated image saved at '{dimensionArtifacts.GeneratedImagePath}'.");
        }

        var comparison = pngBytes.AsSpan().SequenceEqual(baselineBytes)
            ? new PixelComparison(currentBitmap.Width * currentBitmap.Height, 0, 0, 0, 0)
            : TemplateRegressionSupport.ComparePixels(baselineBitmap, currentBitmap);

        if (comparison.DifferingPixelRatio <= TemplateRegressionSupport.MaxDifferingPixelRatio)
            return;

        var diffBytes = TemplateRegressionSupport.CreateDiffPng(baselineBitmap, currentBitmap);
        var artifacts = TemplateRegressionSupport.SaveVisualFailureArtifacts(
            entry,
            baselineBytes,
            pngBytes,
            diffBytes,
            currentBitmap.Width,
            currentBitmap.Height,
            comparison);

        Assert.Fail(string.Create(
            CultureInfo.InvariantCulture,
            $"Visual baseline mismatch for {failureDetails}: " +
            $"{comparison.DifferingPixels}/{comparison.TotalPixels} pixels differ " +
            $"({comparison.DifferingPixelRatio:P3} > {TemplateRegressionSupport.MaxDifferingPixelRatio:P3} allowed), " +
            $"max channel delta {comparison.MaxChannelDelta}, MAE {comparison.MeanAbsoluteError:F4}. " +
            $"Generated image: '{artifacts.GeneratedImagePath}'. Visual diff: '{artifacts.DiffImagePath}'. " +
            $"Baseline: '{artifacts.BaselineImagePath}'. Metadata: '{artifacts.MetadataPath}'."));
    }

    [Fact]
    public void VisualDiffHighlightsChangedPixels()
    {
        using var baseline = new SKBitmap(2, 1, SKColorType.Bgra8888, SKAlphaType.Premul);
        using var current = new SKBitmap(2, 1, SKColorType.Bgra8888, SKAlphaType.Premul);
        baseline.SetPixel(0, 0, new SKColor(255, 255, 255));
        baseline.SetPixel(1, 0, new SKColor(0, 0, 0));
        current.SetPixel(0, 0, new SKColor(255, 255, 255));
        current.SetPixel(1, 0, new SKColor(255, 0, 0));

        var comparison = TemplateRegressionSupport.ComparePixels(baseline, current);
        var diffBytes = TemplateRegressionSupport.CreateDiffPng(baseline, current);
        using var diff = SKBitmap.Decode(diffBytes);

        Assert.Equal(1, comparison.DifferingPixels);
        Assert.Equal(255, comparison.MaxChannelDelta);
        Assert.NotNull(diff);
        Assert.Equal(new SKColor(255, 0, 0), diff.GetPixel(1, 0));
        Assert.NotEqual(new SKColor(255, 0, 0), diff.GetPixel(0, 0));
    }

    private static void UpdateBaseline(
        TemplateCatalogItem template,
        QrRenderOption option,
        byte[] pngBytes,
        int width,
        int height)
    {
        var entry = new VisualBaselineEntry
        {
            TemplateId = template.Code,
            TemplateName = template.Name,
            File = TemplateRegressionSupport.GetBaselineRelativeFile(template.Code, template.Name),
            Width = width,
            Height = height,
            Sha256 = TemplateRegressionSupport.Sha256(pngBytes),
            PayloadCase = TemplateRegressionSupport.BaselinePayloadCase,
            BoxSize = TemplateRegressionSupport.BaselineBoxSize,
            Exporter = TemplateRegressionSupport.ExporterName,
            HasLogo = option.Logo != null,
            BackgroundType = option.Colors.BackgroundType.ToString(),
            GradientOnEyes = option.Eyes.HasGradient,
            Frame = option.Eyes.UpperLeft.Frame,
            Ball = option.Eyes.UpperLeft.Ball,
            Body = option.Body
        };

        var path = TemplateRegressionSupport.SaveBaselineImage(entry, pngBytes);
        Assert.True(File.Exists(path), $"Updated baseline image was not written to '{path}'.");

        var manifest = TemplateRegressionSupport.LoadVisualBaselineManifest(allowMissing: true);
        manifest.PayloadCase = TemplateRegressionSupport.BaselinePayloadCase;
        manifest.Payload = TemplateRegressionSupport.UrlPayload;
        manifest.Ecc = TemplateRegressionSupport.BaselineEcc;
        manifest.BoxSize = TemplateRegressionSupport.BaselineBoxSize;
        manifest.Exporter = TemplateRegressionSupport.ExporterName;
        manifest.Baselines.RemoveAll(candidate => candidate.TemplateId == template.Code);
        manifest.Baselines.Add(entry);
        TemplateRegressionSupport.SaveVisualBaselineManifest(manifest);
    }
}
