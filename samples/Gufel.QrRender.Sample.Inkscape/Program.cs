using Gufel.QrRender.Models.Storage;
using Gufel.QrRender.Providers;
using Gufel.QrRender.Providers.Export.Inkscape;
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
var svgPath = Path.Combine(outputDirectory, "inkscape-template-1.svg");
File.WriteAllText(svgPath, svg);

var inkscapePath = FindInkscape(args.Length > 1 ? args[1] : null);
if (inkscapePath == null)
{
    var probe = new InkscapeExportBuilder("inkscape")
        .ExportType([InkscapeExportTypes.png])
        .InputFile(svgPath)
        .OutputFile(Path.Combine(outputDirectory, "inkscape-template-1.png"));
    Console.WriteLine($"Inkscape was not found; argument build verified: {probe.Build()}");
    return;
}

var pngPath = Path.Combine(outputDirectory, "inkscape-template-1.png");
var pdfPath = Path.Combine(outputDirectory, "inkscape-template-1.pdf");
await ConvertAsync(inkscapePath, svgPath, pngPath, InkscapeExportTypes.png);
await ConvertAsync(inkscapePath, svgPath, pdfPath, InkscapeExportTypes.pdf);

ValidateSignature(pngPath, [0x89, 0x50, 0x4E, 0x47], "PNG");
ValidateSignature(pdfPath, "%PDF"u8.ToArray(), "PDF");
Console.WriteLine($"Inkscape sample exported PNG and PDF to {outputDirectory}");

static async Task ConvertAsync(string inkscapePath, string svgPath, string outputPath, InkscapeExportTypes exportType)
{
    var builder = new InkscapeExportBuilder(inkscapePath)
        .ExportType([exportType])
        .InputFile(svgPath)
        .OutputFile(outputPath);
    var result = await builder.Execute();
    if (result.ExitCode != 0)
        throw new InvalidOperationException($"Inkscape exited with code {result.ExitCode}.");
}

static string? FindInkscape(string? explicitPath)
{
    if (!string.IsNullOrWhiteSpace(explicitPath) && File.Exists(explicitPath))
        return explicitPath;

    var configured = Environment.GetEnvironmentVariable("INKSCAPE_PATH");
    if (!string.IsNullOrWhiteSpace(configured) && File.Exists(configured))
        return configured;

    const string windowsPath = @"C:\Program Files\Inkscape\bin\inkscape.exe";
    if (File.Exists(windowsPath))
        return windowsPath;

    var path = Environment.GetEnvironmentVariable("PATH");
    if (string.IsNullOrWhiteSpace(path))
        return null;

    foreach (var directory in path.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
    {
        var candidate = Path.Combine(directory, OperatingSystem.IsWindows() ? "inkscape.exe" : "inkscape");
        if (File.Exists(candidate))
            return candidate;
    }

    return null;
}

static void ValidateSignature(string path, byte[] signature, string format)
{
    var bytes = File.ReadAllBytes(path);
    if (bytes.Length < signature.Length || !bytes.AsSpan(0, signature.Length).SequenceEqual(signature))
        throw new InvalidOperationException($"{format} output '{path}' has an invalid signature.");
}
