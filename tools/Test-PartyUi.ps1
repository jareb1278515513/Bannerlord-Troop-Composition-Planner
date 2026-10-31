<#
.SYNOPSIS
Checks local UI XML, embedded content and bindings using metadata only. Never launches the game.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)][string]$GameRoot,
    [ValidateSet('Debug','Release')][string]$Configuration = 'Release',
    [string]$CecilPath
)
$ErrorActionPreference = 'Stop'
$root = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$game = (Resolve-Path -LiteralPath $GameRoot).Path
if (-not $CecilPath) { $CecilPath = Join-Path $game 'Modules/Bannerlord.Harmony/bin/Win64_Shipping_Client/Mono.Cecil.dll' }
if (-not (Test-Path -LiteralPath $CecilPath)) { throw 'Provide -CecilPath pointing to an existing Mono.Cecil.dll.' }
Add-Type -Path $CecilPath
$dll = Join-Path $root "Source/TroopCompositionPlanner.Game/bin/$Configuration/TroopCompositionPlanner.Game.dll"
if (-not (Test-Path -LiteralPath $dll)) { throw 'Compile with Test-GameBridge.ps1 first.' }
$assembly = [Mono.Cecil.AssemblyDefinition]::ReadAssembly($dll)
try {
    $patch = $assembly.MainModule.Types | Where-Object { $_.FullName -eq 'TroopCompositionPlanner.Game.UI.PartyOverviewPatch' }
    $attribute = $patch.CustomAttributes | Where-Object { $_.AttributeType.Name -eq 'PrefabExtensionAttribute' }
    if (-not $attribute -or $attribute.ConstructorArguments[0].Value -ne 'PartyScreen') { throw 'PartyScreen extension metadata missing.' }
    $xpath = $attribute.ConstructorArguments[1].Value
    [xml]$original = Get-Content -LiteralPath (Join-Path $game 'Modules/SandBox/GUI/Prefabs/Party/PartyScreen.xml') -Raw -Encoding UTF8
    $matches = $original.SelectNodes($xpath)
    if ($matches.Count -ne 1) { throw "Expected one insertion target, found $($matches.Count)." }
    $content = $patch.Methods | Where-Object { $_.Name -eq 'GetContent' }
    if (-not ($content.CustomAttributes | Where-Object { $_.AttributeType.Name -eq 'PrefabExtensionTextAttribute' })) { throw 'Embedded content provider attribute missing.' }
    $originalIds = @($original.SelectNodes('//*[@Id]') | ForEach-Object { $_.GetAttribute('Id') })
    $originalActions = @($original.SelectNodes('//@*') | Where-Object { $_.Name.StartsWith('Command.') } | ForEach-Object { $_.Name + '=' + $_.Value })
    $fragmentPath = Join-Path $root 'Module/GUI/Extensions/PartyOverview.xml'
    $fragmentText = [IO.File]::ReadAllText($fragmentPath)
    [xml]$fragment = $fragmentText
    $resource = $assembly.MainModule.Resources | Where-Object { $_.Name -eq 'TroopCompositionPlanner.PartyOverview.xml' }
    if (-not $resource) { throw 'Embedded overview resource missing.' }
    $stream = $resource.GetResourceStream()
    $reader = New-Object IO.StreamReader($stream)
    try { if ($reader.ReadToEnd() -cne $fragmentText) { throw 'Embedded fragment differs from source; rebuild required.' } }
    finally { $reader.Dispose() }

    $overview = $assembly.MainModule.Types | Where-Object { $_.FullName -eq 'TroopCompositionPlanner.Game.UI.PartyOverviewViewModel' }
    $mixin = $assembly.MainModule.Types | Where-Object { $_.FullName -eq 'TroopCompositionPlanner.Game.UI.PartyOverviewMixin' }
    $property = $mixin.Properties | Where-Object { $_.Name -eq 'TcpOverview' }
    if (-not ($property.CustomAttributes | Where-Object { $_.AttributeType.FullName -eq 'TaleWorlds.Library.DataSourceProperty' })) { throw 'Mixin overview binding missing.' }
    $refreshAttribute = $mixin.CustomAttributes | Where-Object { $_.AttributeType.Name -eq 'ViewModelMixinAttribute' }
    if (-not $refreshAttribute -or $refreshAttribute.ConstructorArguments[0].Value -ne 'RefreshValues') { throw 'Mixin refresh callback metadata missing.' }
    foreach ($name in @('OnRefresh','OnFinalize')) {
        if (-not ($mixin.Methods | Where-Object { $_.Name -eq $name -and $_.IsPublic -and $_.IsVirtual })) { throw "Mixin lifecycle method missing: $name" }
    }
    $refreshMethod = $mixin.Methods | Where-Object { $_.Name -eq 'OnRefresh' }
    if ($refreshMethod.Body.Instructions | Where-Object { [string]$_.Operand -like '*PlannerRefreshCoordinator::NotifyChanged*' }) {
        throw 'Generic PartyVM refresh must not force a roster recalculation.'
    }
    $snapshotReader = $assembly.MainModule.Types | Where-Object { $_.FullName -eq 'TroopCompositionPlanner.Game.GameIntegration.PartySnapshotReader' }
    $catalogStep = $snapshotReader.Methods | Where-Object { $_.Name -eq 'AdvanceUpgradeCatalog' }
    if (-not ($catalogStep.Body.Instructions | Where-Object { [string]$_.Operand -like '*UpgradeTreeBuildOperation::Advance*' })) {
        throw 'Production catalog loading must use the staged graph builder.'
    }
    if ($catalogStep.Body.Instructions | Where-Object { [string]$_.Operand -like '*UpgradeTreeAnalyzer::.ctor*' }) {
        throw 'Production catalog loading must not construct a whole graph synchronously.'
    }
    $countRead = $snapshotReader.Methods | Where-Object { $_.Name -eq 'TryReadAssignmentCounts' }
    if (-not ($countRead.Body.Instructions | Where-Object { [string]$_.Operand -like '*TroopRoster::GetElementCopyAtIndex*' })) {
        throw 'Assignment maintenance must use read-only roster element access.'
    }
    if ($countRead.Body.Instructions | Where-Object { [string]$_.Operand -match 'GetTroopRoster|CopyRoster|get_PrisonRoster|UpgradeTree|CharacterObject::get_All' }) {
        throw 'Assignment count reads must not copy whole rosters, read prisoners, or build a catalog.'
    }
    $behavior = $assembly.MainModule.Types | Where-Object { $_.FullName -eq 'TroopCompositionPlanner.Game.GameIntegration.PlannerCampaignBehavior' }
    foreach ($name in @('OnPartySizeChanged','OnPlayerUpgradedTroops','OnHeroJoinedParty')) {
        $method = $behavior.Methods | Where-Object { $_.Name -eq $name }
        if (-not ($method.Body.Instructions | Where-Object { [string]$_.Operand -like '*PlannerRefreshCoordinator::NotifyMainRosterChanged*' })) {
            throw "Real-roster event must capture confirmed assignment reductions: $name"
        }
    }
    $core = [Mono.Cecil.AssemblyDefinition]::ReadAssembly((Join-Path (Split-Path $dll) 'TroopCompositionPlanner.Core.dll'))
    try {
        $coordinator = $core.MainModule.Types | Where-Object { $_.FullName -eq 'TroopCompositionPlanner.Core.Refresh.PlannerRefreshCoordinator' }
        $maintenance = $coordinator.Methods | Where-Object { $_.Name -eq 'ReconcileAssignmentCounts' }
        if (-not ($maintenance.Body.Instructions | Where-Object { [string]$_.Operand -like '*TrainingAllocationService::ClampToCounts*' })) {
            throw 'Hidden assignment maintenance must use quantity-only reconciliation.'
        }
        if ($maintenance.Body.Instructions | Where-Object { [string]$_.Operand -match 'PreparedComposition|CompositionCalculator|TryReadGraph|AdvanceCatalog|::TryRead\(' }) {
            throw 'Hidden assignment maintenance must not perform a complete statistics refresh.'
        }
    }
    finally { $core.Dispose() }
    $hintAssembly = [Mono.Cecil.AssemblyDefinition]::ReadAssembly((Join-Path $game 'bin/Win64_Shipping_Client/TaleWorlds.Core.ViewModelCollection.dll'))
    try {
        $hint = $hintAssembly.MainModule.Types | Where-Object { $_.Name -eq 'HintViewModel' }
        foreach ($node in $fragment.SelectNodes('//*')) {
            $inHint = $node.Name -eq 'HintWidget'
            foreach ($item in $node.Attributes) {
                if ($item.Name -eq 'DataSource') {
                    $expected = if ($node.Name -eq 'HintWidget') { '{Hint}' } else { '{TcpOverview}' }
                    if ($item.Value -ne $expected) { throw "Unexpected data source: $($item.Value)" }
                }
                if ($item.Value.StartsWith('@')) {
                    $name = $item.Value.Substring(1)
                    $found = $overview.Properties | Where-Object { $_.Name -eq $name -and ($_.CustomAttributes | Where-Object { $_.AttributeType.FullName -eq 'TaleWorlds.Library.DataSourceProperty' }) }
                    if (-not $found) { throw "Missing UI property: $name" }
                }
                if ($item.Name.StartsWith('Command.')) {
                    $type = if ($inHint) { $hint } else { $overview }
                    if (-not ($type.Methods | Where-Object { $_.Name -eq $item.Value -and $_.IsPublic })) { throw "Missing UI command: $($item.Value)" }
                }
            }
        }
    }
    finally { $hintAssembly.Dispose() }

    # Simulate the verified Child/index=0 insertion on an in-memory copy; never save original XML.
    $target = $matches[0]
    $before = $target.ChildNodes.Count
    $insert = $original.ImportNode($fragment.DocumentElement, $true)
    if ($target.FirstChild) { [void]$target.InsertBefore($insert, $target.FirstChild) }
    else { [void]$target.AppendChild($insert) }
    if ($target.ChildNodes.Count -ne $before + 1) { throw 'Unexpected child count after insertion.' }
    foreach ($id in @('TcpOverviewRoot','MainPartyTroopsList','MainPartyPrisonersList','MainPartyInnerPanel')) {
        if ($original.SelectNodes("//*[@Id='$id']").Count -ne 1) { throw "Missing or duplicated ID: $id" }
    }
    [void]$target.RemoveChild($insert)
    $afterIds = @($original.SelectNodes('//*[@Id]') | ForEach-Object { $_.GetAttribute('Id') })
    $afterActions = @($original.SelectNodes('//@*') | Where-Object { $_.Name.StartsWith('Command.') } | ForEach-Object { $_.Name + '=' + $_.Value })
    if (($originalIds -join '|') -cne ($afterIds -join '|') -or ($originalActions -join '|') -cne ($afterActions -join '|')) { throw 'Original IDs or commands changed.' }
    $buttons = $fragment.SelectNodes('//ButtonWidget')
    if ($buttons.Count -ne 1 -or $buttons[0].GetAttribute('Command.Click') -ne 'ExecuteToggle') { throw 'Overview must expose only its own toggle command.' }
    if ($fragment.SelectNodes('//*[@AcceptDrop or @Command.Drop]').Count -ne 0) { throw 'Overview must not accept troop transfers.' }
    Write-Output 'PASS: local XPath, resource, bindings, in-memory insertion, staged catalog and quantity-only maintenance guards. No game was launched; layout/runtime are unverified.'
}
finally { $assembly.Dispose() }
