namespace Gufel.QrRender.Providers.Storage;

public class StaticLogoRepository : ILogoRepository
{
    public (byte[] Content, bool IsSvg) Load(string name)
    {
        var content = (byte[])Properties.Resources.ResourceManager.GetObject(name.Replace(".", ""))!;
        return (content, true);
    }

    internal static bool TryGetEmbeddedContent(string name, out byte[] content)
    {
        if (Properties.Resources.ResourceManager.GetObject(name.Replace(".", "")) is byte[] bytes)
        {
            content = bytes;
            return true;
        }

        content = [];
        return false;
    }
}