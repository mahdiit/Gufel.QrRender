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

# Multiple test projects produce one Cobertura report each, and those reports overlap on shared
# assemblies. Merge by source file and line number so a line covered by any test project is counted
# once instead of summing duplicate lines-valid/lines-covered totals.
$mergedLines = @{}
foreach ($file in $coverageFiles) {
    [xml]$report = Get-Content -LiteralPath $file.FullName -Raw
    $coverage = $report.DocumentElement
    if ($null -eq $coverage -or $coverage.LocalName -ne 'coverage') {
        throw "Coverage report '$($file.FullName)' does not contain a 'coverage' root element."
    }

    $classes = $coverage.SelectNodes('packages/package/classes/class')
    foreach ($class in $classes) {
        $filename = $class.GetAttribute('filename')
        if ([string]::IsNullOrWhiteSpace($filename)) {
            continue
        }

        $normalizedFile = $filename.Replace('\', '/').ToLowerInvariant()
        $lineNodes = $class.SelectNodes('lines/line')
        if ($lineNodes.Count -eq 0) {
            $lineNodes = $class.SelectNodes('methods/method/lines/line')
        }

        foreach ($line in $lineNodes) {
            $number = $line.GetAttribute('number')
            if ([string]::IsNullOrWhiteSpace($number)) {
                continue
            }

            $covered = [int]::Parse($line.GetAttribute('hits'), $invariant) -gt 0
            $branchValid = 0
            $branchCovered = 0
            $conditionCoverage = $line.GetAttribute('condition-coverage')
            if ($conditionCoverage -match '\((\d+)\s*/\s*(\d+)\)') {
                $branchCovered = [int]::Parse($Matches[1], $invariant)
                $branchValid = [int]::Parse($Matches[2], $invariant)
            }

            $key = "$normalizedFile|$number"
            if ($mergedLines.ContainsKey($key)) {
                $entry = $mergedLines[$key]
                if ($covered) {
                    $entry.Covered = $true
                }
                if ($branchValid -gt $entry.BranchValid) {
                    $entry.BranchValid = $branchValid
                    $entry.BranchCovered = $branchCovered
                }
                elseif ($branchValid -eq $entry.BranchValid -and $branchCovered -gt $entry.BranchCovered) {
                    $entry.BranchCovered = $branchCovered
                }
            }
            else {
                $mergedLines[$key] = [pscustomobject]@{
                    Covered = $covered
                    BranchValid = $branchValid
                    BranchCovered = $branchCovered
                }
            }
        }
    }
}

[int]$linesValid = $mergedLines.Count
[int]$linesCovered = 0
[int]$branchesValid = 0
[int]$branchesCovered = 0
foreach ($entry in $mergedLines.Values) {
    if ($entry.Covered) {
        $linesCovered++
    }
    $branchesValid += $entry.BranchValid
    $branchesCovered += $entry.BranchCovered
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
