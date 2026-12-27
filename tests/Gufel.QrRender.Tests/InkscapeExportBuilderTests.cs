using System.Globalization;
using System.Text.Json;
using CliWrap.Builders;
using Gufel.QrRender.Providers.Export.Inkscape;
using Xunit;

namespace Gufel.QrRender.Tests;

[Collection("QrRender")]
public class InkscapeExportBuilderTests
{
    [Theory]
    [InlineData("de-DE")]
    [InlineData("fa-IR")]
    [InlineData("fr-FR")]
    public void FractionalExportArgumentsUseInvariantCulture(string cultureName)
    {
        var originalCulture = CultureInfo.CurrentCulture;
        var originalUiCulture = CultureInfo.CurrentUICulture;
        try
        {
            var builder = new InkscapeExportBuilder("inkscape")
                .InputFile("qr.svg")
                .Margin(1.5f)
                .BackgroundOpacity(0.5f);

            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            CultureInfo.CurrentUICulture = CultureInfo.InvariantCulture;
            var expected = builder.Build();

            var culture = CultureInfo.GetCultureInfo(cultureName);
            CultureInfo.CurrentCulture = culture;
            CultureInfo.CurrentUICulture = culture;
            var actual = builder.Build();

            Assert.Equal(expected, actual);
            Assert.Contains("--export-margin=1.5 ", actual);
            Assert.Contains("--export-background-opacity=0.5 ", actual);
        }
        finally
        {
            CultureInfo.CurrentCulture = originalCulture;
            CultureInfo.CurrentUICulture = originalUiCulture;
        }
    }

    [Theory]
    [InlineData(InkscapePdfVersion.v1_4)]
    [InlineData(InkscapePdfVersion.v1_5)]
    public void BuildIncludesAllConfiguredOptions(InkscapePdfVersion pdfVersion)
    {
        var builder = new InkscapeExportBuilder("inkscape")
            .ExportType([InkscapeExportTypes.png, InkscapeExportTypes.pdf])
            .OutputFile("out.pdf")
            .InputFile("in.svg")
            .Overwrite(false)
            .Dpi(300)
            .Width(640)
            .Height(480)
            .Margin(2.5f)
            .PdfVersion(pdfVersion)
            .Background("#ffffff")
            .BackgroundOpacity(0.75f)
            .PngColorMode(InkscapePngColorMode.RGBA_8);

        var arguments = builder.BuildArguments();

        var expected = pdfVersion == InkscapePdfVersion.v1_4 ? ExpectedV14Arguments : ExpectedV15Arguments;

        Assert.Equal(expected, arguments);
    }

    private static readonly string[] ExpectedV14Arguments =
    [
        "--export-type=png,pdf",
        "--export-filename=out.pdf",
        "--export-dpi=300",
        "--export-width=640",
        "--export-height=480",
        "--export-margin=2.5",
        "--export-pdf-version=1.4",
        "--export-background=#ffffff",
        "--export-background-opacity=0.75",
        "--export-png-color-mode=RGBA_8",
        "in.svg"
    ];

    private static readonly string[] ExpectedV15Arguments =
    [
        "--export-type=png,pdf",
        "--export-filename=out.pdf",
        "--export-dpi=300",
        "--export-width=640",
        "--export-height=480",
        "--export-margin=2.5",
        "--export-pdf-version=1.5",
        "--export-background=#ffffff",
        "--export-background-opacity=0.75",
        "--export-png-color-mode=RGBA_8",
        "in.svg"
    ];

    [Fact]
    public void BuildWithoutInputFileOrOptionsProducesDefaultArguments()
    {
        var builder = new InkscapeExportBuilder("inkscape");

        var arguments = builder.BuildArguments();

        Assert.Collection(arguments,
            argument => Assert.Equal("--export-overwrite", argument),
            argument => Assert.Equal(string.Empty, argument));
        Assert.Equal("--export-overwrite \"\"", builder.Build());
    }

    [Fact]
    public void BuildEscapesOptionValuesWithWhitespaceAndQuotes()
    {
        var builder = new InkscapeExportBuilder("inkscape")
            .ExportType([InkscapeExportTypes.png])
            .InputFile(@"C:\My QR\in.svg")
            .OutputFile("C:\\My QR\\out \"quoted\".png")
            .Background("rgb(1, 2, 3)");

        var command = builder.Build(new Dictionary<string, string>
        {
            { "--export-id", "two words" }
        });

        var expected = new ArgumentsBuilder()
            .Add(EscapedExpectedArguments, escape: true)
            .Build();

        Assert.Equal(expected, command);
    }

    private static readonly string[] EscapedExpectedArguments =
    [
        "--export-type=png",
        "--export-filename=C:\\My QR\\out \"quoted\".png",
        "--export-overwrite",
        "--export-background=rgb(1, 2, 3)",
        "--export-id=two words",
        @"C:\My QR\in.svg"
    ];

    [Fact]
    public async Task ExecutePassesEachOptionAndValueAsSingleArgument()
    {
        using var directory = new TempDirectory();
        var recordPath = Path.Combine(directory.Path, "received-args.json");
        var inputPath = Path.Combine(directory.Path, "input file.svg");
        var outputPath = Path.Combine(directory.Path, "out \"quoted\" file.png");        var recorderPath = RecorderPath();

        var builder = new InkscapeExportBuilder(recorderPath)
            .ExportType([InkscapeExportTypes.png, InkscapeExportTypes.pdf])
            .InputFile(inputPath)
            .OutputFile(outputPath)
            .Background("rgb(1, 2, 3)")
            .Margin(1.5f);

        await builder.Execute(new Dictionary<string, string>
        {
            { "--export-id", "two words" },
            { "--record-output", recordPath }
        });

        var receivedArguments = JsonSerializer.Deserialize<string[]>(File.ReadAllText(recordPath));
        Assert.Equal(new[]
        {
            "--export-type=png,pdf",
            $"--export-filename={outputPath}",
            "--export-overwrite",
            "--export-margin=1.5",
            "--export-background=rgb(1, 2, 3)",
            "--export-id=two words",
            $"--record-output={recordPath}",
            inputPath
        }, receivedArguments);
    }

    private static string RecorderPath()
    {
        var executableName = "Gufel.QrRender.ArgumentRecorder" + (OperatingSystem.IsWindows() ? ".exe" : "");
        var path = Path.Combine(
            RepositoryPaths.Root,
            "tests",
            "Gufel.QrRender.ArgumentRecorder",
            "bin",
            RepositoryPaths.Configuration,
            "net10.0",
            executableName);
        Assert.True(File.Exists(path), $"Argument recorder executable was not built at '{path}'.");
        return path;
    }

    private sealed class TempDirectory : IDisposable
    {
        private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory("qrrender-inkscape-");

        public string Path => _directory.FullName;

        public void Dispose()
        {
            if (_directory.Exists)
                _directory.Delete(true);
        }
    }
}
