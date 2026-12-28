# Quality gates

Gufel.QrRender enforces static analysis and test coverage gates in every build and in CI/CD. A pull request must pass the following gates before merging.

## Static analysis

- .NET SDK analyzers are enabled for every project through `Directory.Build.props` (`EnableNETAnalyzers=true`, `AnalysisLevel=latest-recommended`).
- `TreatWarningsAsErrors=true` is set globally, so compiler warnings, nullable warnings, analyzer (CA) warnings, and xUnit analyzer warnings all fail the build.
- NuGet package restore uses central package management (`Directory.Packages.props`); analyzer and test tool versions are pinned there and in `dotnet-tools.json`.
- CI writes Roslyn SARIF logs to `artifacts/analyzers/<project>.sarif` and uploads them as the **static-analysis-report** artifact.

### Suppressions

Suppressions are kept to the minimum and each one documents why it is required:

| Location | Rule | Justification |
| --- | --- | --- |
| `Gufel.QrRender.Inkscape/GlobalSuppressions.cs` | `CA1707` on `InkscapePngColorMode` and `InkscapePdfVersion` | The enum member names (`RGBA_8`, `v1_4`, …) map directly to Inkscape CLI option values (`--export-png-color-mode=RGBA_8`, `--export-pdf-version=1.4`). Renaming them would be a breaking public API change for no runtime benefit. |
| `.editorconfig` (`Infrastructure/Storage/Migrations/**/*.cs`) | `CA1861` | The EF Core migration scaffolder emits constant array arguments in `ForeignKey`/`Index` calls; the files are tool-generated. |
| `.editorconfig` (`tests/**/*.cs`) | `xUnit1051` | Existing test helpers intentionally call APIs without forwarding a per-test cancellation token; tests remain bounded by the runner's timeout. |

No `[ExcludeFromCodeCoverage]` attributes or `#pragma warning disable` directives are used. The only hand-written analyzer suppression is the one listed above; the `SuppressMessage` in the designer-generated `Resources.Designer.cs` is emitted by the resource generator.

## Test coverage

- Minimum **90% line coverage** and **90% branch coverage** are required.
- Coverage is collected with `Microsoft.Testing.Extensions.CodeCoverage` using `coverage.runsettings`.
- Coverage uses static managed instrumentation (`EnableStaticManagedInstrumentation=true`, `EnableDynamicManagedInstrumentation=false`, `EnableStaticManagedInstrumentationRestore=true`). The IL is instrumented before tests run and restored afterwards, which produces complete, deterministic coverage on Linux and Windows; dynamic instrumentation dropped probes under parallel test execution on Linux CI.
- `eng/Check-Coverage.ps1` reads the generated Cobertura report(s), prints line and branch coverage, and exits with a non-zero code when either threshold is not met. It runs in both `ci.yml` and `release.yml`, so a violation fails the pipeline.
- CI generates HTML, text, JSON, Cobertura, and badge reports with ReportGenerator and uploads them as the **coverage-report** artifact. The line coverage badge is published to the `badges` branch from `master`.

### Coverage scope and exclusions

Coverage is measured on the shipped library packages and the API controller:

- `Gufel.QrRender` (`Gufel.QrRender.Providers`)
- `Gufel.QrRender.Models`
- `Gufel.QrRender.SkiaSharp`
- `Gufel.QrRender.MagickNet`
- `Gufel.QrRender.Inkscape`
- `Gufel.QrRender.Api` (controller logic)

The following are excluded in `coverage.runsettings` and are intentionally out of scope:

| Excluded | Reason |
| --- | --- |
| Sample applications (`samples/*`, `Gufel.QrRender.SampleConsoleApp`) | Runnable demos, not shipped library logic; they are exercised indirectly by `OptionalPackageSampleTests`. |
| `tests/Gufel.QrRender.ArgumentRecorder`, `tests/Gufel.QrRender.Benchmarks` | Test helper and benchmark tooling, not product code. |
| `Gufel.QrRender.Api/Program.cs` | ASP.NET Core host bootstrap (service registration and middleware wiring) with no reusable business logic. |
| `Gufel.QrRender.Api/Infrastructure/Storage/Migrations/**` | EF Core migrations, model snapshots and design-time factories scaffolded by `dotnet ef`; database suites execute the migrations but not every generated snapshot line. |
| `Gufel.QrRender.Api/obj/**` and generated OpenAPI source | Source-generated code emitted by the OpenAPI generator; it is not hand-written and changes with the SDK. |
| `Resources.Designer.cs` | Designer-generated resource accessor. |
| Test assemblies and NuGet/test dependencies | Not product code. |

## Running the gates locally

```powershell
# Build (warnings are errors; analyzers run on every project)
dotnet build Gufel.QrRender.slnx -c Release

# Run tests with the same coverage settings as CI
dotnet test --solution Gufel.QrRender.slnx -c Release --no-build -- --coverage --coverage-output-format cobertura --coverage-settings coverage.runsettings

# Optional: generate a readable HTML/text/JSON coverage report
dotnet tool restore
dotnet tool run reportgenerator "-reports:TestResults/*.cobertura.xml" "-targetdir:coverage" "-reporttypes:Html;TextSummary;JsonSummary;Badges"

# Enforce the 90% line and branch thresholds (fails with exit code 1 when violated)
pwsh ./eng/Check-Coverage.ps1 -ReportPath TestResults -MinLineCoverage 90 -MinBranchCoverage 90
```

To try the analyzer SARIF output locally, set `GITHUB_ACTIONS=true` before building; the logs are written to `artifacts/analyzers/`.
