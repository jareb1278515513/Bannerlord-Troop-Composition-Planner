<#
.SYNOPSIS
Inspects an uninstalled test ZIP using XML, hashes and Mono.Cecil only. Never executes packaged DLLs.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)][string]$ZipPath,
    [Parameter(Mandatory = $true)][string]$CecilPath
)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression
Add-Type -Path $CecilPath
$prefix = 'TroopCompositionPlanner/'
$allowed = @('SubModule.xml','GUI/Prefabs/TcpConfiguration.xml','bin/Win64_Shipping_Client/TroopCompositionPlanner.Core.dll',
    'bin/Win64_Shipping_Client/TroopCompositionPlanner.Game.dll','INSTALL-README.txt','MANUAL-TESTS.md','BUILD-INFO.json','CHECKSUMS.sha256')
$archive = [IO.Compression.ZipFile]::OpenRead((Resolve-Path -LiteralPath $ZipPath).Path)
$data = @{}
function Assert-Package($condition, [string]$message) { if (-not $condition) { throw $message } }
function Read-Utf8([byte[]]$bytes) { return [Text.UTF8Encoding]::new($false,$true).GetString($bytes).TrimStart([char]0xFEFF) }
function Sha256([byte[]]$bytes) {
    $hasher = [Security.Cryptography.SHA256]::Create()
    try { return ([BitConverter]::ToString($hasher.ComputeHash($bytes))).Replace('-','').ToLowerInvariant() }
    finally { $hasher.Dispose() }
}
try {
    Assert-Package ($archive.Entries.Count -eq $allowed.Count) 'Unexpected archive entry count.'
    foreach ($entry in $archive.Entries) {
        $name = $entry.FullName
        Assert-Package ($name.StartsWith($prefix, [StringComparison]::Ordinal) -and -not $name.Contains('\') -and -not $name.Contains('..')) 'Unsafe archive path.'
        $relative = $name.Substring($prefix.Length)
        Assert-Package ($allowed -ccontains $relative) ('Unexpected packaged file: ' + $relative)
        Assert-Package (-not $data.ContainsKey($relative)) 'Duplicate archive path.'
        Assert-Package ($entry.Length -gt 0 -and $entry.Length -le 16MB) 'Invalid/unbounded archive entry size.'
        Assert-Package ((($entry.ExternalAttributes -shr 16) -band 0xF000) -ne 0xA000) 'Archive contains a symlink.'
        $stream = $entry.Open(); $memory = [IO.MemoryStream]::new()
        try {
            $buffer = [byte[]]::new(8192)
            while (($read = $stream.Read($buffer,0,$buffer.Length)) -gt 0) {
                Assert-Package ($memory.Length + $read -le 16MB) 'Decompressed archive entry exceeded limit.'
                $memory.Write($buffer,0,$read)
            }
            Assert-Package ($memory.Length -eq $entry.Length) 'Archive entry length mismatch.'
            $data[$relative] = $memory.ToArray()
        }
        finally { $memory.Dispose(); $stream.Dispose() }
    }
    foreach ($path in $allowed) { Assert-Package ($data.ContainsKey($path)) ('Missing file: ' + $path) }
    $settings = [Xml.XmlReaderSettings]::new(); $settings.DtdProcessing = [Xml.DtdProcessing]::Prohibit
    $settings.XmlResolver = $null; $settings.MaxCharactersInDocument = 64KB
    $stringReader = [IO.StringReader]::new((Read-Utf8 $data['SubModule.xml']))
    $xmlReader = [Xml.XmlReader]::Create($stringReader,$settings)
    $manifest = [Xml.XmlDocument]::new(); $manifest.XmlResolver = $null
    try { $manifest.Load($xmlReader) } finally { $xmlReader.Dispose(); $stringReader.Dispose() }
    Assert-Package ($manifest.Module.Id.value -ceq 'TroopCompositionPlanner') 'Module ID mismatch.'
    Assert-Package ($manifest.Module.Version.value -ceq 'v0.8.4') 'Package version mismatch.'
    Assert-Package ($manifest.Module.ModuleCategory.value -ceq 'Singleplayer' -and $manifest.Module.DefaultModule.value -ceq 'false') 'Unexpected module category.'
    $sub = @($manifest.Module.SubModules.SubModule)
    Assert-Package ($sub.Count -eq 1 -and $sub[0].DLLName.value -ceq 'TroopCompositionPlanner.Game.dll' -and
        $sub[0].SubModuleClassType.value -ceq 'TroopCompositionPlanner.Game.SubModule') 'Invalid managed entry point.'
    Assert-Package ($sub[0].Assemblies.Assembly.value -ceq 'TroopCompositionPlanner.Core.dll') 'Core companion missing.'
    $dependencies = @($manifest.Module.DependedModules.DependedModule)
    Assert-Package ($dependencies.Count -eq 6) 'Unexpected module dependencies.'
    $required = @($dependencies | Where-Object Optional -eq 'false' | ForEach-Object Id)
    Assert-Package (@(Compare-Object $required @('Native','SandBoxCore','Sandbox','Bannerlord.Harmony','Bannerlord.UIExtenderEx')).Count -eq 0) 'Dependency list changed.'
    foreach ($id in @('Native','SandBoxCore','Sandbox')) {
        Assert-Package (($dependencies | Where-Object Id -ceq $id).DependentVersion -ceq 'v1.4.8') 'Wrong target game version.'
    }
    Assert-Package (@($dependencies | Where-Object { $_.Id -ceq 'StoryMode' -and $_.Optional -ceq 'true' }).Count -eq 1) 'StoryMode must remain optional.'
    $movieText = [IO.StringReader]::new((Read-Utf8 $data['GUI/Prefabs/TcpConfiguration.xml']))
    $movieReader = [Xml.XmlReader]::Create($movieText,$settings)
    $movieXml = [Xml.XmlDocument]::new(); $movieXml.XmlResolver = $null
    try { $movieXml.Load($movieReader) } finally { $movieReader.Dispose(); $movieText.Dispose() }
    Assert-Package ($movieXml.SelectNodes('/Prefab/Window/Widget[@Id="TcpConfigurationPage"]').Count -eq 1) 'Configuration movie root mismatch.'

    $info = (Read-Utf8 $data['BUILD-INFO.json']) | ConvertFrom-Json
    Assert-Package ($info.PackageVersion -ceq 'v0.8.4' -and $info.TargetGameVersion -ceq 'v1.4.8' -and $info.Configuration -ceq 'Release') 'Build metadata mismatch.'
    Assert-Package ($info.RuntimeValidated -eq $false -and $info.SourceRevision -match '^[0-9a-f]{40,64}$' -and $info.SourceDirty -is [bool]) 'Missing honest build provenance.'
    $hashes = @{}
    foreach ($line in ((Read-Utf8 $data['CHECKSUMS.sha256']) -split '\r?\n' | Where-Object { $_.Length -gt 0 })) {
        Assert-Package ($line -cmatch '^([0-9a-f]{64})  (.+)$') 'Malformed hash record.'
        $hashValue = $Matches[1]; $hashPath = $Matches[2]
        Assert-Package ($hashPath -cne 'CHECKSUMS.sha256' -and $data.ContainsKey($hashPath) -and -not $hashes.ContainsKey($hashPath)) 'Unexpected hash path.'
        Assert-Package ((Sha256 $data[$hashPath]) -ceq $hashValue) ('Hash mismatch: ' + $hashPath)
        $hashes[$hashPath] = $hashValue
    }
    Assert-Package ($hashes.Count -eq $allowed.Count - 1) 'Incomplete checksum inventory.'
    foreach ($kind in @('Core','Game')) {
        $stream = [IO.MemoryStream]::new([byte[]]$data["bin/Win64_Shipping_Client/TroopCompositionPlanner.$kind.dll"],$false)
        $assembly = $null
        try {
            $assembly = [Mono.Cecil.AssemblyDefinition]::ReadAssembly($stream)
            Assert-Package ($assembly.Name.Name -ceq "TroopCompositionPlanner.$kind" -and $assembly.Name.Version.ToString() -ceq '0.8.4.0') 'DLL identity/version mismatch.'
            Assert-Package ($assembly.MainModule.RuntimeVersion -eq 'v4.0.30319') 'Unexpected managed runtime.'
            $framework = @($assembly.CustomAttributes | Where-Object { $_.AttributeType.FullName -eq 'System.Runtime.Versioning.TargetFrameworkAttribute' })
            Assert-Package ($framework.Count -eq 1 -and $framework[0].ConstructorArguments[0].Value -ceq '.NETFramework,Version=v4.7.2') 'Unexpected target framework.'
            if ($kind -eq 'Core') {
                Assert-Package (-not @($assembly.MainModule.AssemblyReferences | Where-Object { $_.Name -match 'TaleWorlds|Harmony|UIExtender' }).Count) 'Core must remain independent.'
            } else {
                Assert-Package ($assembly.MainModule.Architecture.ToString() -eq 'AMD64') 'Game DLL must be x64.'
                $entryPoint = $assembly.MainModule.Types | Where-Object FullName -ceq $sub[0].SubModuleClassType.value
                Assert-Package ($entryPoint.IsPublic -and $entryPoint.BaseType.FullName -ceq 'TaleWorlds.MountAndBlade.MBSubModuleBase') 'Entry type cannot be loaded as a submodule.'
                Assert-Package (@($entryPoint.Methods | Where-Object { $_.IsConstructor -and $_.IsPublic -and $_.Parameters.Count -eq 0 }).Count -eq 1) 'Entry constructor missing.'
                $coreRef = @($assembly.MainModule.AssemblyReferences | Where-Object Name -ceq 'TroopCompositionPlanner.Core')
                Assert-Package ($coreRef.Count -eq 1 -and $coreRef[0].Version.ToString() -ceq '0.8.4.0') 'Game DLL refers to the wrong Core version.'
                foreach ($resourceName in @('PartyOverview','MemberStatus','PrisonerStatus')) {
                    Assert-Package (@($assembly.MainModule.Resources | Where-Object Name -ceq "TroopCompositionPlanner.$resourceName.xml").Count -eq 1) 'Embedded UI resource missing.'
                }
            }
        } finally { if ($assembly) { $assembly.Dispose() }; $stream.Dispose() }
    }
    Write-Output 'PASS: test ZIP paths, strict inventory, dependency/entry/version metadata, embedded UI and SHA256 checks. No deployment, game execution or runtime acceptance.'
} finally { $archive.Dispose() }
