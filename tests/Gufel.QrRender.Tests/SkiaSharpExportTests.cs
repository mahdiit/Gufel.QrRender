using Gufel.QrRender.Providers.Export.Skia;
using SkiaSharp;
using Xunit;

namespace Gufel.QrRender.Tests;

public class SkiaSharpExportTests
{
    public static TheoryData<string> InvalidSvgContents => new()
    {
        """<svg xmlns="http://www.w3.org/2000/svg"/>""",
        """<svg xmlns="http://www.w3.org/2000/svg" width="0" height="0"></svg>""",
        """<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 0 0"></svg>"""
    };

    [Theory]
    [MemberData(nameof(InvalidSvgContents))]
    public void SvgToPngRejectsSvgWithoutUsableDimensions(string svgContent)
    {
        using var directory = new TempDirectory();
        var svgPath = Path.Combine(directory.Path, "invalid.svg");
        var pngPath = Path.Combine(directory.Path, "invalid.png");
        File.WriteAllText(svgPath, svgContent);

        var error = Assert.Throws<InvalidDataException>(() => SkiaSharpExport.SvgToPng(svgPath, pngPath));

        Assert.Contains(svgPath, error.Message);
        Assert.False(File.Exists(pngPath));
    }

    [Theory]
    [MemberData(nameof(InvalidSvgContents))]
    public void SvgToPdfRejectsSvgWithoutUsableDimensions(string svgContent)
    {
        using var directory = new TempDirectory();
        var svgPath = Path.Combine(directory.Path, "invalid.svg");
        var pdfPath = Path.Combine(directory.Path, "invalid.pdf");
        File.WriteAllText(svgPath, svgContent);

        var error = Assert.Throws<InvalidDataException>(() => SkiaSharpExport.SvgToPdf(svgPath, pdfPath));

        Assert.Contains(svgPath, error.Message);
        Assert.False(File.Exists(pdfPath));
    }

    [Fact]
    public void SvgToPngExportsValidSvg()
    {
        using var directory = new TempDirectory();
        var svgPath = Path.Combine(directory.Path, "valid.svg");
        var pngPath = Path.Combine(directory.Path, "valid.png");
        File.WriteAllText(svgPath,
            """<svg xmlns="http://www.w3.org/2000/svg" width="16" height="16" viewBox="0 0 16 16"><rect width="16" height="16" fill="#ff0000"/></svg>""");

        SkiaSharpExport.SvgToPng(svgPath, pngPath);

        using var bitmap = SKBitmap.Decode(pngPath);
        Assert.NotNull(bitmap);
        Assert.Equal(16, bitmap.Width);
        Assert.Equal(16, bitmap.Height);
        var color = bitmap.GetPixel(8, 8);
        Assert.Equal(255, color.Red);
        Assert.Equal(255, color.Alpha);
    }

    [Fact]
    public void SvgToPdfExportsValidSvg()
    {
        using var directory = new TempDirectory();
        var svgPath = Path.Combine(directory.Path, "valid.svg");
        var pdfPath = Path.Combine(directory.Path, "valid.pdf");
        File.WriteAllText(svgPath,
            """<svg xmlns="http://www.w3.org/2000/svg" width="16" height="16" viewBox="0 0 16 16"><rect width="16" height="16" fill="#ff0000"/></svg>""");

        SkiaSharpExport.SvgToPdf(svgPath, pdfPath);

        var bytes = File.ReadAllBytes(pdfPath);
        Assert.True(bytes.Length > 4);
        Assert.Equal("%PDF", System.Text.Encoding.ASCII.GetString(bytes, 0, 4));
    }

    private sealed class TempDirectory : IDisposable
    {
        private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory("qrrender-skia-");

        public string Path => _directory.FullName;

        public void Dispose()
        {
            if (_directory.Exists)
                _directory.Delete(true);
        }
    }
}
