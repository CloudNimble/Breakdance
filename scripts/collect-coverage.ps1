#Requires -Version 7
<#
.SYNOPSIS
    Runs each test project per target framework with SDK-level coverage into a named Cobertura file.

.DESCRIPTION
    Every project under src named CloudNimble.Breakdance.Tests.* runs once per target framework, read from the project
    itself. .NET Framework targets run only on Windows; a project with no other target is skipped elsewhere.

    A project's own coverage.settings.xml is used when it has one; otherwise src/coverage.settings.xml, which measures only
    Breakdance's own assemblies.

    `dotnet test --coverage` must be passed on the command line so the Microsoft.Testing.Platform handshake completes. Do not put
    --coverage in TestingPlatformCommandLineArguments. A single --coverage-output on a solution-wide test is last-writer-wins,
    so each project and target framework is run on its own.

.EXAMPLE
    pwsh scripts/collect-coverage.ps1
.EXAMPLE
    pwsh scripts/collect-coverage.ps1 -Configuration Debug -NoBuild
#>
[CmdletBinding()]
param(
    [string] $Configuration = 'Release',
    [switch] $NoBuild
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$repoRoot = Split-Path $PSScriptRoot -Parent
$src = Join-Path $repoRoot 'src'
$coverageDirectory = Join-Path $repoRoot 'artifacts/coverage'
$solution = Join-Path $src 'CloudNimble.Breakdance.slnx'

if (Test-Path -LiteralPath $coverageDirectory)
{
    Remove-Item -LiteralPath $coverageDirectory -Recurse -Force
}
New-Item -ItemType Directory -Force -Path $coverageDirectory | Out-Null

Push-Location $src
try
{
    if (-not $NoBuild)
    {
        dotnet build $solution --configuration $Configuration
        if ($LASTEXITCODE -ne 0)
        {
            exit $LASTEXITCODE
        }
    }

    $projects = Get-ChildItem -Path $src -Directory -Filter 'CloudNimble.Breakdance.Tests.*' |
        ForEach-Object { Get-ChildItem -Path $_.FullName -Filter '*.csproj' -File } |
        Sort-Object Name

    $runs = foreach ($project in $projects)
    {
        $frameworks = (dotnet msbuild $project.FullName -getProperty:TargetFrameworks -getProperty:TargetFramework -getProperty:IsTestProject | ConvertFrom-Json).Properties

        # Some projects under the Tests.* names are apps the tests serve, such as the Blazor WebAssembly clients; dotnet test
        # fails on them with "No test projects were found".
        if ($frameworks.IsTestProject -ne 'true')
        {
            Write-Host "Skipping $($project.BaseName) (not a test project)"
            continue
        }

        $list = if (-not [string]::IsNullOrWhiteSpace($frameworks.TargetFrameworks)) { $frameworks.TargetFrameworks } else { $frameworks.TargetFramework }
        foreach ($framework in ($list -split ';' | ForEach-Object { $_.Trim() } | Where-Object { $_ }))
        {
            # .NET Framework test applications need Windows; Linux and macOS have no runtime for them.
            if (-not $IsWindows -and $framework -match '^net\d{2,3}$')
            {
                Write-Host "Skipping $($project.BaseName) $framework (.NET Framework runs on Windows only)"
                continue
            }

            [pscustomobject]@{ Project = $project; Framework = $framework }
        }
    }

    # Every run happens even when one fails, so a single failure doesn't hide the results of the projects after it.
    $failed = @()
    foreach ($run in $runs)
    {
        $name = Split-Path $run.Project.DirectoryName -Leaf
        $output = Join-Path $coverageDirectory "$name-$($run.Framework).cobertura.xml"
        $settings = Join-Path $run.Project.DirectoryName 'coverage.settings.xml'
        if (-not (Test-Path -LiteralPath $settings))
        {
            $settings = Join-Path $src 'coverage.settings.xml'
        }

        Write-Host "dotnet test $name -f $($run.Framework) --coverage-output $output"
        $testArgs = @(
            'test',
            '--project', $run.Project.FullName,
            '--configuration', $Configuration,
            '--no-build',
            '-f', $run.Framework,
            '--coverage',
            '--coverage-output-format', 'cobertura',
            '--coverage-output', $output
        )
        if (Test-Path -LiteralPath $settings)
        {
            $testArgs += '--coverage-settings'
            $testArgs += (Resolve-Path -LiteralPath $settings).Path
        }

        & dotnet @testArgs
        if ($LASTEXITCODE -ne 0)
        {
            $failed += "$name $($run.Framework) (exit code $LASTEXITCODE)"
        }
        elseif (-not (Test-Path -LiteralPath $output))
        {
            $failed += "$name $($run.Framework) (no Cobertura file at $output)"
        }
    }

    if ($failed.Count -gt 0)
    {
        Write-Host ''
        Write-Host "Failed test runs:"
        $failed | ForEach-Object { Write-Host "  $_" }
        exit 1
    }
}
finally
{
    Pop-Location
}
