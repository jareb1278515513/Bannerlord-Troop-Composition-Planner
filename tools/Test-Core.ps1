<#
.SYNOPSIS
Builds and runs only the independent core tests. Never launches Bannerlord.
#>
[CmdletBinding()]
param(
    [ValidateSet('Debug','Release')][string]$Configuration = 'Release',
    [string]$MSBuildPath
)
$ErrorActionPreference = 'Stop'
$projectRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
if (-not $MSBuildPath) {
    $vswhere = Join-Path ([Environment]::GetFolderPath('ProgramFilesX86')) 'Microsoft Visual Studio/Installer/vswhere.exe'
    if (-not (Test-Path -LiteralPath $vswhere)) { throw 'Provide -MSBuildPath for an installed Visual Studio MSBuild.' }
    $MSBuildPath = @(& $vswhere -latest -products '*' -find 'MSBuild/**/Bin/MSBuild.exe') | Select-Object -First 1
}
if (-not $MSBuildPath -or -not (Test-Path -LiteralPath $MSBuildPath)) { throw 'MSBuild not found.' }
& $MSBuildPath (Join-Path $projectRoot 'TroopCompositionPlanner.sln') /nologo /verbosity:minimal /warnaserror /t:Rebuild "/p:Configuration=$Configuration"
if ($LASTEXITCODE -ne 0) { throw "Core build failed with exit code $LASTEXITCODE." }
$testExe = Join-Path $projectRoot "Tests/TroopCompositionPlanner.Core.Tests/bin/$Configuration/TroopCompositionPlanner.Core.Tests.exe"
$outputDirectory = Join-Path $projectRoot 'artifacts/core-tests'
New-Item -ItemType Directory -Path $outputDirectory -Force | Out-Null
$output = @(& $testExe)
$testExitCode = $LASTEXITCODE
$output | ForEach-Object { Write-Output $_ }
$output | Set-Content -LiteralPath (Join-Path $outputDirectory "$Configuration-results.txt") -Encoding UTF8
if ($testExitCode -ne 0) { throw "Core tests failed with exit code $testExitCode. See artifacts/core-tests." }
