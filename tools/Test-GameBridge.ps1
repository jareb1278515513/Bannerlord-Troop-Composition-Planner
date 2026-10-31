<#
.SYNOPSIS
Compiles the read-only data bridge against local DLLs. Does not launch any game.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)][string]$GameRoot,
    [ValidateSet('Debug','Release')][string]$Configuration = 'Release',
    [string]$MSBuildPath
)
$ErrorActionPreference = 'Stop'
$projectRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
if (-not $MSBuildPath) {
    $vswhere = Join-Path ([Environment]::GetFolderPath('ProgramFilesX86')) 'Microsoft Visual Studio/Installer/vswhere.exe'
    if (-not (Test-Path -LiteralPath $vswhere)) { throw 'Provide -MSBuildPath.' }
    $MSBuildPath = @(& $vswhere -latest -products '*' -find 'MSBuild/**/Bin/MSBuild.exe') | Select-Object -First 1
}
if (-not $MSBuildPath -or -not (Test-Path -LiteralPath $MSBuildPath)) { throw 'MSBuild not found.' }
$game = (Resolve-Path -LiteralPath $GameRoot).Path
& $MSBuildPath (Join-Path $projectRoot 'Source/TroopCompositionPlanner.Game/TroopCompositionPlanner.Game.csproj') /nologo /verbosity:minimal /warnaserror /t:Rebuild "/p:Configuration=$Configuration" "/p:GameRoot=$game"
if ($LASTEXITCODE -ne 0) { throw "Game bridge compilation failed with exit code $LASTEXITCODE." }
$outputPath = Join-Path $projectRoot "Source/TroopCompositionPlanner.Game/bin/$Configuration"
$unexpected = @(Get-ChildItem -LiteralPath $outputPath -Filter '*.dll' | Where-Object { $_.Name -notin @('TroopCompositionPlanner.Core.dll','TroopCompositionPlanner.Game.dll') })
if ($unexpected.Count) { throw ('Unexpected dependencies copied to bridge output: ' + ($unexpected.Name -join ', ')) }
Write-Output 'PASS: read-only game bridge compiled; no game/prerequisite DLLs copied. No game was launched.'
