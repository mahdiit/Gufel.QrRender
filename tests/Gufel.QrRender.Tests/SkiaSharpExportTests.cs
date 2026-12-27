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
    public void SvgToPngStreamExportsWithoutFilePaths()
    {
        using var svg = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(
            """<svg xmlns="http://www.w3.org/2000/svg" width="16" height="16" viewBox="0 0 16 16"><rect width="16" height="16" fill="#ff0000"/></svg>"""));
        using var png = new MemoryStream();

        SkiaSharpExport.SvgToPng(svg, png, "inline.svg");

        png.Position = 0;
        using var bitmap = SKBitmap.Decode(png);
        Assert.NotNull(bitmap);
        Assert.Equal(16, bitmap.Width);
        Assert.Equal(16, bitmap.Height);
        var color = bitmap.GetPixel(8, 8);
        Assert.Equal(255, color.Red);
        Assert.Equal(255, color.Alpha);
    }

    [Theory]
    [MemberData(nameof(InvalidSvgContents))]
    public void SvgToPngStreamRejectsSvgWithoutUsableDimensions(string svgContent)
    {
        using var svg = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(svgContent));
        using var png = new MemoryStream();

        var error = Assert.Throws<InvalidDataException>(
            () => SkiaSharpExport.SvgToPng(svg, png, "inline-invalid.svg"));

        Assert.Contains("inline-invalid.svg", error.Message);
        Assert.Equal(0, png.Length);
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

    [Fact]
    public void SvgToPdfStreamExportsWithoutFilePaths()
    {
        using var svg = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(
            """<svg xmlns="http://www.w3.org/2000/svg" width="16" height="16" viewBox="0 0 16 16"><rect width="16" height="16" fill="#ff0000"/></svg>"""));
        using var pdf = new MemoryStream();

        SkiaSharpExport.SvgToPdf(svg, pdf, "inline.svg");

        var bytes = pdf.ToArray();
        Assert.True(bytes.Length > 4);
        Assert.Equal("%PDF", System.Text.Encoding.ASCII.GetString(bytes, 0, 4));
    }

    [Theory]
    [MemberData(nameof(InvalidSvgContents))]
    public void SvgToPdfStreamRejectsSvgWithoutUsableDimensions(string svgContent)
    {
        using var svg = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(svgContent));
        using var pdf = new MemoryStream();

        var error = Assert.Throws<InvalidDataException>(
            () => SkiaSharpExport.SvgToPdf(svg, pdf));

        Assert.Contains("SVG stream", error.Message);
        Assert.Equal(0, pdf.Length);
    }

    [Theory]
    [InlineData("<svg xmlns='http://www.w3.org/2000/svg' />")]
    [InlineData("<svg xmlns='http://www.w3.org/2000/svg' width='0' height='0' />")]
    public void SvgToPngStreamWithoutSourceNameReportsDefaultStreamName(string svgContent)
    {
        using var svg = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(svgContent));
        using var png = new MemoryStream();

        var error = Assert.Throws<InvalidDataException>(() => SkiaSharpExport.SvgToPng(svg, png));

        Assert.Contains("SVG stream", error.Message);
        Assert.Equal(0, png.Length);
    }

    [Theory]
    [InlineData("<svg xmlns='http://www.w3.org/2000/svg' width='100%' height='100%' viewBox='0 0 16 16'><rect width='16' height='16' fill='#ff0000'/></svg>")]
    [InlineData("<svg xmlns='http://www.w3.org/2000/svg' width='16px' height='16px' viewBox='0 0 16 16'><rect width='16' height='16' fill='#ff0000'/></svg>")]
    public void SvgToPngAcceptsPercentageDimensionsResolvedFromViewBox(string svgContent)
    {
        using var svg = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(svgContent));
        using var png = new MemoryStream();

        SkiaSharpExport.SvgToPng(svg, png);

        Assert.True(png.Length > 0);
        png.Position = 0;
        using var bitmap = SKBitmap.Decode(png);
        Assert.NotNull(bitmap);
        Assert.True(bitmap.Width > 0);
        Assert.True(bitmap.Height > 0);
    }

    [Fact]
    public void SvgToPngRejectsPercentageDimensionsWithoutViewBox()
    {
        using var svg = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(
            "<svg xmlns='http://www.w3.org/2000/svg' width='100%' height='100%'><rect width='16' height='16'/></svg>"));
        using var png = new MemoryStream();

        var error = Assert.Throws<InvalidDataException>(
            () => SkiaSharpExport.SvgToPng(svg, png, "inline-invalid.svg"));

        Assert.Contains("inline-invalid.svg", error.Message);
        Assert.Equal(0, png.Length);
    }

    [Theory]
    [InlineData("<svg xmlns='http://www.w3.org/2000/svg' width='-16' height='16'><rect width='16' height='16'/></svg>")]
    [InlineData("<svg xmlns='http://www.w3.org/2000/svg' width='16' height='-16'><rect width='16' height='16'/></svg>")]
    [InlineData("<svg xmlns='http://www.w3.org/2000/svg' width='1e39' height='16'><rect width='16' height='16'/></svg>")]
    public void SvgToPngRejectsNegativeOrNonFiniteDimensions(string svgContent)
    {
        using var svg = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(svgContent));
        using var png = new MemoryStream();

        var error = Assert.Throws<InvalidDataException>(
            () => SkiaSharpExport.SvgToPng(svg, png, "inline-invalid.svg"));

        Assert.Contains("inline-invalid.svg", error.Message);
        Assert.Equal(0, png.Length);
    }

    [Fact]
    public void SvgToPngStreamRejectsDimensionsAboveSupportedRange()
    {
        using var svg = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(
            "<svg xmlns='http://www.w3.org/2000/svg' width='3000000000' height='16'><rect width='16' height='16'/></svg>"));
        using var png = new MemoryStream();

        var error = Assert.Throws<InvalidDataException>(
            () => SkiaSharpExport.SvgToPng(svg, png, "huge.svg"));

        Assert.Contains("huge.svg", error.Message);
        Assert.Equal(0, png.Length);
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
