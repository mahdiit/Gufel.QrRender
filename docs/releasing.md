# Releasing Gufel.QrRender

Releases are driven by `v*.*.*` Git tags. Pushing a tag triggers [`.github/workflows/release.yml`](../.github/workflows/release.yml), which:

1. Checks that the tag version matches `<Version>` in `Directory.Build.props`, builds the solution in Release, and runs the tests.
2. Packs `Gufel.QrRender`, `Gufel.QrRender.Models`, and the optional `Gufel.QrRender.SkiaSharp`, `Gufel.QrRender.MagickNet`, and `Gufel.QrRender.Inkscape` packages and pushes them to:
   - **GitHub Packages** (`https://nuget.pkg.github.com/mahdiit/index.json`) using the workflow's `GITHUB_TOKEN`.
   - **nuget.org** (`https://api.nuget.org/v3/index.json`) using a short-lived API key from NuGet.org Trusted Publishing (GitHub OIDC).
3. Builds `Gufel.QrRender.Api/Dockerfile` and pushes the image to `ghcr.io/mahdiit/gufel.qrrender`.

[`.github/workflows/ci.yml`](../.github/workflows/ci.yml) builds the solution and runs the tests on every pull request and push to `master`. Tests collect line coverage with Microsoft Code Coverage; on pushes to `master` (and manual runs on `master`), CI renders a badge with ReportGenerator (pinned in `dotnet-tools.json`) and publishes `badge_linecoverage.svg` to the `badges` branch, which the README badge links to. Builds treat compiler and analyzer warnings as errors, and both CI and release verification fail when line or branch coverage is below 90%; see [quality-gates.md](quality-gates.md) for the thresholds, coverage scope, exclusions, and published reports. The Docker build job (without pushing) runs on every push to `master` and manual run, and on pull requests only when the change touches the container inputs: `.dockerignore`, `Gufel.QrRender.Api`, `Gufel.QrRender.Models`, `Gufel.QrRender.Providers`, `Gufel.QrRender.Inkscape`, `Gufel.QrRender.MagickNet`, `Gufel.QrRender.SkiaSharp`, `Directory.Build.props`, `Directory.Packages.props`, `global.json`, or `ci.yml` itself. Only the **Build and test** check needs to be required for merging.

## One-time setup

### 1. NuGet.org Trusted Publishing

No long-lived NuGet API key is stored in the repository. Instead, the workflow exchanges a GitHub OIDC token for a one-hour key.

1. Sign in to [nuget.org](https://www.nuget.org/), open the account menu, and choose **Trusted Publishing**.
2. Add a trusted publishing policy owned by `mahdiit` (or the organization that owns the packages) with:
   - **Repository Owner:** `mahdiit`
   - **Repository:** `Gufel.QrRender`
   - **Workflow File:** `release.yml` (file name only, not the full path)
   - **Environment:** leave empty — the workflow does not use a GitHub environment
   - **Scopes:** add package patterns for `Gufel.QrRender`, `Gufel.QrRender.Models`, `Gufel.QrRender.SkiaSharp`, `Gufel.QrRender.MagickNet`, and `Gufel.QrRender.Inkscape` (or `Gufel.QrRender*`) and allow publishing both new packages and new versions of existing packages
3. Add the repository secret used by the workflow:
   - **Name:** `NUGET_USER`
   - **Value:** your nuget.org username / profile name (not your email); for this repository that is `mahdiit`

   Via the GitHub CLI:

   ```sh
   gh secret set NUGET_USER --repo mahdiit/Gufel.QrRender
   ```

No other secrets are required: GitHub Packages and GHCR use the workflow's built-in `GITHUB_TOKEN`.

> If you later add `environment: release` to a workflow job for approval gates, also set **Environment** to `release` in the NuGet Trusted Publishing policy.

### 2. Package visibility (optional)

- **GitHub Packages (NuGet):** packages are private by default. After the first successful publish, open each package's settings on GitHub and change its visibility to public so consumers can install it. Note that NuGet clients still authenticate to the GitHub Packages feed with a classic personal access token that has the `read:packages` scope.
- **GHCR (container image):** the image is private by default. After the first successful publish, open the package settings on GitHub and change its visibility to public to allow anonymous `docker pull`.

## Publishing a release

1. Update `<Version>` in `Directory.Build.props` and add the matching entry to `CHANGELOG.md`.
2. Commit and push the change to `master`.
3. Tag the commit and push the tag:

   ```sh
   git tag v2.0.2
   git push origin v2.0.2
   ```

4. Follow the **Release** workflow in the repository's Actions tab.

If one destination fails after another has succeeded, fix the cause and re-run the workflow. NuGet pushes use `--skip-duplicate`, so versions that are already published are skipped without failing the run; container tags are overwritten with the rebuilt image.

## Consuming the published artifacts

### NuGet.org

```sh
dotnet add package Gufel.QrRender
```

`Gufel.QrRender.Models` is pulled in automatically as a dependency. Install the optional converter packages separately when PNG/PDF export or raster logo loading is needed:

```sh
dotnet add package Gufel.QrRender.SkiaSharp
dotnet add package Gufel.QrRender.MagickNet
dotnet add package Gufel.QrRender.Inkscape
```

### GitHub Packages (NuGet)

Add a `nuget.config` and authenticate with a classic personal access token that has the `read:packages` scope:

```xml
<?xml version="1.0" encoding="utf-8"?>
<configuration>
  <packageSources>
    <add key="github" value="https://nuget.pkg.github.com/mahdiit/index.json" />
  </packageSources>
  <packageSourceCredentials>
    <github>
      <add key="Username" value="YOUR_GITHUB_USERNAME" />
      <add key="ClearTextPassword" value="YOUR_CLASSIC_PAT" />
    </github>
  </packageSourceCredentials>
</configuration>
```

### Container image (GHCR)

```sh
docker pull ghcr.io/mahdiit/gufel.qrrender:latest
docker run --rm -p 127.0.0.1:8080:8080 ghcr.io/mahdiit/gufel.qrrender:latest
```

Tagged releases publish `X.Y.Z`, `X.Y`, `X`, `latest` (stable releases), and short-SHA tags.
