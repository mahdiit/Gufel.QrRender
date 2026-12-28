# Catalog management API

The API exposes JSON CRUD endpoints for templates and assets:

- `/api/templates` — list, detail, create, replace and delete named presets by positive integer code.
- `/api/assets` — list, detail, create, replace and delete frames, balls, body styles and logos.
- `/QrCode` — the existing `GET` (template) and `POST` (custom options) render routes now read the live database catalog.

## Security and trusted ingress

The API has no configured identity provider. Treat `/api/templates` and `/api/assets` as management endpoints: restrict them to trusted management clients at the ingress/reverse proxy before exposing the service publicly, keep HTTPS enabled, and protect the database credentials. Store writes are validated even for trusted callers, but validation is not authentication. Legacy render access to `/QrCode` remains unchanged.

## Request limits

- Asset `POST`/`PUT` request bodies are limited to **2,097,152 bytes (2 MiB)**. Larger requests return **413** and store nothing.
- Decoded logo payloads are limited to **1,000,000 bytes**.
- SVG logo text is limited to **1,000,000 characters**; graphic SVG fragments are limited to **250,000 characters**.
- Each graphic transform (`topLeft`, `topRight`, `bottomLeft`) accepts up to **1,000 characters** on both providers.
- Raster logos accept PNG, JPEG, GIF, BMP, WebP or TIFF, must be positive dimensions no larger than **8192** pixels on either axis, and are resized to fit 512 pixels when rendered.

## Asset IDs and payloads

IDs combine an immutable kind prefix and canonical key:

| Kind | ID example | Key rules |
| --- | --- | --- |
| `Frame` | `frame-0` | canonical decimal `0`–`255`, one graphic |
| `Ball` | `ball-0` | canonical decimal `0`–`255`, one graphic |
| `Body` | `body-6` | canonical decimal `1`–`255`; style `0` has no row; exactly 16 variants `<key>-0000` … `<key>-1111` |
| `Logo` | `logo-facebook.svg` | case-sensitive simple file name, no path separators, reserved characters or trailing dot |

`GET /api/assets` returns summaries ordered by ID and omits SVG/binary payloads:

```json
[
  { "id": "ball-0", "kind": "Ball" },
  { "id": "body-1", "kind": "Body" },
  { "id": "frame-0", "kind": "Frame" },
  { "id": "logo-facebook.svg", "kind": "Logo" }
]
```

`GET /api/assets/{id}` returns JSON detail. Graphic details include IDs, codes, SVG fragments, sizes and transforms; logo details include file name, media type and base64 content:

```json
{
  "id": "frame-0",
  "kind": "Frame",
  "graphics": [
    {
      "graphicId": "0",
      "code": 2,
      "graphicData": "<rect x=\"15\" y=\"15\" style=\"fill:none;\" width=\"70\" height=\"70\" />\n<path d=\"...\" />",
      "graphicSize": 100,
      "topLeft": "",
      "topRight": "",
      "bottomLeft": ""
    }
  ]
}
```

```json
{
  "id": "logo-facebook.svg",
  "kind": "Logo",
  "logo": {
    "fileName": "facebook.svg",
    "mediaType": "image/svg+xml",
    "contentBase64": "PHN2ZyB4bWxucz0i..."
  }
}
```

Create and replace use a full JSON body. `PUT` requires the body `id` to match the route ID; IDs and keys are immutable. Graphic assets carry `graphics`; logos carry `logo` and no `graphics`.

### Create a frame

`POST /api/assets`

```json asset-frame-create
{
  "id": "frame-30",
  "graphics": [
    {
      "graphicId": "30",
      "code": 30,
      "graphicData": "<rect x=\"10\" y=\"10\" width=\"80\" height=\"80\" />",
      "graphicSize": 100,
      "topLeft": "translate(100, 0) scale(-1,1)",
      "topRight": null,
      "bottomLeft": null
    }
  ]
}
```

Returns `201` with `Location: /api/assets/frame-30` and the detail payload.

### Replace a frame

`PUT /api/assets/frame-30`

```json asset-frame-replace
{
  "id": "frame-30",
  "graphics": [
    {
      "graphicId": "30",
      "code": 31,
      "graphicData": "<circle cx=\"50\" cy=\"50\" r=\"45\" />",
      "graphicSize": 120,
      "topLeft": "",
      "topRight": "",
      "bottomLeft": "translate(0,100) scale(1,-1)"
    }
  ]
}
```

