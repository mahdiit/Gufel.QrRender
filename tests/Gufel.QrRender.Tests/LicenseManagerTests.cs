using System.Globalization;
using System.Text;
using Gufel.EcdKey;
using Gufel.QrRender.Providers.License;
using Xunit;

namespace Gufel.QrRender.Tests;

[Collection("QrRender")]
public class LicenseManagerTests : IDisposable
{
    private static readonly DateTimeOffset Now = new(2026, 12, 26, 12, 0, 0, TimeSpan.Zero);
    private readonly EcdSignKey _signingKey = EcdSignKey.Create();
    private readonly FakeTimeProvider _clock = new(Now);

    public LicenseManagerTests()
    {
        LicenseManager.Reset();
        LicenseManager.Clock = _clock;
    }

    public void Dispose()
    {
        LicenseManager.Reset();
        _signingKey.Dispose();
        GC.SuppressFinalize(this);
    }

    [Fact]
    public void CommercialLicenseValidAtActivationIsAccepted()
    {
        var license = CreateLicense(_signingKey, Now.AddDays(30));

        LicenseManager.SetLicense(LicenseType.Commercial, license, _signingKey);

        Assert.Same(_clock, LicenseManager.Clock);
        LicenseManager.Validate();
    }

    [Fact]
    public void CommercialLicenseJustBeforeExpiryRemainsValid()
    {
        var expiresAt = Now.AddMinutes(1);
        var license = CreateLicense(_signingKey, expiresAt);
        LicenseManager.SetLicense(LicenseType.Commercial, license, _signingKey);

        _clock.Now = expiresAt.AddMilliseconds(-1);

        LicenseManager.Validate();
    }

    [Fact]
    public void CommercialLicenseExpiredAtActivationIsRejected()
    {
        var license = CreateLicense(_signingKey, Now.AddMinutes(-1));

        Assert.Throws<InvalidLicenseException>(() =>
            LicenseManager.SetLicense(LicenseType.Commercial, license, _signingKey));
        Assert.Throws<InvalidLicenseException>(LicenseManager.Validate);
    }

    [Fact]
    public void CommercialLicenseJustExpiredAtActivationIsRejected()
    {
        var license = CreateLicense(_signingKey, Now.AddMilliseconds(-1));

        Assert.Throws<InvalidLicenseException>(() =>
            LicenseManager.SetLicense(LicenseType.Commercial, license, _signingKey));
        Assert.Throws<InvalidLicenseException>(LicenseManager.Validate);
    }

