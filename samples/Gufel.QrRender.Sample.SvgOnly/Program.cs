using Gufel.QrRender.Models.Storage;
using Gufel.QrRender.Providers;
using Gufel.QrRender.Providers.License;
using Gufel.QrRender.Providers.Storage;
using QRCoder;

LicenseManager.SetLicense(LicenseType.OpenSource);

var outputDirectory = args.Length > 0 ? args[0] : Directory.GetCurrentDirectory();
Directory.CreateDirectory(outputDirectory);

using var qrCodeData = QRCodeGenerator.GenerateQrCode("https://github.com/mahdiit", QRCodeGenerator.ECCLevel.M);
using var renderer = new SvgQrCode(new StaticResourceRepository(new LogoLoader(new StaticLogoRepository())));
renderer.SetQRCodeData(qrCodeData);

var (svg, boxSize) = renderer.GetGraphic(templateId: 1);
if (!svg.StartsWith("<svg", StringComparison.Ordinal))
    throw new InvalidOperationException("Rendered SVG output is empty or invalid.");

var svgPath = Path.Combine(outputDirectory, "svg-only-template-1.svg");
File.WriteAllText(svgPath, svg);
Console.WriteLine($"SVG-only sample rendered template 1 ({boxSize}px) to {svgPath}");
