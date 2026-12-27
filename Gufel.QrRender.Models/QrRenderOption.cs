namespace Gufel.QrRender.Models;

public class QrRenderOption(int boxSize = 512)
{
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

    public QrLogo? Logo { get; set; }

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
    }
}