    [Fact]
    public void CommercialLicenseExpiresAfterActivation()
    {
        var expiresAt = Now.AddMinutes(10);
        var license = CreateLicense(_signingKey, expiresAt);
        LicenseManager.SetLicense(LicenseType.Commercial, license, _signingKey);
        LicenseManager.Validate();

        _clock.Now = expiresAt.AddMilliseconds(1);

        Assert.Throws<InvalidLicenseException>(LicenseManager.Validate);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not-a-license")]
    [InlineData("abc.def.ghi")]
    [InlineData("%%%.%%%")]
    public void CommercialLicenseMalformedIsRejected(string? license)
    {
        Assert.Throws<InvalidLicenseException>(() =>
            LicenseManager.SetLicense(LicenseType.Commercial, license, _signingKey));
        Assert.Throws<InvalidLicenseException>(LicenseManager.Validate);
    }

    [Fact]
    public void CommercialLicenseSignedByAnotherKeyIsRejected()
    {
        using var otherKey = EcdSignKey.Create();
        var license = CreateLicense(otherKey, Now.AddDays(1));

        Assert.Throws<InvalidLicenseException>(() =>
            LicenseManager.SetLicense(LicenseType.Commercial, license, _signingKey));
        Assert.Throws<InvalidLicenseException>(LicenseManager.Validate);
    }

    [Fact]
    public void NoLicenseIsRejected()
    {
        Assert.Throws<InvalidLicenseException>(LicenseManager.Validate);
    }

    [Theory]
    [InlineData(new byte[0])]
    [InlineData(new byte[] { 1 })]
    [InlineData(new byte[] { 1, 2, 3, 4 })]
    public void CommercialLicenseWithUnusableSignatureIsRejected(byte[] signature)
    {
        var content = Encoding.UTF8.GetBytes(Now.AddDays(1).ToUnixTimeMilliseconds().ToString(CultureInfo.InvariantCulture));
        var license = EcdTools.ToUrlSafeBase64(content) + "." + EcdTools.ToUrlSafeBase64(signature);

        Assert.Throws<InvalidLicenseException>(() =>
            LicenseManager.SetLicense(LicenseType.Commercial, license, _signingKey));
        Assert.Throws<InvalidLicenseException>(LicenseManager.Validate);
    }

    [Fact]
    public void CommercialLicenseTamperedExpiryIsRejected()
    {
        var license = CreateLicense(_signingKey, Now.AddDays(1));
        var signature = license.Split('.')[1];
        var tamperedContent = EcdTools.ToUrlSafeBase64(Encoding.UTF8.GetBytes(
            Now.AddYears(10).ToUnixTimeMilliseconds().ToString(CultureInfo.InvariantCulture)));

        Assert.Throws<InvalidLicenseException>(() =>
            LicenseManager.SetLicense(LicenseType.Commercial, $"{tamperedContent}.{signature}", _signingKey));
        Assert.Throws<InvalidLicenseException>(LicenseManager.Validate);
    }

    [Theory]
    [InlineData("not-a-number")]
    [InlineData("99999999999999999999999999")]
    [InlineData("999999999999999999")]
    public void CommercialLicenseSignedMalformedPayloadIsRejected(string content)
    {
        var license = SignContent(_signingKey, content);

        Assert.Throws<InvalidLicenseException>(() =>
            LicenseManager.SetLicense(LicenseType.Commercial, license, _signingKey));
        Assert.Throws<InvalidLicenseException>(LicenseManager.Validate);
    }

    [Fact]
    public void CommercialLicenseUnknownLicenseTypeIsRejected()
    {
        var license = CreateLicense(_signingKey, Now.AddDays(1));

        Assert.Throws<InvalidLicenseException>(() =>
            LicenseManager.SetLicense((LicenseType)999, license, _signingKey));
        Assert.Throws<InvalidLicenseException>(LicenseManager.Validate);
    }

    [Fact]
    public void FailedCommercialActivationAfterValidCommercialLicenseKeepsPreviousLicense()
    {
        var activeExpiry = Now.AddDays(1);
        var activeLicense = CreateLicense(_signingKey, activeExpiry);
        LicenseManager.SetLicense(LicenseType.Commercial, activeLicense, _signingKey);

        var expiredLicense = CreateLicense(_signingKey, Now.AddMinutes(-1));
        Assert.Throws<InvalidLicenseException>(() =>
            LicenseManager.SetLicense(LicenseType.Commercial, expiredLicense, _signingKey));

        LicenseManager.Validate();
        _clock.Now = activeExpiry.AddMilliseconds(1);
        Assert.Throws<InvalidLicenseException>(LicenseManager.Validate);
    }

    [Fact]
    public void OpenSourceLicenseStaysValidAfterCommercialExpiry()
    {
        LicenseManager.SetLicense(LicenseType.OpenSource);

        _clock.Now = Now.AddYears(100);

        LicenseManager.Validate();
    }

    [Fact]
    public void FailedCommercialActivationAfterOpenSourceLicenseKeepsOpenSourceState()
    {
        LicenseManager.SetLicense(LicenseType.OpenSource);
        var expiredLicense = CreateLicense(_signingKey, Now.AddMinutes(-1));

        Assert.Throws<InvalidLicenseException>(() =>
            LicenseManager.SetLicense(LicenseType.Commercial, expiredLicense, _signingKey));

        LicenseManager.Validate();
    }

    private static string CreateLicense(EcdSignKey key, DateTimeOffset expiresAt)
    {
        return SignContent(key, expiresAt.ToUnixTimeMilliseconds().ToString(CultureInfo.InvariantCulture));
    }

    private static string SignContent(EcdSignKey key, string content)
    {
        var contentBytes = Encoding.UTF8.GetBytes(content);
        var signature = EcdSignKey.SignData(contentBytes, key).ToArray();
        return EcdTools.ToUrlSafeBase64(contentBytes) + "." + EcdTools.ToUrlSafeBase64(signature);
    }

    private sealed class FakeTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = now;

        public override DateTimeOffset GetUtcNow() => Now;
    }
}
