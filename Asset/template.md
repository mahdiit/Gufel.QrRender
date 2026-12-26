# Templates
static resource manager contains pre-defined templates, this template can be extended.
templates are simple way to create qr-code they convert to `QrRenderOption` and are then used by api

`StaticResourceRepository` implements `IResourceCatalog`, so templates and supported graphic IDs can be listed and validated at runtime. The 29 embedded presets are always available. A version 1 `DesignPack` JSON document can add templates and graphics with nonconsecutive IDs:

```json
{
    "Version": "1",
    "Templates": [
        {
            "Code": "105",
            "Name": "Custom Preset",
            "Body": "6",
            "Frame": "12",
            "Ball": "13",
            "BodyColor": "#2C4270",
            "BackgroundColor": "#FFFFFF"
        }
    ],
    "Graphics": []
}
```

Load it with `DesignPack.FromJson(json)` and pass it to `new StaticResourceRepository(logoLoader, pack)`. Pack template codes must be unique and cannot replace built-in presets, and pack templates must reference existing frame, ball, and body graphic IDs. Unsupported pack versions throw `NotSupportedException`; the built-in catalog remains usable.

```csharp
public record TemplateDataItem
{
    public int Code { get; init; }
    public string? BodyColor { get; init; }
    public string? FrameColor { get; init; }
    public string? BallColor { get; init; }
    public string? BackgroundColor { get; init; }
    public int? QuietZonePixel { get; init; }
    public byte Frame { get; init; }
    public byte Ball { get; init; }
    public byte Body { get; init; }
    public string? Logo { get; init; }
    public string? Name { get; init; }
    public string? BodyColorGradient { get; init; }
    public byte? GradientOnEyes { get; init; }
    public byte? GradientType { get; init; }
}
```

sample template

```json
{
    "Code": "4",
    "BodyColor": "#2C4270",
    "FrameColor": "#3B5998",
    "BallColor": "#3B5998",
    "BackgroundColor": "#FFFFFF",
    "QuietZonePixel": "60",
    "Frame": "2",
    "Ball": "2",
    "Body": "15",
    "Logo": "facebook.svg",    
    "Name": "Facebook-Gradient",
    "BodyColorGradient": "#476CB9",
    "GradientOnEyes": "0",
    "GradientType": "1"
}
```

colors in all configs are stored as html colors, and there is also logo property 
this resolve by logo storage, default static logo storage reads files from physical path.

Raster logos (PNG, JPEG, GIF, BMP, WebP, or TIFF) are resized to fit within 512 pixels on their longest side before being embedded, preserving their aspect ratio. Source images larger than 8192 pixels on either side are rejected to avoid excessive decoding memory and SVG size.

`GradientOnEyes` can be 0,1 when it is 1 then the gradient applies to eyes of qrcode

| <img src="/Asset/template/13.png" width="" alt="13">  | <img src="/Asset/template/14.png" width="" alt="14"> |
|:---:|:--:|
| `GradientOnEyes = 0` | `GradientOnEyes = 1` |

`GradientType` can be set to 

```csharp
public enum QrColorType
{
    Solid = 0,
    LinearGradient = 1,
    RadialGradient = 2
}
```

gradient colors are first `BodyColor` and second `BodyColorGradient`

there is `QuietZonePixel` around the main barcode that makes the qrcode reader read the code better.
The template mapper treats the property as follows on the 2000 px template canvas:

| `QuietZonePixel` in template JSON | Resulting `QrRenderOption.QuietZone` |
|:---|:---|
| omitted or `null` | automatic margin: `floor(2000 * 0.07) = 140` px |
| `0` | explicit zero margin |
| positive value, e.g. `60` | that explicit margin in pixels |
| negative value, e.g. `-10` | ignored; falls back to the automatic `140` px margin |

Examples:

Omitted `QuietZonePixel` uses the automatic `140` px margin:

```json
{
    "Code": "90",
    "BodyColor": "#000000",
    "Name": "Guided-Automatic"
}
```

Explicit `QuietZonePixel` set to `0` removes the margin:

```json
{
    "Code": "91",
    "BodyColor": "#000000",
    "Name": "Guided-Explicit-Zero",
    "QuietZonePixel": "0"
}
```

An explicit positive value sets the margin in pixels; for example `60` uses a `60` px margin:

```json
{
    "Code": "92",
    "BodyColor": "#000000",
    "Name": "Guided-Explicit-Positive",
    "QuietZonePixel": "60"
}
```

| <img src="/Asset/template/1.png" width="" alt="1">  | <img src="/Asset/template/2.png" width="" alt="2"> |<img src="/Asset/template/3.png" width="" alt="3"> |
|:---:|:--:|:---:|
| 1 | 2 | 3 |
| <img src="/Asset/template/4.png" width="" alt="4">  | <img src="/Asset/template/5.png" width="" alt="5"> |<img src="/Asset/template/6.png" width="" alt="6"> |
| 4 | 5 | 6 |
| <img src="/Asset/template/7.png" width="" alt="7">  | <img src="/Asset/template/8.png" width="" alt="8"> |<img src="/Asset/template/9.png" width="" alt="9"> |
| 7 | 8 | 9 |
| <img src="/Asset/template/10.png" width="" alt="10">  | <img src="/Asset/template/11.png" width="" alt="11"> |<img src="/Asset/template/12.png" width="" alt="12"> |
| 10 | 11 | 12 |
| <img src="/Asset/template/13.png" width="" alt="13">  | <img src="/Asset/template/14.png" width="" alt="14"> |<img src="/Asset/template/15.png" width="" alt="15"> |
| 13 | 14 | 15 |
| <img src="/Asset/template/16.png" width="" alt="16">  | <img src="/Asset/template/17.png" width="" alt="17"> |<img src="/Asset/template/18.png" width="" alt="18"> |
| 16 | 17 | 18 |
| <img src="/Asset/template/19.png" width="" alt="19">  | | |
| 19 |  |  |

## Additional templates

| 20 · Cobalt Cut | 21 · Tea Leaf |
|:---:|:---:|
| ![Cobalt Cut](/Asset/template/20.png) | ![Tea Leaf](/Asset/template/21.png) |

| 22 · Arcade | 23 · Portico |
|:---:|:---:|
| ![Arcade](/Asset/template/22.png) | ![Portico](/Asset/template/23.png) |

| 24 · Glacier | 25 · Vinyl |
|:---:|:---:|
| ![Glacier](/Asset/template/24.png) | ![Vinyl](/Asset/template/25.png) |

| 26 · Iris | 27 · Evergreen |
|:---:|:---:|
| ![Iris](/Asset/template/26.png) | ![Evergreen](/Asset/template/27.png) |

| 28 · Meridian | 29 · Ember |
|:---:|:---:|
| ![Meridian](/Asset/template/28.png) | ![Ember](/Asset/template/29.png) |
