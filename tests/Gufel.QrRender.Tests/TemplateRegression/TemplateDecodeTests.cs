using System.Globalization;
using Xunit;

namespace Gufel.QrRender.Tests.TemplateRegression;

[Collection("QrRender")]
[Trait(TemplateRegressionSupport.TraitCategoryName, TemplateRegressionSupport.TraitCategoryValue)]
public class TemplateDecodeTests
{
    private static readonly int[] ExpectedBoxSizes = [200, 560];

    public static IEnumerable<object[]> DecodeCases
        => TemplateRegressionSupport.GetDecodeCases()
            .Select(testCase => new object[] { testCase.TemplateId, testCase.PayloadCase, testCase.BoxSize });

    [Fact]
    public void DecodeMatrixDiscoversEveryCatalogTemplateAndCoversRequiredCases()
    {
        var repository = TemplateRegressionSupport.CreateRepository();
        var cases = TemplateRegressionSupport.GetDecodeCases();

        Assert.Equal(29, repository.Templates.Count);
        Assert.Equal(3, TemplateRegressionSupport.PayloadCases.Count);
        Assert.Equal(ExpectedBoxSizes, TemplateRegressionSupport.BoxSizes);
        Assert.Equal(
            repository.Templates.Select(template => template.Code).OrderBy(code => code),
            cases.Select(testCase => testCase.TemplateId).Distinct().OrderBy(code => code));
        Assert.Equal(174, cases.Count);
        Assert.Equal(repository.Templates.Count * 3 * 2, cases.Count);
    }

    [Theory]
    [MemberData(nameof(DecodeCases))]
    public void TemplateDecodesPayloadAtRequestedSize(int templateId, string payloadCase, int boxSize)
    {
        var repository = TemplateRegressionSupport.CreateRepository();
        var testCase = TemplateRegressionSupport.GetDecodeCases().Single(candidate =>
            candidate.TemplateId == templateId
            && candidate.PayloadCase == payloadCase
            && candidate.BoxSize == boxSize);
        var payloadCaseInfo = TemplateRegressionSupport.GetPayloadCase(payloadCase);

        var (svg, returnedBoxSize, _) = TemplateRegressionSupport.RenderTemplate(
            repository, templateId, testCase.Payload, boxSize);
        Assert.Equal(boxSize, returnedBoxSize);

        var pngBytes = TemplateRegressionSupport.ExportPng(
            svg,
            string.Create(CultureInfo.InvariantCulture, $"template-{templateId}-{payloadCase}-{boxSize}.svg"));
        var (decodedText, width, height) = TemplateRegressionSupport.DecodePng(pngBytes);

        var knownFailure = TemplateRegressionSupport.FindKnownDecodeFailure(
            templateId,
            payloadCase,
            boxSize,
            TemplateRegressionSupport.ExporterName);
        var failureDetails = string.Create(
            CultureInfo.InvariantCulture,
            $"template ID {templateId} ({testCase.TemplateName}), payload case '{payloadCaseInfo.DisplayName}' ({payloadCase}), boxSize {boxSize}px, image {width}x{height}, exporter {TemplateRegressionSupport.ExporterName}");

        if (string.Equals(decodedText, testCase.Payload, StringComparison.Ordinal))
        {
            if (knownFailure != null)
            {
                var metadataPath = TemplateRegressionSupport.SaveDecodeFailureArtifacts(
                    testCase,
                    svg,
                    pngBytes,
                    width,
                    height,
                    decodedText,
                    "Known decode failure now passes; remove it from known-decode-failures.json.");
                Assert.Fail(
                    $"Known decode failure now passes and must be removed from known-decode-failures.json: {failureDetails}. " +
                    $"Artifacts were saved under '{Path.GetDirectoryName(metadataPath)}'.");
            }

            return;
        }

        if (knownFailure != null
            && string.Equals(decodedText, knownFailure.DecodedText, StringComparison.Ordinal))
        {
            Assert.Skip(
                $"Known existing decode failure: {failureDetails}; decoded " +
                $"{(decodedText is null ? "nothing" : $"'{decodedText}'")}. " +
                $"Tracked in known-decode-failures.json: {knownFailure.Reason}");
            return;
        }

        var reason = knownFailure == null
            ? "Unexpected decode failure."
            : $"Known failure entry expected decoded text {FormatText(knownFailure.DecodedText)} but observed {FormatText(decodedText)}.";
        var artifactMetadataPath = TemplateRegressionSupport.SaveDecodeFailureArtifacts(
            testCase,
            svg,
            pngBytes,
            width,
            height,
            decodedText,
            reason);

        Assert.Fail(
            $"Template decode failed: {failureDetails}; expected payload '{testCase.Payload}' but decoded {FormatText(decodedText)}. " +
            $"{reason} Generated image, SVG, and metadata saved under '{Path.GetDirectoryName(artifactMetadataPath)}'.");
    }

    [Fact]
    public void KnownDecodeFailuresReferenceExistingDecodeCases()
    {
        var knownFailures = TemplateRegressionSupport.ReadKnownDecodeFailureFile();
        var cases = TemplateRegressionSupport.GetDecodeCases();

        Assert.Equal(1, knownFailures.Version);
        Assert.All(knownFailures.Failures, failure =>
        {
            Assert.Equal(TemplateRegressionSupport.ExporterName, failure.Exporter);
            Assert.False(string.IsNullOrWhiteSpace(failure.Reason));
            Assert.Contains(cases, testCase =>
                testCase.TemplateId == failure.TemplateId
                && testCase.PayloadCase == failure.PayloadCase
                && testCase.BoxSize == failure.BoxSize);
        });
    }

    private static string FormatText(string? value)
        => value is null ? "<null>" : $"'{value}'";
}
