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
            .Add(new[]
            {
                "--export-type=png",
                "--export-filename=C:\\My QR\\out \"quoted\".png",
                "--export-overwrite",
                "--export-background=rgb(1, 2, 3)",
                "--export-id=two words",
                @"C:\My QR\in.svg"
            }, escape: true)
            .Build();

        Assert.Equal(expected, command);
    }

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