Returns `204`; the replacement is committed as one transaction for the whole asset.

### Create a complete body style

`POST /api/assets`

```json asset-body-create
{
  "id": "body-22",
  "graphics": [
    { "graphicId": "22-0000", "code": 1, "graphicData": "<rect x=\"10\" y=\"10\" width=\"80\" height=\"80\" />", "graphicSize": 100 },
    { "graphicId": "22-0001", "code": 2, "graphicData": "<rect x=\"10\" y=\"10\" width=\"80\" height=\"80\" />", "graphicSize": 100 },
    { "graphicId": "22-0010", "code": 3, "graphicData": "<rect x=\"10\" y=\"10\" width=\"80\" height=\"80\" />", "graphicSize": 100 },
    { "graphicId": "22-0011", "code": 4, "graphicData": "<rect x=\"10\" y=\"10\" width=\"80\" height=\"80\" />", "graphicSize": 100 },
    { "graphicId": "22-0100", "code": 5, "graphicData": "<rect x=\"10\" y=\"10\" width=\"80\" height=\"80\" />", "graphicSize": 100 },
    { "graphicId": "22-0101", "code": 6, "graphicData": "<rect x=\"10\" y=\"10\" width=\"80\" height=\"80\" />", "graphicSize": 100 },
    { "graphicId": "22-0110", "code": 7, "graphicData": "<rect x=\"10\" y=\"10\" width=\"80\" height=\"80\" />", "graphicSize": 100 },
    { "graphicId": "22-0111", "code": 8, "graphicData": "<rect x=\"10\" y=\"10\" width=\"80\" height=\"80\" />", "graphicSize": 100 },
    { "graphicId": "22-1000", "code": 9, "graphicData": "<rect x=\"10\" y=\"10\" width=\"80\" height=\"80\" />", "graphicSize": 100 },
    { "graphicId": "22-1001", "code": 10, "graphicData": "<rect x=\"10\" y=\"10\" width=\"80\" height=\"80\" />", "graphicSize": 100 },
    { "graphicId": "22-1010", "code": 11, "graphicData": "<rect x=\"10\" y=\"10\" width=\"80\" height=\"80\" />", "graphicSize": 100 },
    { "graphicId": "22-1011", "code": 12, "graphicData": "<rect x=\"10\" y=\"10\" width=\"80\" height=\"80\" />", "graphicSize": 100 },
    { "graphicId": "22-1100", "code": 13, "graphicData": "<rect x=\"10\" y=\"10\" width=\"80\" height=\"80\" />", "graphicSize": 100 },
    { "graphicId": "22-1101", "code": 14, "graphicData": "<rect x=\"10\" y=\"10\" width=\"80\" height=\"80\" />", "graphicSize": 100 },
    { "graphicId": "22-1110", "code": 15, "graphicData": "<rect x=\"10\" y=\"10\" width=\"80\" height=\"80\" />", "graphicSize": 100 },
    { "graphicId": "22-1111", "code": 16, "graphicData": "<rect x=\"10\" y=\"10\" width=\"80\" height=\"80\" />", "graphicSize": 100 }
  ]
}
```

All 16 four-bit neighbor patterns must appear exactly once, with the style prefix matching the ID key. Body style `0` is drawn directly and is rejected as an asset.

### Create a logo

`POST /api/assets`

```json asset-logo-create
{
  "id": "logo-custom.svg",
  "logo": {
    "fileName": "custom.svg",
    "mediaType": "image/svg+xml",
    "contentBase64": "PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9IjAgMCAyNCAyNCI+PHJlY3Qgd2lkdGg9IjI0IiBoZWlnaHQ9IjI0IiBmaWxsPSIjMzM2Njk5IiAvPjwvc3ZnPg=="
  }
}
```

SVG uploads allowlist elements, attributes, paint and transform functions; DTDs, scripts, event handlers, external references, unsafe transforms and nonpositive dimensions are rejected. The declared `mediaType` must match the uploaded content; accepted types are `image/svg+xml`, `image/png`, `image/jpeg`, `image/gif`, `image/bmp`, `image/webp` and `image/tiff`.

### Delete an asset

`DELETE /api/assets/{id}` returns `204` when unreferenced, `404` when absent, and `409` while a template references it. Deletion and template saves rely on restrictive foreign keys, so a race cannot leave a template pointing at a removed asset.

## Template payloads

Template JSON supports the following fields:

