using Gufel.QrRender.Models;
using Gufel.QrRender.Models.Storage;
using System.Collections.Concurrent;

namespace Gufel.QrRender.Providers.Storage;

public sealed class LogoLoader(ILogoRepository logoRepository, IRasterLogoLoader? rasterLogoLoader = null) : ILogoLoader
{
    private readonly ConcurrentDictionary<string, QrLogo> _embeddedLogoCache = new(StringComparer.Ordinal);

    public QrLogo? Load(string name)
    {
        if (_embeddedLogoCache.TryGetValue(name, out var cached))
            return cached;

        var data = logoRepository.Load(name);
        var logo = LogoParser.Parse(data.Content, data.IsSvg, rasterLogoLoader, name);

        if (StaticLogoRepository.TryGetEmbeddedContent(name, out var embedded)
            && embedded.AsSpan().SequenceEqual(data.Content))
            return _embeddedLogoCache.GetOrAdd(name, logo);

        return logo;
    }
}
