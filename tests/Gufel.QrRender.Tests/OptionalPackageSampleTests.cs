using System.Diagnostics;
using System.Text;
using SkiaSharp;
using Xunit;
using ZXing;

namespace Gufel.QrRender.Tests;

[Collection("QrRender")]
public class OptionalPackageSampleTests
{
    private const string Payload = "https://github.com/mahdiit";

    [Fact]
    public void SvgOnlySampleRendersTemplateWithoutConverterDependencies()
    {
        using var directory = new TempDirectory();

        var result = RunSample("Gufel.QrRender.Sample.SvgOnly", directory.Path);

        AssertSuccess(result);
        var svgPath = Path.Combine(directory.Path, "svg-only-template-1.svg");
        Assert.True(File.Exists(svgPath), $"SVG output was not created at '{svgPath}'.");
        Assert.StartsWith("<svg", File.ReadAllText(svgPath));

        var executable = SampleExecutable("Gufel.QrRender.Sample.SvgOnly");
        var depsPath = Path.Combine(
            Path.GetDirectoryName(executable)!,
            "Gufel.QrRender.Sample.SvgOnly.deps.json");
        Assert.True(File.Exists(depsPath), $"Dependency manifest was not found at '{depsPath}'.");
        var deps = File.ReadAllText(depsPath);
        Assert.Contains("QRCoder", deps, StringComparison.OrdinalIgnoreCase);
        foreach (var forbidden in new[] { "SkiaSharp", "Svg.Skia", "Magick", "CliWrap", "HarfBuzz", "ImageMagick" })
            Assert.DoesNotContain(forbidden, deps, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void SkiaSharpSampleExportsDecodablePngAndPdf()
    {
        using var directory = new TempDirectory();

        var result = RunSample("Gufel.QrRender.Sample.SkiaSharp", directory.Path);

        AssertSuccess(result);
        var pngPath = Path.Combine(directory.Path, "skia-template-1.png");
        var pdfPath = Path.Combine(directory.Path, "skia-template-1.pdf");
        Assert.True(File.Exists(pngPath), $"PNG output was not created at '{pngPath}'.");
        Assert.True(File.Exists(pdfPath), $"PDF output was not created at '{pdfPath}'.");
        Assert.Equal(Payload, DecodePng(File.ReadAllBytes(pngPath)));
        Assert.Equal("%PDF", Encoding.ASCII.GetString(File.ReadAllBytes(pdfPath), 0, 4));
    }

    [Fact]
    public void MagickNetSampleExportsAndLoadsRasterLogos()
    {
        using var directory = new TempDirectory();

        var result = RunSample("Gufel.QrRender.Sample.MagickNet", directory.Path);

        AssertSuccess(result);
        var pngPath = Path.Combine(directory.Path, "magick-template-1.png");
        var pdfPath = Path.Combine(directory.Path, "magick-template-1.pdf");
        var logoSvgPath = Path.Combine(directory.Path, "magick-raster-logo.svg");
        Assert.True(File.Exists(pngPath), $"PNG output was not created at '{pngPath}'.");
        Assert.True(File.Exists(pdfPath), $"PDF output was not created at '{pdfPath}'.");
        Assert.True(File.Exists(logoSvgPath), $"Raster logo output was not created at '{logoSvgPath}'.");
        Assert.Equal(Payload, DecodePng(File.ReadAllBytes(pngPath)));
        Assert.Equal("%PDF", Encoding.ASCII.GetString(File.ReadAllBytes(pdfPath), 0, 4));
        Assert.Contains("data:image/png;base64,", File.ReadAllText(logoSvgPath));
    }

    [Fact]
    public void InkscapeSampleExportsWhenInkscapeIsAvailable()
    {
        using var directory = new TempDirectory();

        var result = RunSample("Gufel.QrRender.Sample.Inkscape", directory.Path);

        AssertSuccess(result);
        var svgPath = Path.Combine(directory.Path, "inkscape-template-1.svg");
        Assert.True(File.Exists(svgPath), $"SVG output was not created at '{svgPath}'.");
        var pngPath = Path.Combine(directory.Path, "inkscape-template-1.png");
        var pdfPath = Path.Combine(directory.Path, "inkscape-template-1.pdf");
        if (!File.Exists(pngPath))
        {
            Assert.Contains("Inkscape was not found", result.Output);
            return;
        }

        Assert.True(File.Exists(pdfPath), $"PDF output was not created at '{pdfPath}'.");
        Assert.Equal(Payload, DecodePng(File.ReadAllBytes(pngPath)));
        Assert.Equal("%PDF", Encoding.ASCII.GetString(File.ReadAllBytes(pdfPath), 0, 4));
    }

    private static void AssertSuccess(SampleResult result)
    {
        Assert.True(result.ExitCode == 0,
            $"Sample exited with code {result.ExitCode}.\nSTDOUT: {result.Output}\nSTDERR: {result.Error}");
    }

    private static string DecodePng(byte[] bytes)
    {
        using var bitmap = SKBitmap.Decode(bytes);
        Assert.NotNull(bitmap);
        var pixels = new byte[bitmap.Width * bitmap.Height * 4];
        var offset = 0;
        for (var y = 0; y < bitmap.Height; y++)
        for (var x = 0; x < bitmap.Width; x++)
        {
            var color = bitmap.GetPixel(x, y);
            pixels[offset++] = color.Blue;
            pixels[offset++] = color.Green;
            pixels[offset++] = color.Red;
            pixels[offset++] = color.Alpha;
        }

        var result = new BarcodeReaderGeneric().Decode(pixels, bitmap.Width, bitmap.Height,
            RGBLuminanceSource.BitmapFormat.BGRA32);
        Assert.NotNull(result);
        return result.Text;
    }

    private static SampleResult RunSample(string projectName, params string[] arguments)
    {
        var executable = SampleExecutable(projectName);
        var startInfo = new ProcessStartInfo(executable)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false
        };
        foreach (var argument in arguments)
            startInfo.ArgumentList.Add(argument);

        using var process = Process.Start(startInfo)
            ?? throw new InvalidOperationException($"Could not start sample '{executable}'.");
        var output = process.StandardOutput.ReadToEndAsync();
        var error = process.StandardError.ReadToEndAsync();
        process.WaitForExit();
        return new SampleResult(process.ExitCode, output.GetAwaiter().GetResult(), error.GetAwaiter().GetResult());
    }

    private static string SampleExecutable(string projectName)
    {
        var executableName = projectName + (OperatingSystem.IsWindows() ? ".exe" : "");
        var path = Path.Combine(
            RepositoryPaths.Root,
            "samples",
            projectName,
            "bin",
            RepositoryPaths.Configuration,
            "net10.0",
            executableName);
        Assert.True(File.Exists(path), $"Sample executable was not built at '{path}'.");
        return path;
    }

    private sealed record SampleResult(int ExitCode, string Output, string Error);

    private sealed class TempDirectory : IDisposable
    {
        private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory("qrrender-sample-");

        public string Path => _directory.FullName;

        public void Dispose()
        {
            if (_directory.Exists)
                _directory.Delete(true);
        }
    }
}
