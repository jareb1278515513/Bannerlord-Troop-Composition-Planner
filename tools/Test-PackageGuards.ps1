<#
.SYNOPSIS
Creates intentionally invalid ZIP fixtures inside repository artifacts and verifies rejection.
Never deploys, extracts an untrusted archive, executes DLLs or accesses saves.
#>
[CmdletBinding()]
param([Parameter(Mandatory = $true)][string]$ZipPath, [Parameter(Mandatory = $true)][string]$CecilPath)
$ErrorActionPreference = 'Stop'
$root = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$folder = Join-Path $root ('artifacts/package-guards-' + [Guid]::NewGuid().ToString('N'))
$cursor = $folder
while ($cursor.Length -gt $root.Length) {
    if ((Test-Path -LiteralPath $cursor) -and ((Get-Item -LiteralPath $cursor -Force).Attributes -band [IO.FileAttributes]::ReparsePoint)) { throw 'Fixture path contains a reparse point.' }
    $cursor = [IO.Path]::GetDirectoryName($cursor)
}
New-Item -ItemType Directory -Path $folder | Out-Null
& (Join-Path $PSScriptRoot 'Test-Package.ps1') -ZipPath $ZipPath -CecilPath $CecilPath
$source = [IO.Compression.ZipFile]::OpenRead((Resolve-Path -LiteralPath $ZipPath).Path)
$entries = [Collections.Generic.List[object]]::new()
try {
    foreach ($item in $source.Entries) {
        $memory = [IO.MemoryStream]::new(); $inputStream = $item.Open()
        try { $inputStream.CopyTo($memory); $entries.Add(@{Name=$item.FullName; Bytes=$memory.ToArray()}) }
        finally { $inputStream.Dispose(); $memory.Dispose() }
    }
} finally { $source.Dispose() }
$cases = @(
    @{Name='traversal'; Path='INSTALL-README.txt'; Rename='TroopCompositionPlanner/../escape.txt'; Error='Unsafe archive path'},
    @{Name='dependency-dll'; Path='INSTALL-README.txt'; Rename='TroopCompositionPlanner/bin/Win64_Shipping_Client/TaleWorlds.Core.dll'; Error='Unexpected packaged file'},
    @{Name='duplicate'; Path='MANUAL-TESTS.md'; Rename='TroopCompositionPlanner/INSTALL-README.txt'; Error='Duplicate archive path'},
    @{Name='changed-dll'; Path='bin/Win64_Shipping_Client/TroopCompositionPlanner.Core.dll'; Bytes=[Text.Encoding]::UTF8.GetBytes('corrupted'); Error='Hash mismatch'},
    @{Name='entry-type'; Path='SubModule.xml'; ReplaceFrom='TroopCompositionPlanner.Game.SubModule'; ReplaceTo='Invalid.Entry'; Error='Invalid managed entry point'},
    @{Name='checksum'; Path='CHECKSUMS.sha256'; Bytes=[Text.Encoding]::UTF8.GetBytes('bad checksum record'); Error='Malformed hash record'},
    @{Name='runtime-claim'; Path='BUILD-INFO.json'; ReplaceFrom='"RuntimeValidated": false'; ReplaceTo='"RuntimeValidated": true'; Error='Missing honest build provenance'},
    @{Name='oversized'; Path='INSTALL-README.txt'; Bytes=[byte[]]::new(16MB+1); Error='Invalid/unbounded archive entry size'},
    @{Name='configuration-movie'; Path='GUI/Prefabs/TcpConfiguration.xml'; Bytes=[Text.Encoding]::UTF8.GetBytes('<Prefab/>'); Error='Configuration movie root mismatch'}
)
foreach ($case in $cases) {
    $fixture = Join-Path $folder ($case.Name + '.zip')
    $zip = [IO.Compression.ZipFile]::Open($fixture,[IO.Compression.ZipArchiveMode]::Create)
    try {
        foreach ($original in $entries) {
            $name = $original.Name; $bytes = $original.Bytes
            if ($name -ceq ('TroopCompositionPlanner/' + $case.Path)) {
                if ($case.ContainsKey('Rename')) { $name = $case.Rename }
                if ($case.ContainsKey('Bytes')) { $bytes = $case.Bytes }
                if ($case.ContainsKey('ReplaceFrom')) {
                    $text = [Text.Encoding]::UTF8.GetString($bytes)
                    if (-not $text.Contains($case.ReplaceFrom)) { throw ('Fixture replacement failed: ' + $case.Name) }
                    $bytes = [Text.Encoding]::UTF8.GetBytes($text.Replace($case.ReplaceFrom,$case.ReplaceTo))
                }
            }
            $item = $zip.CreateEntry($name); $outputStream = $item.Open()
            try { $outputStream.Write($bytes,0,$bytes.Length) } finally { $outputStream.Dispose() }
        }
    } finally { $zip.Dispose() }
    $failure = $null
    try { & (Join-Path $PSScriptRoot 'Test-Package.ps1') -ZipPath $fixture -CecilPath $CecilPath }
    catch { $failure = $_.Exception.Message }
    if ($null -eq $failure -or -not $failure.Contains($case.Error)) { throw ('Expected rejection missing for ' + $case.Name + ': ' + $failure) }
    Write-Output ('PASS guard: ' + $case.Name)
}
Write-Output ('PASS: ' + $cases.Count + ' invalid-package guards rejected their fixtures. No game code executed.')
