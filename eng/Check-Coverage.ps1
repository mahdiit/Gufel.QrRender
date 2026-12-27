[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string[]]$ReportPath,

    [ValidateRange(0, 100)]
    [double]$MinLineCoverage = 90,

    [ValidateRange(0, 100)]
    [double]$MinBranchCoverage = 90
)

$ErrorActionPreference = 'Stop'
$invariant = [System.Globalization.CultureInfo]::InvariantCulture

$files = foreach ($path in $ReportPath) {
    if (Test-Path -LiteralPath $path -PathType Container) {
        Get-ChildItem -LiteralPath $path -Recurse -File -Filter '*.cobertura.xml'
    }
    else {
        Get-Item -Path $path -File
    }
}

$coverageFiles = @($files | Sort-Object FullName -Unique)
if ($coverageFiles.Count -eq 0) {
    Write-Host "::error::No Cobertura coverage report found at: $($ReportPath -join ', ')"
    exit 1
}

[double]$linesValid = 0
[double]$linesCovered = 0
[double]$branchesValid = 0
[double]$branchesCovered = 0

foreach ($file in $coverageFiles) {
    [xml]$report = Get-Content -LiteralPath $file.FullName -Raw
    $coverage = $report.DocumentElement
    if ($null -eq $coverage -or $coverage.LocalName -ne 'coverage') {
        throw "Coverage report '$($file.FullName)' does not contain a 'coverage' root element."
    }

    $linesValid += [double]::Parse($coverage.GetAttribute('lines-valid'), $invariant)
    $linesCovered += [double]::Parse($coverage.GetAttribute('lines-covered'), $invariant)
    $branchesValid += [double]::Parse($coverage.GetAttribute('branches-valid'), $invariant)
    $branchesCovered += [double]::Parse($coverage.GetAttribute('branches-covered'), $invariant)
}

if ($linesValid -le 0) {
    throw "Coverage report contains no coverable lines: $($coverageFiles.FullName -join ', ')."
}

if ($branchesValid -le 0) {
    throw "Coverage report contains no branch information: $($coverageFiles.FullName -join ', ')."
}

$lineCoverage = [math]::Round($linesCovered / $linesValid * 100, 2)
$branchCoverage = [math]::Round($branchesCovered / $branchesValid * 100, 2)

Write-Host "Coverage reports: $($coverageFiles.Count)"
$lineText = $lineCoverage.ToString('F2', $invariant)
$branchText = $branchCoverage.ToString('F2', $invariant)
$minLineText = $MinLineCoverage.ToString('F2', $invariant)
$minBranchText = $MinBranchCoverage.ToString('F2', $invariant)
Write-Host "Line coverage:   $lineText% ($linesCovered/$linesValid) - minimum $minLineText%"
Write-Host "Branch coverage: $branchText% ($branchesCovered/$branchesValid) - minimum $minBranchText%"

$failed = $false
if ($lineCoverage -lt $MinLineCoverage) {
    Write-Host "::error::Line coverage $lineText% is below the required $minLineText%."
    $failed = $true
}

if ($branchCoverage -lt $MinBranchCoverage) {
    Write-Host "::error::Branch coverage $branchText% is below the required $minBranchText%."
    $failed = $true
}

if ($failed) {
    exit 1
}

Write-Host "Coverage thresholds satisfied."
