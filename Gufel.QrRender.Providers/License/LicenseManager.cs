using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Gufel.EcdKey;

namespace Gufel.QrRender.Providers.License;

public static class LicenseManager
{
    private static readonly Lock SyncRoot = new();
    private static readonly EcdSignKey PublicKey = EcdSignKey.CreateFromJson(Properties.Resources.PublicKey);
    private static LicenseState _state = LicenseState.None;
    private static TimeProvider _clock = TimeProvider.System;

    internal static TimeProvider Clock
    {
        get
        {
            lock (SyncRoot)
            {
                return _clock;
            }
        }
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            lock (SyncRoot)
            {
                _clock = value;
            }
        }
    }

    internal static void Reset()
    {
        lock (SyncRoot)
        {
            _state = LicenseState.None;
            _clock = TimeProvider.System;
        }
    }

    public static void Validate()
    {
        lock (SyncRoot)
        {
            if (_state.IsValidAt(_clock.GetUtcNow()))
                return;
        }

        throw new InvalidLicenseException();
    }

    public static void SetLicense(LicenseType licenseType, string? license = null)
    {
        SetLicense(licenseType, license, PublicKey);
    }

    internal static void SetLicense(LicenseType licenseType, string? license, EcdSignKey verificationKey)
    {
        ArgumentNullException.ThrowIfNull(verificationKey);

        switch (licenseType)
        {
            case LicenseType.OpenSource:
                Console.WriteLine("This application using open-source license of Gufel QrRender, use commercial license for private use");
                lock (SyncRoot)
                {
                    _state = LicenseState.OpenSource;
                }
                return;

            case LicenseType.Commercial:
                DateTimeOffset now;
                lock (SyncRoot)
                {
                    now = _clock.GetUtcNow();
                }

                var expiresAt = ValidateCommercialLicense(license, verificationKey, now);
                var commercialState = LicenseState.Commercial(expiresAt);
                lock (SyncRoot)
                {
                    _state = commercialState;
                }
                return;

            default:
                throw new InvalidLicenseException();
        }
    }

    private static DateTimeOffset ValidateCommercialLicense(
        string? license, EcdSignKey verificationKey, DateTimeOffset now)
    {
        if (string.IsNullOrEmpty(license))
            throw new InvalidLicenseException();

        var dataPart = license.Split('.');
        if (dataPart.Length != 2)
            throw new InvalidLicenseException();

        byte[] content;
        byte[] signature;
        try
        {
            content = EcdTools.FromUrlSafeBase64(dataPart[0]);
            signature = EcdTools.FromUrlSafeBase64(dataPart[1]);
        }
        catch (Exception ex) when (ex is FormatException or ArgumentException)
        {
            throw new InvalidLicenseException("Invalid license format.", ex);
        }

        bool verified;
        try
        {
            verified = EcdSignKey.VerifyData(content, signature, verificationKey);
        }
        catch (Exception ex) when (ex is ArgumentException or CryptographicException)
        {
            throw new InvalidLicenseException("Invalid license signature.", ex);
        }

        if (!verified)
            throw new InvalidLicenseException();

        var dataContent = Encoding.UTF8.GetString(content);
        if (!long.TryParse(dataContent, NumberStyles.Integer, CultureInfo.InvariantCulture, out var unixMilliseconds))
            throw new InvalidLicenseException();

        DateTimeOffset expiresAt;
        try
        {
            expiresAt = DateTimeOffset.FromUnixTimeMilliseconds(unixMilliseconds);
        }
        catch (ArgumentOutOfRangeException ex)
        {
            throw new InvalidLicenseException("Invalid license expiry.", ex);
        }

        if (expiresAt < now)
            throw new InvalidLicenseException("License expired.");

        return expiresAt;
    }

    private readonly record struct LicenseState(LicenseType? Type, DateTimeOffset? ExpiresAt)
    {
        public static LicenseState None => default;
        public static LicenseState OpenSource => new(LicenseType.OpenSource, null);
        public static LicenseState Commercial(DateTimeOffset expiresAt) => new(LicenseType.Commercial, expiresAt);

        public bool IsValidAt(DateTimeOffset now) => Type switch
        {
            LicenseType.OpenSource => true,
            LicenseType.Commercial => ExpiresAt is { } expiresAt && expiresAt >= now,
            _ => false
        };
    }
}

public class InvalidLicenseException : Exception
{
    private const string DefaultMessage = "Invalid license, please set valid license";

    public InvalidLicenseException() : base(DefaultMessage)
    {
    }

    public InvalidLicenseException(string message) : base(message)
    {
    }

    public InvalidLicenseException(string message, Exception innerException) : base(message, innerException)
    {
    }
}

public enum LicenseType
{
    OpenSource = 1000,
    Commercial = 2000
}
