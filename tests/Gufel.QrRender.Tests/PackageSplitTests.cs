using System.IO.Compression;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Xunit;

namespace Gufel.QrRender.Tests;

public class PackageSplitTests
{
    private static readonly string[] CorePackageDependencies =
        ["Gufel.EcdKey", "Gufel.QrRender.Models", "QRCoder"];

    [Fact]
    public void CorePackageDependenciesContainOnlySvgRenderingRequirements()
    {
        var dependencies = ReadDependencyIds(PackagePath("Gufel.QrRender.Providers", "Gufel.QrRender"));

        Assert.Equal(
            CorePackageDependencies,
            dependencies.OrderBy(id => id, StringComparer.Ordinal));
        Assert.DoesNotContain(dependencies, id =>
            id.Contains("Skia", StringComparison.OrdinalIgnoreCase)
            || id.Contains("Magick", StringComparison.OrdinalIgnoreCase)
            || id.Contains("Svg.Skia", StringComparison.OrdinalIgnoreCase)
            || id.Contains("CliWrap", StringComparison.OrdinalIgnoreCase)
            || id.Contains("NativeAssets", StringComparison.OrdinalIgnoreCase));
    }

    [Theory]
    [InlineData("Gufel.QrRender.SkiaSharp", "Gufel.QrRender.SkiaSharp", "SkiaSharp,Svg.Skia")]
    [InlineData("Gufel.QrRender.MagickNet", "Gufel.QrRender.MagickNet", "Magick.NET-Q8-AnyCPU")]
    [InlineData("Gufel.QrRender.Inkscape", "Gufel.QrRender.Inkscape", "CliWrap")]
    public void OptionalConverterPackageDependsOnCoreAndItsConverter(string projectDirectory, string packageId, string converterIds)
    {
        var dependencies = ReadDependencyIds(PackagePath(projectDirectory, packageId));

        Assert.Contains("Gufel.QrRender", dependencies);
        foreach (var converterId in converterIds.Split(','))
            Assert.Contains(converterId, dependencies);
    }

    private static string[] ReadDependencyIds(string nupkgPath)
    {
        using var archive = ZipFile.OpenRead(nupkgPath);
        var nuspec = archive.Entries.Single(entry =>
            entry.FullName.EndsWith(".nuspec", StringComparison.OrdinalIgnoreCase));
        using var stream = nuspec.Open();
        var document = XDocument.Load(stream);
        return document.Descendants()
            .Where(element => element.Name.LocalName == "dependency")
            .Select(element => (string)element.Attribute("id")!)
            .ToArray();
    }

    private static string PackagePath(string projectDirectory, string packageId)
    {
        var version = PackageVersion();
        var path = Path.Combine(
            RepositoryPaths.Root,
            projectDirectory,
            "bin",
            RepositoryPaths.Configuration,
            $"{packageId}.{version}.nupkg");
        Assert.True(File.Exists(path), $"Package was not produced at '{path}'.");
        return path;
    }

    private static string PackageVersion()
    {
        var props = File.ReadAllText(Path.Combine(RepositoryPaths.Root, "Directory.Build.props"));
        var match = Regex.Match(props, @"<Version>([^<]+)</Version>");
        Assert.True(match.Success, "Directory.Build.props must declare a package version.");
        return match.Groups[1].Value;
    }
}
