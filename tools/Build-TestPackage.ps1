<#
.SYNOPSIS
Builds and verifies a local manual-test package. Never deploys, changes load settings or launches the game.
#>
[CmdletBinding()]
param([Parameter(Mandatory = $true)][string]$GameRoot, [string]$MSBuildPath)
$ErrorActionPreference = 'Stop'
$root = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$game = (Resolve-Path -LiteralPath $GameRoot).Path
[xml]$version = Get-Content -LiteralPath (Join-Path $game 'bin/Win64_Shipping_Client/Version.xml') -Raw -Encoding UTF8
if ($version.Version.Singleplayer.Value -cne 'v1.4.8') { throw 'This test package targets v1.4.8 only, not e1.4.8 or another installation.' }
$cecil = Join-Path $game 'Modules/Bannerlord.Harmony/bin/Win64_Shipping_Client/Mono.Cecil.dll'
if (-not (Test-Path -LiteralPath $cecil)) { throw 'Local Mono.Cecil metadata reader missing.' }
$build = @{ Configuration = 'Release' }
if ($MSBuildPath) { $build.MSBuildPath = $MSBuildPath }
& (Join-Path $PSScriptRoot 'Test-Core.ps1') @build
& (Join-Path $PSScriptRoot 'Test-GameBridge.ps1') @build -GameRoot $game
& (Join-Path $PSScriptRoot 'Test-PartyUi.ps1') -Configuration Release -GameRoot $game -CecilPath $cecil
& (Join-Path $PSScriptRoot 'Test-Persistence.ps1') -Configuration Release -GameRoot $game -CecilPath $cecil

# No user-selected output directory and no deletion/overwrite of previous builds.
function Assert-LocalPath([string]$path) {
    $absolute = [IO.Path]::GetFullPath($path)
    if (-not $absolute.StartsWith($root + [IO.Path]::DirectorySeparatorChar, [StringComparison]::OrdinalIgnoreCase)) { throw 'Package output escaped repository.' }
    $cursor = $absolute
    while ($cursor.Length -gt $root.Length) {
        if ((Test-Path -LiteralPath $cursor) -and ((Get-Item -LiteralPath $cursor -Force).Attributes -band [IO.FileAttributes]::ReparsePoint)) { throw 'Package output cannot traverse a reparse point.' }
        $cursor = [IO.Path]::GetDirectoryName($cursor)
    }
}
$run = Join-Path $root ('artifacts/packages/' + [DateTime]::UtcNow.ToString('yyyyMMddTHHmmssZ') + '-' + [Guid]::NewGuid().ToString('N').Substring(0,8))
Assert-LocalPath $run
if (Test-Path -LiteralPath $run) { throw 'Package output already exists; refusing to overwrite it.' }
$module = Join-Path $run 'TroopCompositionPlanner'
$bin = Join-Path $module 'bin/Win64_Shipping_Client'
New-Item -ItemType Directory -Path $bin -Force | Out-Null
foreach ($path in @('SubModule.xml','INSTALL-README.txt','MANUAL-TESTS.md','GUI/Prefabs/TcpConfiguration.xml')) {
    $destination = Join-Path $module $path
    New-Item -ItemType Directory -Path (Split-Path $destination) -Force | Out-Null
    Copy-Item -LiteralPath (Join-Path $root "Module/$path") -Destination (Join-Path $module $path)
}
foreach ($kind in @('Core','Game')) {
    Copy-Item -LiteralPath (Join-Path $root "Source/TroopCompositionPlanner.Game/bin/Release/TroopCompositionPlanner.$kind.dll") -Destination $bin
}
$revision = (& git -C $root rev-parse HEAD).Trim()
if ($LASTEXITCODE -ne 0 -or $revision -notmatch '^[0-9a-f]{40,64}$') { throw 'Cannot identify source revision.' }
$changes = @(& git -C $root status --porcelain --untracked-files=normal)
if ($LASTEXITCODE -ne 0) { throw 'Cannot inspect source state.' }
# Preserve the user's unrelated ignore change; it is not a package input.
$sourceChanges = @($changes | Where-Object { $_.Substring(3) -cne '.gitignore' })
$info = [ordered]@{ PackageVersion = 'v0.9.0'; TargetGameVersion = 'v1.4.8'; Configuration = 'Release';
    SourceRevision = $revision; SourceDirty = ($sourceChanges.Count -ne 0); RuntimeValidated = $false;
    BuildUtc = [DateTime]::UtcNow.ToString('o'); Verification = 'Core tests + game compilation + UI/persistence metadata + package inventory/hashes; full runtime acceptance pending' }
$utf8 = [Text.UTF8Encoding]::new($false)
[IO.File]::WriteAllText((Join-Path $module 'BUILD-INFO.json'),($info | ConvertTo-Json),$utf8)
$paths = @('SubModule.xml','GUI/Prefabs/TcpConfiguration.xml','bin/Win64_Shipping_Client/TroopCompositionPlanner.Core.dll','bin/Win64_Shipping_Client/TroopCompositionPlanner.Game.dll','INSTALL-README.txt','MANUAL-TESTS.md','BUILD-INFO.json')
$hashLines = @($paths | ForEach-Object { (Get-FileHash -LiteralPath (Join-Path $module $_) -Algorithm SHA256).Hash.ToLowerInvariant() + '  ' + $_ })
[IO.File]::WriteAllText((Join-Path $module 'CHECKSUMS.sha256'),($hashLines -join "`n") + "`n",$utf8)
$zipPath = Join-Path $run 'TroopCompositionPlanner-v0.9.0-test.zip'
Add-Type -AssemblyName System.IO.Compression
$zip = [IO.Compression.ZipFile]::Open($zipPath,[IO.Compression.ZipArchiveMode]::Create)
try {
    foreach ($path in @($paths) + @('CHECKSUMS.sha256')) {
        [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip,(Join-Path $module $path),('TroopCompositionPlanner/' + $path),[IO.Compression.CompressionLevel]::Optimal)
    }
} finally { $zip.Dispose() }
& (Join-Path $PSScriptRoot 'Test-Package.ps1') -ZipPath $zipPath -CecilPath $cecil
$zipHash = (Get-FileHash -LiteralPath $zipPath -Algorithm SHA256).Hash.ToLowerInvariant()
[IO.File]::WriteAllText(($zipPath + '.sha256'),($zipHash + '  ' + [IO.Path]::GetFileName($zipPath) + "`n"),$utf8)
Write-Output ('PACKAGE=' + $zipPath)
Write-Output ('SHA256=' + $zipHash)
Write-Output ('SOURCE_DIRTY=' + $info.SourceDirty)
