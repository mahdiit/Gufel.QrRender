using System.Drawing;

namespace Gufel.QrRender.Models;

public class QrRenderOption(int boxSize = 512)
{
    public const double DefaultLogoBoxRatio = 0.20;

    private int? _quietZone;

    public byte Body { get; set; }

    public int BoxSize { get; init; } = boxSize;

    /// <summary>
    /// Quiet zone width in modules, resolved against the final module size when no explicit
    /// <see cref="QuietZone"/> pixel value is set. Defaults to the 4-module QR specification margin.
    /// </summary>
    public int QuietZoneModules { get; set; } = 4;

    /// <summary>
    /// Explicit quiet zone width in pixels. When set (including zero), it overrides
    /// <see cref="QuietZoneModules"/>. When not set, reading returns the legacy 7% pixel estimate
    /// for compatibility; use <see cref="ResolveQuietZone"/> or <see cref="ResolveViewWidth"/> for
    /// the actual geometry of a rendered code.
    /// </summary>
    public int QuietZone
    {
        get => _quietZone ?? Convert.ToInt32(Math.Floor(BoxSize * 0.07));
        set => _quietZone = value;
    }

    /// <summary>
    /// Whether <see cref="QuietZone"/> was explicitly set to a pixel value.
    /// </summary>
    public bool HasExplicitQuietZone => _quietZone.HasValue;

    public QrEyes Eyes { get; init; } = new();

    public QrColors Colors { get; init; } = new();

    public int ViewWidth => BoxSize + QuietZone * 2;

    /// <summary>
    /// Optional logo rendered over the center of the code. Combine a logo with QR error correction
    /// level H (<c>QRCodeGenerator.ECCLevel.H</c>) and consider <see cref="LogoBackground"/> and
    /// <see cref="LogoPadding"/> so modules covered by the logo can be recovered by scanners.
    /// </summary>
    public QrLogo? Logo { get; set; }

    /// <summary>
    /// Logo footprint width as a fraction of <see cref="BoxSize"/>. Defaults to 0.20 (20%).
    /// Values above 20% reduce the available error correction and are reported by
    /// <c>QrRenderDiagnostics.Check</c>.
    /// </summary>
    public double LogoBoxRatio { get; set; } = DefaultLogoBoxRatio;

    /// <summary>
    /// Opt-in padding between the logo artwork and the edge of its footprint, measured in QR modules
    /// and resolved against the final module size. Defaults to 0, preserving the existing logo output.
    /// </summary>
    public double LogoPadding { get; set; }

    /// <summary>
    /// Optional fill color for a backing plate drawn behind the logo across the full logo footprint
    /// (<see cref="LogoPadding"/> separates the artwork from the plate edge). Defaults to null so no
    /// plate is emitted and existing output is unchanged. Combine with ECC level H.
    /// </summary>
    public Color? LogoBackground { get; set; }

    /// <summary>
    /// Resolves the quiet zone width in pixels for a QR matrix containing <paramref name="moduleCount"/>
    /// modules per side. Explicit pixel margins take precedence; otherwise the module margin is multiplied
    /// by the final module size <c>BoxSize / moduleCount</c>.
    /// </summary>
    public double ResolveQuietZone(int moduleCount)
    {
        if (moduleCount <= 0)
            throw new ArgumentOutOfRangeException(nameof(moduleCount), moduleCount, "Module count must be greater than zero.");

        if (_quietZone.HasValue)
            return _quietZone.Value;

        return QuietZoneModules * (BoxSize / (double)moduleCount);
    }

    /// <summary>
    /// Resolves the full SVG viewport width in pixels (QR box plus both quiet zones) for a QR matrix
    /// containing <paramref name="moduleCount"/> modules per side.
    /// </summary>
    public double ResolveViewWidth(int moduleCount)
    {
        return BoxSize + ResolveQuietZone(moduleCount) * 2;
    }

    public void Validate()
    {
        if (BoxSize <= 0)
            throw new ArgumentOutOfRangeException(nameof(BoxSize), BoxSize, "BoxSize must be greater than zero.");

        if (_quietZone is < 0)
            throw new ArgumentOutOfRangeException(nameof(QuietZone), _quietZone.Value, "QuietZone must be zero or greater.");

        if (QuietZoneModules < 0)
            throw new ArgumentOutOfRangeException(nameof(QuietZoneModules), QuietZoneModules, "QuietZoneModules must be zero or greater.");

        if (!double.IsFinite(LogoPadding) || LogoPadding < 0)
            throw new ArgumentOutOfRangeException(nameof(LogoPadding), LogoPadding, "LogoPadding must be finite and zero or greater.");

        if (!double.IsFinite(LogoBoxRatio) || LogoBoxRatio <= 0 || LogoBoxRatio > 1)
            throw new ArgumentOutOfRangeException(nameof(LogoBoxRatio), LogoBoxRatio, "LogoBoxRatio must be finite and between 0 and 1.");
    }
}
