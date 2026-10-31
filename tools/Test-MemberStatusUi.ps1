<#
.SYNOPSIS
Checks member badge metadata and in-memory native prefab copies. Never executes game code.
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
$native = [Mono.Cecil.AssemblyDefinition]::ReadAssembly((Join-Path $game 'bin/Win64_Shipping_Client/TaleWorlds.CampaignSystem.ViewModelCollection.dll'))
$gauntlet = [Mono.Cecil.AssemblyDefinition]::ReadAssembly((Join-Path $game 'bin/Win64_Shipping_Client/TaleWorlds.GauntletUI.dll'))
$extender = [Mono.Cecil.AssemblyDefinition]::ReadAssembly((Join-Path $game 'Modules/Bannerlord.UIExtenderEx/bin/Win64_Shipping_Client/Bannerlord.UIExtenderEx.dll'))
try {
    $source = [IO.File]::ReadAllText((Join-Path $root 'Module/GUI/Extensions/MemberStatus.xml'))
    [xml]$fragment = $source
    $resource = $assembly.MainModule.Resources | Where-Object Name -eq 'TroopCompositionPlanner.MemberStatus.xml'
    if (-not $resource) { throw 'Member status embedded resource missing.' }
    $reader = New-Object IO.StreamReader($resource.GetResourceStream())
    try { if ($reader.ReadToEnd() -cne $source) { throw 'Member badge resource differs from source; rebuild.' } }
    finally { $reader.Dispose() }

    $basePatch = $assembly.MainModule.Types | Where-Object Name -eq 'MemberStatusPatchBase'
    $provider = $basePatch.Methods | Where-Object Name -eq 'GetContent'
    if (-not ($provider.CustomAttributes | Where-Object { $_.AttributeType.Name -eq 'PrefabExtensionTextAttribute' })) { throw 'Content provider missing.' }
    $index = $basePatch.Methods | Where-Object Name -eq 'get_Index'
    if (-not ($index.Body.Instructions | Where-Object { $_.OpCode.Name -eq 'ldc.i4' -and $_.Operand -eq [int]::MaxValue })) { throw 'Member badges must append without replacing native children.' }
    $component = $extender.MainModule.Types | Where-Object Name -eq 'PrefabComponent'
    $getNodes = $component.Methods | Where-Object Name -eq 'TryGetNodes'
    if (-not ($getNodes.Body.Instructions | Where-Object { [string]$_.Operand -like '*System.Type::GetMembers()*' })) { throw 'Recheck inherited content provider discovery for this UIExtenderEx version.' }
    $insert = $component.Methods | Where-Object Name -eq 'InsertAsChild'
    if (-not ($insert.Body.Instructions | Where-Object { [string]$_.Operand -like '*XmlNode::InsertAfter*' })) { throw 'Recheck native append behavior before using the index.' }

    foreach ($pair in @(@('PartyMemberStatusPatch','PartyTroopTuple'), @('PartyMemberStatusLeftPatch','PartyTroopTupleLeft'))) {
        $patch = $assembly.MainModule.Types | Where-Object Name -eq $pair[0]
        $attribute = $patch.CustomAttributes | Where-Object { $_.AttributeType.Name -eq 'PrefabExtensionAttribute' }
        if (-not $attribute -or $attribute.ConstructorArguments[0].Value -cne $pair[1]) { throw 'Unexpected member prefab target.' }
        if ($patch.BaseType.FullName -cne $basePatch.FullName) { throw 'Member patch must use the verified content provider.' }
        [xml]$xml = Get-Content -LiteralPath (Join-Path $game "Modules/SandBox/GUI/Prefabs/Party/$($pair[1]).xml") -Raw -Encoding UTF8
        $matches = $xml.SelectNodes($attribute.ConstructorArguments[1].Value)
        if ($matches.Count -ne 1) { throw "Expected one row insertion point in $($pair[1])." }
        $original = $xml.OuterXml
        $parent = $matches[0]
        $count = $parent.ChildNodes.Count
        $node = $xml.ImportNode($fragment.DocumentElement, $true)
        [void]$parent.AppendChild($node)
        if ($parent.ChildNodes.Count -ne $count + 1 -or $xml.SelectNodes("//*[@Id='TcpMemberStatusRoot']").Count -ne 1) { throw 'Unexpected insertion.' }
        [void]$parent.RemoveChild($node)
        if ($xml.OuterXml -cne $original) { throw 'Native row IDs, properties or commands changed.' }
    }

    $mixin = $assembly.MainModule.Types | Where-Object Name -eq 'PartyMemberStatusMixin'
    $badge = $assembly.MainModule.Types | Where-Object Name -eq 'MemberStatusBadgeViewModel'
    $attribute = $mixin.CustomAttributes | Where-Object { $_.AttributeType.Name -eq 'ViewModelMixinAttribute' }
    if (-not $attribute -or $attribute.ConstructorArguments[0].Value -cne 'RefreshValues') { throw 'Native row refresh mixin missing.' }
    if ($mixin.BaseType.GenericArguments[0].Name -cne 'PartyCharacterVM') { throw 'Member badge bound to the wrong native VM.' }
    $nativeRow = $native.MainModule.Types | Where-Object Name -eq 'PartyCharacterVM'
    if (-not ($nativeRow.Methods | Where-Object Name -eq 'RefreshValues')) { throw 'Native row refresh target missing.' }
    $binding = $mixin.Properties | Where-Object Name -eq 'TcpMemberStatus'
    if ($binding.PropertyType.FullName -cne $badge.FullName -or -not ($binding.CustomAttributes | Where-Object { $_.AttributeType.FullName -eq 'TaleWorlds.Library.DataSourceProperty' })) { throw 'Member VM binding missing.' }
    if ($fragment.DocumentElement.GetAttribute('DataSource') -cne '{TcpMemberStatus}') { throw 'Unexpected member badge scope.' }
    foreach ($node in $fragment.SelectNodes('//*')) {
        if ($node -ne $fragment.DocumentElement -and $node.HasAttribute('DataSource')) { throw 'Hint commands must use their owning badge scope.' }
        foreach ($a in $node.Attributes) {
            if ($a.Value.StartsWith('@')) {
                $name = $a.Value.Substring(1)
                if (-not ($badge.Properties | Where-Object { $_.Name -ceq $name -and ($_.CustomAttributes | Where-Object { $_.AttributeType.FullName -eq 'TaleWorlds.Library.DataSourceProperty' }) })) { throw "Missing member badge property $name." }
            }
            if ($a.Name.StartsWith('Command.')) {
                if ($a.Name -notin @('Command.HoverBegin','Command.HoverEnd') -or $a.Value -notin @('ExecuteBeginHint','ExecuteEndHint')) { throw 'Badges must not add native action, drag or drop commands.' }
                if (-not ($badge.Methods | Where-Object { $_.Name -ceq $a.Value -and $_.IsPublic })) { throw 'Missing member hover command.' }
            }
        }
        if ($node.Name -eq 'ButtonWidget' -or $node.HasAttribute('AcceptDrop') -or $node.HasAttribute('GamepadNavigationIndex')) { throw 'Badges must not introduce action or navigation controls.' }
        if ($node.Name -ne 'Children' -and $node.GetAttribute('DoNotAcceptEvents') -cne 'true') { throw 'Badge elements must preserve pointer event pass-through.' }
    }
    $color = $badge.Properties | Where-Object Name -eq 'BadgeColor'
    $brush = $gauntlet.MainModule.Types | Where-Object Name -eq 'Brush'
    $fontColor = $brush.Properties | Where-Object Name -eq 'FontColor'
    if ($color.PropertyType.FullName -cne $fontColor.PropertyType.FullName -or $color.PropertyType.FullName -cne 'TaleWorlds.Library.Color') { throw 'Font color binding must use the native Color type.' }
    $limit = $badge.Fields | Where-Object Name -eq 'HintTargetLimit'
    if (-not $limit.HasConstant -or $limit.Constant -ne 8) { throw 'Member hover needs a bounded target list.' }
    $end = $badge.Methods | Where-Object Name -eq 'EndOwnedHint'
    if (-not ($end.Body.Instructions | Where-Object { [string]$_.Operand -like '*::hintActive*' })) { throw 'Member hover cleanup needs an ownership check.' }
    foreach ($method in $badge.Methods | Where-Object HasBody) {
        if ($method.Name -ne 'EndOwnedHint' -and ($method.Body.Instructions | Where-Object { [string]$_.Operand -like '*HintViewModel::ExecuteEndHint*' })) { throw 'Unowned global hint cleanup.' }
        if ($method.Name -ne 'ShowHint' -and ($method.Body.Instructions | Where-Object { [string]$_.Operand -like '*::BuildHint()*' })) { throw 'Hover text must be generated lazily.' }
        if ($method.Body.Instructions | Where-Object { [string]$_.Operand -match 'get_All\(|GetTroopRoster|CopyRoster|GetElementCopyAtIndex|CompositionCalculator|UpgradeTreeAnalyzer|PlannerRefreshCoordinator' }) { throw 'Member display must not read rosters or calculate statistics.' }
    }

    $session = $assembly.MainModule.Types | Where-Object Name -eq 'CampaignPlannerSession'
    $scope = $session.Methods | Where-Object Name -eq 'OwnsMemberRow'
    $operands = @($scope.Body.Instructions | ForEach-Object { [string]$_.Operand })
    foreach ($required in @('::get_IsPrisoner(', '::get_IsHero(', '::get_LeftOwnerParty(', '::get_RightOwnerParty(', '::get_Troops(', '::Side')) {
        if (-not ($operands | Where-Object { $_.Contains($required) })) { throw "Missing native member scope guard $required." }
    }
    if ($operands -match 'GetTroopRoster|CopyRoster|GetElementCopyAtIndex|Reflection|GetPrivate') { throw 'Scope checks must be constant-time and use public APIs.' }
    $statusHost = $assembly.MainModule.Types | Where-Object Name -eq 'MemberStatusHost'
    $flush = $statusHost.Methods | Where-Object Name -eq 'Flush'
    $reset = $flush.Body.Instructions | Where-Object { $_.OpCode.Name -eq 'stsfld' -and [string]$_.Operand -like '*::pending*' } | Select-Object -First 1
    $gate = @($flush.Body.Instructions | Where-Object { $_.Offset -lt $reset.Offset })
    $earlyExit = $gate | Where-Object { $_.OpCode.Name -eq 'ret' -or ($_.OpCode.Name -in @('br','br.s') -and $_.Operand.OpCode.Name -eq 'ret') }
    if (-not $reset -or -not $earlyExit -or -not ($gate | Where-Object { [string]$_.Operand -like '*::pending*' }) -or
        ($gate | Where-Object { $_.OpCode.Name -in @('call','callvirt','newobj') })) { throw 'Stable UI ticks must return before enumerating native lists.' }
    foreach ($flag in @('pending','prisonersPending')) {
        if (-not ($gate | Where-Object { $_.OpCode.Name -eq 'ldsfld' -and ([string]$_.Operand).EndsWith('::' + $flag) })) { throw 'Stable ticks must check both member and prisoner pending flags.' }
    }
    $rows = $statusHost.Fields | Where-Object Name -eq 'Rows'
    if ($rows.FieldType.FullName -notlike '*WeakReference*') { throw 'Native row registrations must be weak.' }
    foreach ($required in @('HashSet`1<TaleWorlds.CampaignSystem.ViewModelCollection.Party.PartyCharacterVM>::Contains', 'CampaignPlannerSession::OwnsMemberRow')) {
        if (-not ($flush.Body.Instructions | Where-Object { ([string]$_.Operand).Contains($required) })) { throw 'Native row identity and ownership must both limit badge publication.' }
    }
    $finalize = $mixin.Methods | Where-Object Name -eq 'OnFinalize'
    if (-not ($finalize.Body.Instructions | Where-Object { [string]$_.Operand -like '*MemberStatusHost::Unregister*' })) { throw 'Row cleanup must remove its registration.' }

    $badge = $assembly.MainModule.Types | Where-Object Name -eq 'MemberStatusBadgeViewModel'
    $update = $badge.Methods | Where-Object Name -eq 'Update'
    $badgeOperands=($update.Body.Instructions | ForEach-Object { [string]$_.Operand }) -join "`n"
    if ($badgeOperands -notmatch 'get_IsOverTarget' -or $badgeOperands -match 'get_FreeOverflow' -or $badgeOperands -notmatch '#FF9A88FF' -or $badgeOperands -match '#F2D27BFF') { throw 'Primary member label must retain its original color independently of excess.' }
    $constructor=($badge.Methods | Where-Object Name -eq '.ctor').Body.Instructions | ForEach-Object { [string]$_.Operand }
    if ($constructor -notcontains '#F2D27BFF') { throw 'Secondary excess label must be yellow.' }
    $primary=$fragment.SelectSingleNode('//TextWidget[@Text="@BadgeText" and @Brush.FontColor="@BadgeColor"]')
    $warning=$fragment.SelectSingleNode('//TextWidget[@Text="@ExcessText" and @Brush.FontColor="@ExcessColor" and @IsVisible="@ExcessVisible"]')
    if (-not $primary -or -not $warning -or $fragment.SelectNodes('//TextWidget').Count -ne 2 -or $primary.HasAttribute('IsVisible') -or $primary.VerticalAlignment -ne 'Top' -or $warning.VerticalAlignment -ne 'Bottom' -or $primary.SuggestedHeight -ne '18' -or $warning.SuggestedHeight -ne '18' -or $fragment.DocumentElement.SuggestedHeight -cne '@BadgeHeight') { throw 'Identity and excess must use two separate non-overlapping labels and a conditional row height.' }
    $height=($badge.Methods | Where-Object Name -eq 'get_BadgeHeight').Body.Instructions | ForEach-Object { $_.Operand }
    if ($height -notcontains ([single]18) -or $height -notcontains ([single]36)) { throw 'Badge height must collapse from two lines to one when excess clears.' }
    Write-Output 'PASS: independent identity/original-color and yellow excess labels, conditional two-line layout, native scope, bounded hints, cleanup and stable-tick gate. No game launched; interaction/layout remain unverified.'
}
finally { $assembly.Dispose(); $native.Dispose(); $gauntlet.Dispose(); $extender.Dispose() }
