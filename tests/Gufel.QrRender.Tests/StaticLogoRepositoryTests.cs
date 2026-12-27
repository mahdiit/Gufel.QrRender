using System.Text;
using Gufel.QrRender.Providers.Storage;
using Xunit;

namespace Gufel.QrRender.Tests;

public class StaticLogoRepositoryTests
{
    [Fact]
    public void LoadReturnsSvgContentForEmbeddedLogo()
    {
        var repository = new StaticLogoRepository();

        var (content, isSvg) = repository.Load("youtube.svg");

        Assert.True(isSvg);
        Assert.NotEmpty(content);
        Assert.Contains("<svg", Encoding.UTF8.GetString(content), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void LoadUnknownLogoThrowsLookupExceptionWithRequestedName()
    {
        var repository = new StaticLogoRepository();

        var error = Assert.Throws<KeyNotFoundException>(() => repository.Load("absent.svg"));

        Assert.Contains("absent.svg", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void LoaderSurfacesLookupExceptionForMissingEmbeddedLogo()
    {
        var loader = new LogoLoader(new StaticLogoRepository());

        var error = Assert.Throws<KeyNotFoundException>(() => loader.Load("absent.svg"));

        Assert.Contains("absent.svg", error.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Template")]
    [InlineData("facebook.png")]
    public void UnsupportedResourceIsNotClassifiedAsSvg(string name)
    {
        var repository = new StaticLogoRepository();

        var error = Assert.Throws<KeyNotFoundException>(() => repository.Load(name));

        Assert.Contains(name, error.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(".svg")]
    [InlineData("/logos/")]
    public void EmptyOrIncompleteLogoNameIsRejected(string name)
    {
        var repository = new StaticLogoRepository();

        Assert.Throws<KeyNotFoundException>(() => repository.Load(name));
        Assert.False(StaticLogoRepository.TryGetEmbeddedContent(name, out var content));
        Assert.Empty(content);
    }
}
