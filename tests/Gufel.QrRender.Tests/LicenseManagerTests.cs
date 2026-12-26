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
    }

    [Fact]
    public void CommercialLicense_ValidAtActivation_IsAccepted()
    {
        var license = CreateLicense(_signingKey, Now.AddDays(30));

        LicenseManager.SetLicense(LicenseType.Commercial, license, _signingKey);

        LicenseManager.Validate();
    }

    [Fact]
    public void CommercialLicense_JustBeforeExpiry_RemainsValid()
    {
        var expiresAt = Now.AddMinutes(1);
        var license = CreateLicense(_signingKey, expiresAt);
        LicenseManager.SetLicense(LicenseType.Commercial, license, _signingKey);

        _clock.Now = expiresAt.AddMilliseconds(-1);

        LicenseManager.Validate();
    }

    [Fact]
    public void CommercialLicense_ExpiredAtActivation_IsRejected()
    {
        var license = CreateLicense(_signingKey, Now.AddMinutes(-1));

        Assert.Throws<InvalidLicenseException>(() =>
            LicenseManager.SetLicense(LicenseType.Commercial, license, _signingKey));
        Assert.Throws<InvalidLicenseException>(LicenseManager.Validate);
    }

    [Fact]
    public void CommercialLicense_JustExpiredAtActivation_IsRejected()
    {
        var license = CreateLicense(_signingKey, Now.AddMilliseconds(-1));

        Assert.Throws<InvalidLicenseException>(() =>
            LicenseManager.SetLicense(LicenseType.Commercial, license, _signingKey));
        Assert.Throws<InvalidLicenseException>(LicenseManager.Validate);
    }

    [Fact]
    public void CommercialLicense_ExpiresAfterActivation()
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
    public void CommercialLicense_Malformed_IsRejected(string? license)
    {
        Assert.Throws<InvalidLicenseException>(() =>
            LicenseManager.SetLicense(LicenseType.Commercial, license, _signingKey));
        Assert.Throws<InvalidLicenseException>(LicenseManager.Validate);
    }

    [Fact]
    public void CommercialLicense_SignedByAnotherKey_IsRejected()
    {
        using var otherKey = EcdSignKey.Create();
        var license = CreateLicense(otherKey, Now.AddDays(1));

        Assert.Throws<InvalidLicenseException>(() =>
            LicenseManager.SetLicense(LicenseType.Commercial, license, _signingKey));
        Assert.Throws<InvalidLicenseException>(LicenseManager.Validate);
    }

    [Fact]
    public void CommercialLicense_TamperedExpiry_IsRejected()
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
    public void CommercialLicense_SignedMalformedPayload_IsRejected(string content)
    {
        var license = SignContent(_signingKey, content);

        Assert.Throws<InvalidLicenseException>(() =>
            LicenseManager.SetLicense(LicenseType.Commercial, license, _signingKey));
        Assert.Throws<InvalidLicenseException>(LicenseManager.Validate);
    }

    [Fact]
    public void CommercialLicense_UnknownLicenseType_IsRejected()
    {
        var license = CreateLicense(_signingKey, Now.AddDays(1));

        Assert.Throws<InvalidLicenseException>(() =>
            LicenseManager.SetLicense((LicenseType)999, license, _signingKey));
        Assert.Throws<InvalidLicenseException>(LicenseManager.Validate);
    }

    [Fact]
    public void FailedCommercialActivation_AfterValidCommercialLicense_KeepsPreviousLicense()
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
    public void OpenSourceLicense_StaysValidAfterCommercialExpiry()
    {
        LicenseManager.SetLicense(LicenseType.OpenSource);

        _clock.Now = Now.AddYears(100);

        LicenseManager.Validate();
    }

    [Fact]
    public void FailedCommercialActivation_AfterOpenSourceLicense_KeepsOpenSourceState()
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
