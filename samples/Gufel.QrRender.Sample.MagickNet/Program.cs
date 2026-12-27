using Gufel.QrRender.Models;
using Gufel.QrRender.Models.Storage;
using Gufel.QrRender.Providers;
using Gufel.QrRender.Providers.Export.Magick;
using Gufel.QrRender.Providers.License;
using Gufel.QrRender.Providers.Storage;
using ImageMagick;
using QRCoder;

LicenseManager.SetLicense(LicenseType.OpenSource);

var outputDirectory = args.Length > 0 ? args[0] : Directory.GetCurrentDirectory();
Directory.CreateDirectory(outputDirectory);

using var qrCodeData = QRCodeGenerator.GenerateQrCode("https://github.com/mahdiit", QRCodeGenerator.ECCLevel.M);
var logoLoader = new LogoLoader(new StaticLogoRepository(), new MagickRasterLogoLoader());
using var renderer = new SvgQrCode(new StaticResourceRepository(logoLoader));
renderer.SetQRCodeData(qrCodeData);

var (svg, _) = renderer.GetGraphic(templateId: 1);
var svgPath = Path.Combine(outputDirectory, "magick-template-1.svg");
var pngPath = Path.Combine(outputDirectory, "magick-template-1.png");
var pdfPath = Path.Combine(outputDirectory, "magick-template-1.pdf");
File.WriteAllText(svgPath, svg);

MagickNetExport.SvgToPng(svgPath, pngPath);
MagickNetExport.SvgToPdf(svgPath, pdfPath);
ValidateSignature(pngPath, [0x89, 0x50, 0x4E, 0x47], "PNG");
ValidateSignature(pdfPath, "%PDF"u8.ToArray(), "PDF");

using var image = new MagickImage(MagickColors.Red, 16, 16);
var rasterLoader = new LogoLoader(
    new RasterBytesRepository(image.ToByteArray(MagickFormat.Png)),
    new MagickRasterLogoLoader());
var logo = rasterLoader.Load("raster.png")
    ?? throw new InvalidOperationException("Raster logo loader returned no logo.");
if (logo.IsSvg || logo.LogoSize.Width != 16 || logo.LogoSize.Height != 16)
    throw new InvalidOperationException("Raster logo was not loaded correctly.");

var option = new QrRenderOption(256) { Logo = logo };
var (logoedSvg, _) = renderer.GetGraphic(option);
if (!logoedSvg.Contains("data:image/png;base64,", StringComparison.Ordinal))
    throw new InvalidOperationException("Raster logo was not embedded in the rendered SVG.");

var logoedSvgPath = Path.Combine(outputDirectory, "magick-raster-logo.svg");
File.WriteAllText(logoedSvgPath, logoedSvg);
Console.WriteLine($"Magick.NET sample exported PNG and PDF and loaded a raster logo into {outputDirectory}");

static void ValidateSignature(string path, byte[] signature, string format)
{
    var bytes = File.ReadAllBytes(path);
    if (bytes.Length < signature.Length || !bytes.AsSpan(0, signature.Length).SequenceEqual(signature))
        throw new InvalidOperationException($"{format} output '{path}' has an invalid signature.");
}

sealed class RasterBytesRepository(byte[] content) : ILogoRepository
{
    public (byte[] Content, bool IsSvg) Load(string name) => (content, false);
}
