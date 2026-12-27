using Gufel.QrRender.Providers.Export.Magick;
using Xunit;

namespace Gufel.QrRender.Tests;

public class MagickNetExportTests
{
    private const string ValidSvg =
        """<svg xmlns="http://www.w3.org/2000/svg" width="32" height="32" viewBox="0 0 32 32"><rect width="32" height="32" fill="#ff0000"/></svg>""";

    [Theory]
    [InlineData(null)]
    [InlineData(96)]
    public void SvgToPngExportsValidPngWithOptionalDpi(int? dpi)
    {
        using var directory = new TempDirectory();
        var svgPath = Path.Combine(directory.Path, "qr.svg");
        var pngPath = Path.Combine(directory.Path, "qr.png");
        File.WriteAllText(svgPath, ValidSvg);

        MagickNetExport.SvgToPng(svgPath, pngPath, dpi);

        var bytes = File.ReadAllBytes(pngPath);
        Assert.True(bytes.Length > 8);
        Assert.Equal(new byte[] { 0x89, 0x50, 0x4E, 0x47 }, bytes[..4]);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(300)]
    public void SvgToPdfExportsValidPdfWithOptionalDpi(int? dpi)
    {
        using var directory = new TempDirectory();
        var svgPath = Path.Combine(directory.Path, "qr.svg");
        var pdfPath = Path.Combine(directory.Path, "qr.pdf");
        File.WriteAllText(svgPath, ValidSvg);

        MagickNetExport.SvgToPdf(svgPath, pdfPath, dpi);

        var bytes = File.ReadAllBytes(pdfPath);
        Assert.True(bytes.Length > 4);
        Assert.Equal("%PDF", System.Text.Encoding.ASCII.GetString(bytes, 0, 4));
    }

    private sealed class TempDirectory : IDisposable
    {
        private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory("qrrender-magick-");

        public string Path => _directory.FullName;

        public void Dispose()
        {
            if (_directory.Exists)
                _directory.Delete(true);
        }
    }
}
