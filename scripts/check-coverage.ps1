#Requires -Version 7
<#
.SYNOPSIS
    Checks each named Cobertura report that scripts/collect-coverage.ps1 wrote, against its line and branch floor.

.DESCRIPTION
    Restores the repo-local DotCov.Tool and runs `dotnet dotcov check` on each file, never on the folder: a folder merges the
    reports of different test hosts. A report that holds no data fails.

    A project with a floor in $Floors is gated with `dotcov check`; the key is the report name without the target framework
    and extension. No floors are set yet, and `dotcov check` refuses to run without one, so every report is printed with
    `dotcov report` (and added to the GitHub job summary) without gating it.

.EXAMPLE
    pwsh scripts/check-coverage.ps1
#>
[CmdletBinding()]
param(
    [string] $CoverageDirectory
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

# Line and branch floors per test project, such as @{ 'CloudNimble.Breakdance.Tests.Assemblies' = @{ Line = '90'; Branch = '80' } }.
$Floors = @{}

$repoRoot = Split-Path $PSScriptRoot -Parent
if ([string]::IsNullOrWhiteSpace($CoverageDirectory))
{
    $CoverageDirectory = Join-Path $repoRoot 'artifacts/coverage'
}

$reports = @(Get-ChildItem -Path $CoverageDirectory -Filter '*.cobertura.xml' -File -ErrorAction SilentlyContinue | Sort-Object Name)
if ($reports.Count -eq 0)
{
    throw "No Cobertura reports in $CoverageDirectory. Run scripts/collect-coverage.ps1 first."
}

Push-Location $repoRoot
try
{
    dotnet tool restore
    if ($LASTEXITCODE -ne 0)
    {
        throw "dotnet tool restore failed with exit code $LASTEXITCODE."
    }

    foreach ($report in $reports)
    {
        # CloudNimble.Breakdance.Tests.Assemblies-net10.0.cobertura.xml -> CloudNimble.Breakdance.Tests.Assemblies
        $project = $report.Name -replace '-[^-]+\.cobertura\.xml$', ''
        $floor = $Floors[$project]
        $exclusions = @('--exclude-test-code', '--exclude-generated', '--no-color')

        if ($floor)
        {
            Write-Host "dotcov check $($report.Name) --min-line $($floor.Line) --min-branch $($floor.Branch)"
            $dotcovArgs = @('dotcov', 'check', $report.FullName, '--min-line', $floor.Line, '--min-branch', $floor.Branch) + $exclusions
            if (-not [string]::IsNullOrWhiteSpace($env:GITHUB_STEP_SUMMARY))
            {
                $dotcovArgs += '--github-summary'
            }

            & dotnet @dotcovArgs
            if ($LASTEXITCODE -ne 0)
            {
                exit $LASTEXITCODE
            }

            continue
        }

        # dotcov check refuses to run without a floor (exit 4, DISABLED), so an ungated report is printed instead.
        Write-Host "dotcov report $($report.Name) (no floor)"
        & dotnet dotcov report $report.FullName @exclusions
        if ($LASTEXITCODE -ne 0)
        {
            exit $LASTEXITCODE
        }

        if (-not [string]::IsNullOrWhiteSpace($env:GITHUB_STEP_SUMMARY))
        {
            "### $($report.Name)" | Out-File -FilePath $env:GITHUB_STEP_SUMMARY -Encoding utf8 -Append
            & dotnet dotcov report $report.FullName @exclusions --format md | Out-File -FilePath $env:GITHUB_STEP_SUMMARY -Encoding utf8 -Append
        }
    }
}
finally
{
    Pop-Location
}
