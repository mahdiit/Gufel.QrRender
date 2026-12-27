using System.Globalization;

namespace Gufel.QrRender.Providers.Storage;

public class StaticLogoRepository : ILogoRepository
{
    public (byte[] Content, bool IsSvg) Load(string name)
    {
        if (!TryGetEmbeddedContent(name, out var content))
            throw new KeyNotFoundException($"Logo '{name}' was not found in the embedded resources.");

        return (content, true);
    }

    internal static bool TryGetEmbeddedContent(string name, out byte[] content)
    {
        if (TryGetEmbeddedResourceName(name, out var resourceName)
            && Properties.Resources.ResourceManager.GetObject(resourceName, CultureInfo.InvariantCulture) is byte[] bytes)
        {
            content = bytes;
            return true;
        }

        content = [];
        return false;
    }

    private static bool TryGetEmbeddedResourceName(string? name, out string resourceName)
    {
        resourceName = string.Empty;
        if (string.IsNullOrWhiteSpace(name))
            return false;

        var fileName = Path.GetFileName(name);
        var extension = Path.GetExtension(fileName);
        if (extension.Length > 0 && !extension.Equals(".svg", StringComparison.OrdinalIgnoreCase))
            return false;

        var stem = (extension.Length == 0 ? fileName : fileName[..^extension.Length]).Replace(".", "");
        if (stem.Length == 0)
            return false;

        resourceName = stem + "svg";
        return true;
    }
}
