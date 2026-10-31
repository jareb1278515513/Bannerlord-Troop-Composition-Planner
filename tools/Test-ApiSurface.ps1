<#
.SYNOPSIS
Compiles the stage 1 API probe without running or installing it.
.DESCRIPTION
Reads local game and framework assemblies. Writes only under this repository's
ignored artifacts directory. No game files, saves or module settings are changed.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)][string]$GameRoot,
    [string]$CompilerPath,
    [string]$FrameworkReferencePath
)

$ErrorActionPreference = 'Stop'
$projectRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$gamePath = (Resolve-Path -LiteralPath $GameRoot).Path
$gameBin = Join-Path $gamePath 'bin/Win64_Shipping_Client'
$programFilesX86 = [Environment]::GetFolderPath('ProgramFilesX86')

if (-not $CompilerPath) {
    $vswhere = Join-Path $programFilesX86 'Microsoft Visual Studio/Installer/vswhere.exe'
    if (-not (Test-Path -LiteralPath $vswhere)) {
        throw 'Provide -CompilerPath pointing to the installed Roslyn csc.exe.'
    }
    $CompilerPath = @(& $vswhere -latest -products '*' -find 'MSBuild/**/Bin/Roslyn/csc.exe') | Select-Object -First 1
}
if (-not $CompilerPath -or -not (Test-Path -LiteralPath $CompilerPath)) {
    throw 'Roslyn compiler not found. Provide -CompilerPath.'
}
if (-not $FrameworkReferencePath) {
    $FrameworkReferencePath = Join-Path $programFilesX86 'Reference Assemblies/Microsoft/Framework/.NETFramework/v4.7.2'
}

$references = @(
    (Join-Path $FrameworkReferencePath 'mscorlib.dll'),
    (Join-Path $FrameworkReferencePath 'System.dll'),
    (Join-Path $FrameworkReferencePath 'System.Core.dll'),
    (Join-Path $FrameworkReferencePath 'System.Xml.dll'),
    (Join-Path $FrameworkReferencePath 'Facades/netstandard.dll'),
    (Join-Path $gameBin 'TaleWorlds.CampaignSystem.dll'),
    (Join-Path $gameBin 'TaleWorlds.CampaignSystem.ViewModelCollection.dll'),
    (Join-Path $gameBin 'TaleWorlds.Core.dll'),
    (Join-Path $gameBin 'TaleWorlds.Library.dll'),
    (Join-Path $gameBin 'TaleWorlds.Localization.dll'),
    (Join-Path $gameBin 'TaleWorlds.ObjectSystem.dll'),
    (Join-Path $gamePath 'Modules/Bannerlord.UIExtenderEx/bin/Win64_Shipping_Client/Bannerlord.UIExtenderEx.dll')
)
foreach ($reference in $references) {
    if (-not (Test-Path -LiteralPath $reference)) { throw "Missing reference: $reference" }
}

$outputDirectory = Join-Path $projectRoot 'artifacts/api-probe'
New-Item -ItemType Directory -Path $outputDirectory -Force | Out-Null
$outputPath = Join-Path $outputDirectory 'ApiSurfaceProbe.dll'
$sourcePath = Join-Path $PSScriptRoot 'probes/ApiSurfaceProbe.cs'
$compilerArguments = @('/nologo', '/noconfig', '/nostdlib+', '/target:library', '/warnaserror+', '/langversion:7.3', "/out:$outputPath")
$compilerArguments += $references | ForEach-Object { "/reference:$_" }
$compilerArguments += $sourcePath
& $CompilerPath @compilerArguments
if ($LASTEXITCODE -ne 0) { throw "API probe compilation failed with exit code $LASTEXITCODE." }
Write-Output 'PASS: stage 1 API surface compiled against local assemblies using .NET Framework 4.7.2 reference assemblies.'
Write-Output 'This confirms compile-time signatures only. No game/UI/save test was executed.'
