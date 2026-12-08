#Requires -Version 7
<#
.SYNOPSIS
    Runs each test project per target framework with SDK-level coverage into a named Cobertura file.

.DESCRIPTION
    Every test project under src named CloudNimble.Breakdance.Tests.* runs once per target framework, read from the project
    itself. .NET Framework targets run only on Windows; a project with no other target is skipped elsewhere.

    -Frameworks narrows the .NET (not .NET Framework) targets to the ones listed. CI gives each OS one: Windows and macOS run
    .NET 11, Linux runs .NET 10, so both .NET versions run on a Unix OS and each job tests half as much. A project that
    targets none of the listed frameworks runs on its newest one instead, so every project still runs on every OS.
    .NET Framework targets are not narrowed: Windows is the only place they can run.

    A project's own coverage.settings.xml is used when it has one; otherwise src/coverage.settings.xml, which measures only
    Breakdance's own assemblies.

    `dotnet test --coverage` must be passed on the command line so the Microsoft.Testing.Platform handshake completes. Do not put
    --coverage in TestingPlatformCommandLineArguments. A single --coverage-output on a solution-wide test is last-writer-wins,
    so each project and target framework is run on its own.

.EXAMPLE
    pwsh scripts/collect-coverage.ps1
.EXAMPLE
    pwsh scripts/collect-coverage.ps1 -Configuration Debug -NoBuild
.EXAMPLE
    pwsh scripts/collect-coverage.ps1 -NoBuild -Frameworks net10.0
.EXAMPLE
    pwsh scripts/collect-coverage.ps1 -NoBuild -Frameworks net10.0 -List
#>
[CmdletBinding()]
param(
    [string] $Configuration = 'Release',
    [switch] $NoBuild,

    # The .NET target frameworks to run, separated by commas or semicolons. Empty runs every target framework.
    [string] $Frameworks = '',

    # Prints the project and target framework of each run, then stops without testing.
    [switch] $List
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$repoRoot = Split-Path $PSScriptRoot -Parent
$src = Join-Path $repoRoot 'src'
$coverageDirectory = Join-Path $repoRoot 'artifacts/coverage'
$solution = Join-Path $src 'CloudNimble.Breakdance.slnx'

if (-not $List)
{
    if (Test-Path -LiteralPath $coverageDirectory)
    {
        Remove-Item -LiteralPath $coverageDirectory -Recurse -Force
    }
    New-Item -ItemType Directory -Force -Path $coverageDirectory | Out-Null
}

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

    $requested = @($Frameworks -split '[,;]' | ForEach-Object { $_.Trim() } | Where-Object { $_ })

    $projects = Get-ChildItem -Path $src -Directory -Filter 'CloudNimble.Breakdance.Tests.*' |
        ForEach-Object { Get-ChildItem -Path $_.FullName -Filter '*.csproj' -File } |
        Sort-Object Name

    $runs = foreach ($project in $projects)
    {
        # Not $frameworks: PowerShell names are case-insensitive, so that would overwrite the -Frameworks parameter.
        $properties = (dotnet msbuild $project.FullName -getProperty:TargetFrameworks -getProperty:TargetFramework -getProperty:IsTestProject | ConvertFrom-Json).Properties

        # Some projects under the Tests.* names are apps the tests serve, such as the Blazor WebAssembly clients; dotnet test
        # fails on them with "No test projects were found".
        # MSBuild leaves a property out of its JSON when the project never sets it, which strict mode would not allow reading.
        $isTestProject = $properties.PSObject.Properties['IsTestProject']
        if ($null -eq $isTestProject -or $isTestProject.Value -ne 'true')
        {
            Write-Host "Skipping $($project.BaseName) (not a test project)"
            continue
        }

        $declared = if (-not [string]::IsNullOrWhiteSpace($properties.TargetFrameworks)) { $properties.TargetFrameworks } else { $properties.TargetFramework }
        $targets = @($declared -split ';' | ForEach-Object { $_.Trim() } | Where-Object { $_ })

        # .NET Framework test applications need Windows; Linux and macOS have no runtime for them.
        $netFramework = @($targets | Where-Object { $_ -match '^net\d{2,3}$' })
        if (-not $IsWindows)
        {
            $netFramework | ForEach-Object { Write-Host "Skipping $($project.BaseName) $_ (.NET Framework runs on Windows only)" }
            $netFramework = @()
        }

        $net = @($targets | Where-Object { $_ -notmatch '^net\d{2,3}$' })
        if ($requested.Count -gt 0 -and $net.Count -gt 0)
        {
            $chosen = @($net | Where-Object { $requested -contains $_ })
            if ($chosen.Count -eq 0)
            {
                # The project targets none of this OS's frameworks, such as a net11.0-only project on Linux: its newest one runs.
                $chosen = @($net | Sort-Object { [version]($_ -replace '^net(\d+\.\d+).*$', '$1') } | Select-Object -Last 1)
                Write-Host "Running $($project.BaseName) on $($chosen[0]), its newest target, because it targets none of: $($requested -join ', ')"
            }

            $net | Where-Object { $chosen -notcontains $_ } | ForEach-Object { Write-Host "Skipping $($project.BaseName) $_ (another OS runs it)" }
            $net = $chosen
        }

        foreach ($framework in @($net) + @($netFramework))
        {
            [pscustomobject]@{ Project = $project; Framework = $framework }
        }
    }

    if ($List)
    {
        $runs | ForEach-Object { Write-Host "$($_.Project.BaseName) $($_.Framework)" }
        exit 0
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
