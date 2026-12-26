namespace Gufel.QrRender.Models;

public class QrRenderOption(int boxSize = 512)
{
    private int? _quietZone;

    public byte Body { get; set; }

    public int BoxSize { get; init; } = boxSize;

    public int QuietZone
    {
        get => _quietZone ?? Convert.ToInt32(Math.Floor(BoxSize * 0.07));
        set => _quietZone = value;
    }

    public QrEyes Eyes { get; init; } = new();

    public QrColors Colors { get; init; } = new();

    public int ViewWidth => BoxSize + QuietZone * 2;

    public QrLogo? Logo { get; set; }

    public void Validate()
    {
        if (BoxSize <= 0)
            throw new ArgumentOutOfRangeException(nameof(BoxSize), BoxSize, "BoxSize must be greater than zero.");

        if (QuietZone < 0)
            throw new ArgumentOutOfRangeException(nameof(QuietZone), QuietZone, "QuietZone must be zero or greater.");
    }
}