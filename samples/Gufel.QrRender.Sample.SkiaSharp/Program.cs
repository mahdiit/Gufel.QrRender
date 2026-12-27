using Gufel.QrRender.Models.Storage;
using Gufel.QrRender.Providers;
using Gufel.QrRender.Providers.Export.Skia;
using Gufel.QrRender.Providers.License;
using Gufel.QrRender.Providers.Storage;
using QRCoder;

LicenseManager.SetLicense(LicenseType.OpenSource);

var outputDirectory = args.Length > 0 ? args[0] : Directory.GetCurrentDirectory();
Directory.CreateDirectory(outputDirectory);

using var qrCodeData = QRCodeGenerator.GenerateQrCode("https://github.com/mahdiit", QRCodeGenerator.ECCLevel.M);
using var renderer = new SvgQrCode(new StaticResourceRepository(new LogoLoader(new StaticLogoRepository())));
renderer.SetQRCodeData(qrCodeData);

var (svg, _) = renderer.GetGraphic(templateId: 1);
var svgPath = Path.Combine(outputDirectory, "skia-template-1.svg");
var pngPath = Path.Combine(outputDirectory, "skia-template-1.png");
var pdfPath = Path.Combine(outputDirectory, "skia-template-1.pdf");
File.WriteAllText(svgPath, svg);

SkiaSharpExport.SvgToPng(svgPath, pngPath);
SkiaSharpExport.SvgToPdf(svgPath, pdfPath);

ValidateSignature(pngPath, [0x89, 0x50, 0x4E, 0x47], "PNG");
ValidateSignature(pdfPath, "%PDF"u8.ToArray(), "PDF");
Console.WriteLine($"SkiaSharp sample exported PNG and PDF to {outputDirectory}");

static void ValidateSignature(string path, byte[] signature, string format)
{
    var bytes = File.ReadAllBytes(path);
    if (bytes.Length < signature.Length || !bytes.AsSpan(0, signature.Length).SequenceEqual(signature))
        throw new InvalidOperationException($"{format} output '{path}' has an invalid signature.");
}