| Field | Rules |
| --- | --- |
| `code` | positive integer; immutable; `PUT` body must match the route |
| `name` | non-blank, up to 200 characters |
| `bodyColor`, `frameColor`, `ballColor`, `backgroundColor` | required 3- or 6-digit hex colors with an optional leading `#` |
| `quietZonePixel`, `quietZoneModules` | optional nonnegative integers; pixel margin takes precedence when both are set |
| `frame`, `ball` | byte keys (`0`–`255`) referencing existing `Frame`/`Ball` assets |
| `body` | `0` for plain body, or a key referencing an existing complete `Body` asset |
| `logo` | optional simple logo file name; omit or send `null`/blank to clear |
| `logoBackground` | optional 3- or 6-digit hex color for a backing plate behind the logo; `null`/blank disables the plate |
| `logoPadding` | optional finite number `>= 0`; module-based padding per side inside the logo footprint |
| `bodyColorGradient` | optional hex gradient color; required when `gradientType` is `1` or `2` |
| `gradientType` | `null`, `0` (solid), `1` (linear), `2` (radial) |
| `gradientOnEyes` | `null`, `0` or `1` |

### Create a template

`POST /api/templates`

```json template-create
{
  "code": 105,
  "name": "Custom Preset",
  "bodyColor": "#112233",
  "frameColor": "#223344",
  "ballColor": "#334455",
  "backgroundColor": "#FFFFFF",
  "quietZonePixel": 60,
  "quietZoneModules": null,
  "frame": 30,
  "ball": 0,
  "body": 22,
  "logo": "custom.svg",
  "bodyColorGradient": null,
  "gradientOnEyes": null,
  "gradientType": null
}
```

Returns `201` with `Location: /api/templates/105`.

### Replace a template

`PUT /api/templates/105`

```json template-replace
{
  "code": 105,
  "name": "Replaced Preset",
  "bodyColor": "#445566",
  "frameColor": "#556677",
  "ballColor": "#667788",
  "backgroundColor": "#FAFAFA",
  "quietZonePixel": null,
  "quietZoneModules": 6,
  "frame": 0,
  "ball": 0,
  "body": 6,
  "logo": null,
  "bodyColorGradient": "#123456",
  "gradientOnEyes": 1,
  "gradientType": 1
}
```

Returns `204`; the next `GET` returns the new settings and clearing `logo` removes the reference.

### Plain template

`POST /api/templates`

```json template-plain-create
{
  "code": 106,
  "name": "Plain",
  "bodyColor": "#000000",
  "frameColor": "#000000",
  "ballColor": "#000000",
  "backgroundColor": "#FFFFFF",
  "quietZonePixel": 60,
  "frame": 0,
  "ball": 0,
  "body": 0
}
```

Body `0` needs no body asset and the omitted logo needs no logo asset.

### List and detail

- `GET /api/templates` returns `[{ "code": 1, "name": "Classic" }, ...]` ordered by ascending code.
- `GET /api/templates/{code}` returns the full settings; `DELETE /api/templates/{code}` returns `204`, removes only the template (assets remain) and repeated deletion returns `404`.

## Status codes

| Code | Meaning |
| --- | --- |
| `200` | List/detail returned |
| `201` | Asset or template created; `Location` points at the detail URL |
| `204` | Replace or delete succeeded |
| `400` | Validation failure (`ValidationProblemDetails` with field-specific keys such as `id`, `graphics[0].graphicData`, `logo.mediaType`, `code`, `frame`, `bodyColorGradient`, `logoBackground`, `logoPadding`) or invalid render input |
| `404` | Asset/template absent, adapter route absent, or missing Inkscape configuration (`INKSCAPE_PATH`) |
| `409` | Duplicate create, referenced asset deletion, or database unique/foreign-key race |
| `413` | Request body exceeds the 2 MiB limit |

## Rendering

`GET /QrCode` and `POST /QrCode` read a consistent request-local snapshot of templates, graphics and logos. A committed template or asset change is visible on the next request without restart. Validation errors return `400` with current supported template codes, body style IDs, frame IDs or ball IDs; incomplete gradients report `Option.Colors.Gradient` before export.

The generated OpenAPI document is available at `/openapi/v1.json` and the Swagger document at `/swagger/v1/swagger.json`; both include `/api/assets`, `/api/assets/{id}`, `/api/templates`, `/api/templates/{code}` and `/QrCode`.
