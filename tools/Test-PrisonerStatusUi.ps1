<#
.SYNOPSIS
Checks prisoner badge metadata and combined member/prisoner XML in memory. Never launches game code.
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
Add-Type -Path $CecilPath
$dll = Join-Path $root "Source/TroopCompositionPlanner.Game/bin/$Configuration/TroopCompositionPlanner.Game.dll"
$assembly = [Mono.Cecil.AssemblyDefinition]::ReadAssembly($dll)
$core = [Mono.Cecil.AssemblyDefinition]::ReadAssembly((Join-Path (Split-Path $dll) 'TroopCompositionPlanner.Core.dll'))
try {
    $source = [IO.File]::ReadAllText((Join-Path $root 'Module/GUI/Extensions/PrisonerStatus.xml'))
    [xml]$fragment = $source
    [xml]$member = [IO.File]::ReadAllText((Join-Path $root 'Module/GUI/Extensions/MemberStatus.xml'))
    $resource = $assembly.MainModule.Resources | Where-Object Name -eq 'TroopCompositionPlanner.PrisonerStatus.xml'
    if (-not $resource) { throw 'Prisoner badge resource missing.' }
    $reader = New-Object IO.StreamReader($resource.GetResourceStream())
    try { if ($reader.ReadToEnd() -cne $source) { throw 'Prisoner badge resource is stale; rebuild.' } }
    finally { $reader.Dispose() }
    $basePatch = $assembly.MainModule.Types | Where-Object Name -eq 'PrisonerStatusPatchBase'
    $provider = $basePatch.Methods | Where-Object Name -eq 'GetContent'
    if (-not ($provider.CustomAttributes | Where-Object { $_.AttributeType.Name -eq 'PrefabExtensionTextAttribute' })) { throw 'Prisoner content provider missing.' }
    if (-not (($basePatch.Methods | Where-Object Name -eq 'get_Index').Body.Instructions | Where-Object { $_.OpCode.Name -eq 'ldc.i4' -and $_.Operand -eq [int]::MaxValue })) { throw 'Prisoner patches must append.' }
    foreach ($pair in @(@('PartyPrisonerStatusPatch','PartyTroopTuple'), @('PartyPrisonerStatusLeftPatch','PartyTroopTupleLeft'))) {
        $patch = $assembly.MainModule.Types | Where-Object Name -eq $pair[0]
        $attribute = $patch.CustomAttributes | Where-Object { $_.AttributeType.Name -eq 'PrefabExtensionAttribute' }
        if (-not $attribute -or $attribute.ConstructorArguments[0].Value -cne $pair[1] -or $patch.BaseType.FullName -cne $basePatch.FullName) { throw 'Unexpected prisoner prefab extension.' }
        foreach ($order in @(@($member,$fragment), @($fragment,$member))) {
            [xml]$xml = Get-Content -LiteralPath (Join-Path $game "Modules/SandBox/GUI/Prefabs/Party/$($pair[1]).xml") -Raw -Encoding UTF8
            $matches = $xml.SelectNodes($attribute.ConstructorArguments[1].Value)
            if ($matches.Count -ne 1) { throw 'Prisoner row insertion point is not unique.' }
            $original = $xml.OuterXml; $parent = $matches[0]; $count = $parent.ChildNodes.Count
            $inserted = @()
            foreach ($part in $order) { $node = $xml.ImportNode($part.DocumentElement,$true); [void]$parent.AppendChild($node); $inserted += $node }
            if ($parent.ChildNodes.Count -ne $count + 2) { throw 'Expected independent member/prisoner additions.' }
            foreach ($id in @('TcpMemberStatusRoot','TcpPrisonerStatusRoot')) { if ($xml.SelectNodes("//*[@Id='$id']").Count -ne 1) { throw 'Badge IDs must be distinct.' } }
            foreach ($node in $inserted) { [void]$parent.RemoveChild($node) }
            if ($xml.OuterXml -cne $original) { throw 'Combined extensions changed original row data or actions.' }
        }
    }
    $mixin = $assembly.MainModule.Types | Where-Object Name -eq 'PartyMemberStatusMixin'
    $badge = $assembly.MainModule.Types | Where-Object Name -eq 'PrisonerStatusBadgeViewModel'
    $binding = $mixin.Properties | Where-Object Name -eq 'TcpPrisonerStatus'
    if ($binding.PropertyType.FullName -cne $badge.FullName -or -not ($binding.CustomAttributes | Where-Object { $_.AttributeType.FullName -eq 'TaleWorlds.Library.DataSourceProperty' })) { throw 'Prisoner VM binding missing.' }
    if ($fragment.DocumentElement.GetAttribute('DataSource') -cne '{TcpPrisonerStatus}') { throw 'Prisoner scope must be separate from member scope.' }
    foreach ($node in $fragment.SelectNodes('//*')) {
        if ($node -ne $fragment.DocumentElement -and $node.HasAttribute('DataSource')) { throw 'Prisoner hover must use its owning badge.' }
        if ($node.Name -ne 'Children' -and $node.GetAttribute('DoNotAcceptEvents') -cne 'true') { throw 'Prisoner badge must preserve pointer event pass-through.' }
        if ($node.Name -eq 'ButtonWidget' -or $node.HasAttribute('AcceptDrop') -or $node.HasAttribute('GamepadNavigationIndex')) { throw 'Prisoner badge must not add actions or navigation controls.' }
        foreach ($a in $node.Attributes) {
            if ($a.Value.StartsWith('@')) {
                $name = $a.Value.Substring(1)
                if (-not ($badge.Properties | Where-Object { $_.Name -ceq $name -and ($_.CustomAttributes | Where-Object { $_.AttributeType.FullName -eq 'TaleWorlds.Library.DataSourceProperty' }) })) { throw "Missing prisoner badge property $name." }
            }
            if ($a.Name.StartsWith('Command.')) {
                if ($a.Name -notin @('Command.HoverBegin','Command.HoverEnd') -or $a.Value -notin @('ExecuteBeginHint','ExecuteEndHint')) { throw 'Prisoner extension must not recruit or transfer troops.' }
                if (-not ($badge.Methods | Where-Object { $_.Name -ceq $a.Value -and $_.IsPublic })) { throw 'Prisoner hover command missing.' }
            }
        }
    }
    if (($badge.Properties | Where-Object Name -eq 'BadgeColor').PropertyType.FullName -cne 'TaleWorlds.Library.Color') { throw 'Use native font Color binding.' }
    $limit = $badge.Fields | Where-Object Name -eq 'HintTargetLimit'
    if (-not $limit.HasConstant -or $limit.Constant -ne 8) { throw 'Prisoner hover must remain bounded.' }
    $end = $badge.Methods | Where-Object Name -eq 'EndOwnedHint'
    if (-not ($end.Body.Instructions | Where-Object { [string]$_.Operand -like '*::hintActive*' })) { throw 'Prisoner hints need ownership cleanup.' }
    foreach ($method in $badge.Methods | Where-Object HasBody) {
        $operands = @($method.Body.Instructions | ForEach-Object { [string]$_.Operand })
        if ($method.Name -ne 'EndOwnedHint' -and ($operands -like '*HintViewModel::ExecuteEndHint*')) { throw 'Unowned prisoner hint cleanup.' }
        if ($method.Name -ne 'ShowHint' -and ($operands -like '*::BuildHint()*')) { throw 'Prisoner hints must be lazy.' }
        if ($operands -match 'GetTroopRoster|CopyRoster|GetElementCopyAtIndex|get_All\(|CompositionCalculator|UpgradeTreeAnalyzer|PlannerRefreshCoordinator|ExecuteRecruit|ExecuteTransfer|AddToCounts|RemoveTroop|GetTroopRecruitableAmount|get_NumOfRecruitablePrisoners') { throw 'Prisoner display must not calculate statistics, read rosters or execute native actions.' }
    }
    $session = $assembly.MainModule.Types | Where-Object Name -eq 'CampaignPlannerSession'
    $scope = $session.Methods | Where-Object Name -eq 'OwnsPrisonerRow'
    $operands = @($scope.Body.Instructions | ForEach-Object { [string]$_.Operand })
    foreach ($required in @('::get_IsPrisoner(', '::get_IsHero(', '::get_LeftOwnerParty(', '::get_RightOwnerParty(', '::PrisonerRosters', '::get_Troops(', '::Side')) {
        if (-not ($operands | Where-Object { $_.Contains($required) })) { throw "Missing prisoner ownership guard $required." }
    }
    if ($operands -match 'GetTroopRoster|CopyRoster|GetElementCopyAtIndex|Reflection|GetPrivate') { throw 'Prisoner scope must be constant-time and public.' }
    $statusHost = $assembly.MainModule.Types | Where-Object Name -eq 'MemberStatusHost'
    $flush = $statusHost.Methods | Where-Object Name -eq 'Flush'
    foreach ($required in @('::get_MainPartyPrisoners(', '::get_OtherPartyPrisoners(', '::OwnsPrisonerRow(', '::UpdatePrisoners(')) {
        if (-not ($flush.Body.Instructions | Where-Object { ([string]$_.Operand).Contains($required) })) { throw 'Prisoner publication must check active UI identity and owned rosters.' }
    }
    $finalize = $mixin.Methods | Where-Object Name -eq 'OnFinalize'
    if (-not ($finalize.Body.Instructions | Where-Object { [string]$_.Operand -like '*::get_TcpPrisonerStatus()*' }) -or
        -not ($finalize.Body.Instructions | Where-Object { [string]$_.Operand -like '*ViewModel::OnFinalize()*' }) -or
        -not ($badge.Methods | Where-Object Name -eq 'OnFinalize')) { throw 'Prisoner badge must finalize with its native row.' }
    $indexType = $core.MainModule.Types | Where-Object Name -eq 'PrisonerStatusIndex'
    if (($indexType.Properties | Where-Object Name -eq 'Result').PropertyType.Name -cne 'PrisonerResult') { throw 'Prisoner index must not own the member composition result.' }
    $set = $indexType.Methods | Where-Object Name -eq 'SetResult'
    if ($set.Body.Instructions | Where-Object { [string]$_.Operand -match 'CompositionResult|TrainingAllocation|MemberStatusIndex|Quota' }) { throw 'Prisoner projection must not depend on member counts or assignments.' }
    $update=$badge.Methods | Where-Object Name -eq 'Update'
    $operands=($update.Body.Instructions | ForEach-Object { [string]$_.Operand }) -join "`n"
    if ($operands -notmatch 'prisoner_training' -or $operands -match 'prisoner_ambiguous|#F2D27BFF') { throw 'Both prisoner precursor classes must share the blue trainable label.' }
    $textType=$assembly.MainModule.Types | Where-Object Name -eq 'PlannerText'
    $labels=(($textType.Methods | Where-Object Name -eq '.cctor').Body.Instructions | ForEach-Object { [string]$_.Operand }) -join "`n"
    if ($labels -match '\[T\] 目标俘虏|\[\^\] 前置俘虏|\[Y\] 多向俘虏' -or $labels -notmatch '\[\^\] 可培养') { throw 'Prisoner labels must stay concise.' }
    Write-Output 'PASS: concise target/trainable/unknown prisoner labels, isolated projection, scoped native rows, bounded hints and cleanup. No game launched; recruitment/cancel semantics and layout await manual tests.'
}
finally { $assembly.Dispose(); $core.Dispose() }
