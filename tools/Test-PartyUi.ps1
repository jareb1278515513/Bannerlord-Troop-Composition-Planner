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
    $details = $assembly.MainModule.Types | Where-Object { $_.FullName -eq 'TroopCompositionPlanner.Game.UI.TargetDetailsViewModel' }
    $detailRow = $assembly.MainModule.Types | Where-Object { $_.FullName -eq 'TroopCompositionPlanner.Game.UI.TargetDetailRowViewModel' }
    foreach ($name in @('ExecutePrevious','ExecuteNext')) {
        $method = $details.Methods | Where-Object { $_.Name -eq $name }
        if (-not ($method.Body.Instructions | Where-Object { [string]$_.Operand -like '*TargetDetailsPresenter::MovePage*' })) { throw "Paging command does not use bounded presenter: $name" }
        if ($method.Body.Instructions | Where-Object { [string]$_.Operand -match 'PlannerRefreshCoordinator|CompositionCalculator|UpgradeTree|Roster' }) { throw 'Paging must not refresh game statistics.' }
    }
    $rowUpdate = $detailRow.Methods | Where-Object { $_.Name -eq 'Update' }
    if ($rowUpdate.Body.Instructions | Where-Object { [string]$_.Operand -match 'CharacterObject::get_All|PlannerRefreshCoordinator|CompositionCalculator|UpgradeTree|Roster' }) { throw 'Detail row formatting must not scan a catalog or calculate statistics.' }
    if ($rowUpdate.Body.Instructions | Where-Object { [string]$_.Operand -like '*HintViewModel::ExecuteEndHint*' }) { throw 'Row updates must route hint cleanup through ownership checks.' }
    $ownedEnd = $detailRow.Methods | Where-Object { $_.Name -eq 'EndOwnedHint' }
    if (-not ($ownedEnd.Body.Instructions | Where-Object { [string]$_.Operand -like '*TargetDetailRowViewModel::hintActive*' })) { throw 'Detail hint cleanup needs an ownership flag.' }
    $rowHint = $fragment.SelectSingleNode("//*[@Id='TcpTargetRows']//HintWidget")
    if (-not $rowHint -or $rowHint.HasAttribute('DataSource')) { throw 'Row hover commands must use the owning row scope.' }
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
        $presenter = $core.MainModule.Types | Where-Object { $_.FullName -eq 'TroopCompositionPlanner.Core.Presentation.TargetDetailsPresenter' }
        $pageSize = $presenter.Fields | Where-Object { $_.Name -eq 'PageSize' }
        if (-not $pageSize.HasConstant -or $pageSize.Constant -ne 3) { throw 'Target pages must remain bounded to three rows.' }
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
        function Assert-TcpNode($node, $scope) {
            $nodeScope = $scope
            if ($node.HasAttribute('DataSource')) {
                $binding = $node.GetAttribute('DataSource')
                switch -CaseSensitive ($binding) {
                    '{TcpOverview}' {
                        if ($node -ne $fragment.DocumentElement) { throw 'Overview source must be on the fragment root.' }
                        $nodeScope = $overview
                    }
                    '{TargetDetails}' {
                        $p = $scope.Properties | Where-Object { $_.Name -ceq 'TargetDetails' }
                        if ($scope -ne $overview -or $p.PropertyType.FullName -cne $details.FullName) { throw 'Invalid target details scope.' }
                        $nodeScope = $details
                    }
                    '{Editor}' {
                        $p = $scope.Properties | Where-Object { $_.Name -ceq 'Editor' }
                        if ($scope -ne $overview -or $p.PropertyType.Name -cne 'PresetEditorViewModel') { throw 'Invalid editor scope.' }
                        $nodeScope = $assembly.MainModule.Types | Where-Object { $_.Name -eq 'PresetEditorViewModel' }
                    }
                    '{Training}' {
                        $p = $scope.Properties | Where-Object { $_.Name -ceq 'Training' }
                        if ($scope.Name -cne 'PresetEditorViewModel' -or $p.PropertyType.Name -cne 'TrainingEditorViewModel') { throw 'Invalid training scope.' }
                        $nodeScope = $assembly.MainModule.Types | Where-Object { $_.Name -eq 'TrainingEditorViewModel' }
                    }
                    '{Rows}' {
                        $p = $scope.Properties | Where-Object { $_.Name -ceq 'Rows' }
                        if ($scope -ne $details -or $p.PropertyType.GenericArguments[0].FullName -cne $detailRow.FullName) { throw 'Invalid target row collection scope.' }
                        if ($node.SelectNodes('./ItemTemplate').Count -ne 1) { throw 'Row collection needs exactly one item template.' }
                        $nodeScope = $detailRow
                    }
                    '{Hint}' {
                        $p = $scope.Properties | Where-Object { $_.Name -ceq 'Hint' }
                        if ($p.PropertyType.FullName -cne $hint.FullName) { throw 'Invalid hint source scope.' }
                        $nodeScope = $hint
                    }
                    default { throw "Unexpected data source: $binding" }
                }
                if ($binding -cne '{TcpOverview}' -and -not ($p.CustomAttributes | Where-Object { $_.AttributeType.FullName -eq 'TaleWorlds.Library.DataSourceProperty' })) {
                    throw "Data source property lacks binding metadata: $binding"
                }
            }
            foreach ($item in $node.Attributes) {
                if ($item.Value.StartsWith('@')) {
                    $name = $item.Value.Substring(1)
                    $found = $nodeScope.Properties | Where-Object { $_.Name -ceq $name -and ($_.CustomAttributes | Where-Object { $_.AttributeType.FullName -eq 'TaleWorlds.Library.DataSourceProperty' }) }
                    if (-not $found) { throw "Missing UI property $name on $($nodeScope.FullName)" }
                }
                if ($item.Name.StartsWith('Command.')) {
                    if (-not ($nodeScope.Methods | Where-Object { $_.Name -ceq $item.Value -and $_.IsPublic })) { throw "Missing UI command: $($item.Value)" }
                }
            }
            foreach ($child in $node.SelectNodes('./*')) { Assert-TcpNode $child $nodeScope }
        }
        Assert-TcpNode $fragment.DocumentElement $overview
    }
    finally { $hintAssembly.Dispose() }

    # Simulate the verified Child/index=0 insertion on an in-memory copy; never save original XML.
    $target = $matches[0]
    $before = $target.ChildNodes.Count
    $insert = $original.ImportNode($fragment.DocumentElement, $true)
    if ($target.FirstChild) { [void]$target.InsertBefore($insert, $target.FirstChild) }
    else { [void]$target.AppendChild($insert) }
    if ($target.ChildNodes.Count -ne $before + 1) { throw 'Unexpected child count after insertion.' }
    foreach ($id in @('TcpOverviewRoot','TcpTargetDetails','TcpTargetRows','TcpTargetPaging','MainPartyTroopsList','MainPartyPrisonersList','MainPartyInnerPanel')) {
        if ($original.SelectNodes("//*[@Id='$id']").Count -ne 1) { throw "Missing or duplicated ID: $id" }
    }
    [void]$target.RemoveChild($insert)
    $afterIds = @($original.SelectNodes('//*[@Id]') | ForEach-Object { $_.GetAttribute('Id') })
    $afterActions = @($original.SelectNodes('//@*') | Where-Object { $_.Name.StartsWith('Command.') } | ForEach-Object { $_.Name + '=' + $_.Value })
    if (($originalIds -join '|') -cne ($afterIds -join '|') -or ($originalActions -join '|') -cne ($afterActions -join '|')) { throw 'Original IDs or commands changed.' }
    $buttons = $fragment.SelectNodes('//ButtonWidget')
    $editorVm = $assembly.MainModule.Types | Where-Object { $_.Name -eq 'PresetEditorViewModel' }
    foreach ($name in @('NameText','CapacityText','RatioText','QueryText')) {
        $input = $editorVm.Properties | Where-Object { $_.Name -ceq $name }
        if (-not $input.SetMethod.IsPublic -or $fragment.SelectNodes("//EditableTextWidget[@Text='@$name']").Count -ne 1) { throw "Editor input not writable/bound: $name" }
    }
    $openEditor = $editorVm.Methods | Where-Object { $_.Name -like '*ExecuteOpen*' -and $_.HasBody }
    # Commands are guarded delegates; inspect all generated editor method bodies for routing.
    $editorIl = ($editorVm.Methods | Where-Object HasBody | ForEach-Object { $_.Body.Instructions | ForEach-Object { [string]$_.Operand } }) -join "`n"
    if ($editorIl -notmatch 'CampaignPlannerSession::BeginPresetEdit' -or $editorIl -notmatch 'CampaignPlannerSession::TryCommitPresetEdit') { throw 'Editor bypasses session transaction boundary.' }
    $editorTick = $editorVm.Methods | Where-Object Name -eq 'Tick'
    $tickIl = ($editorTick.Body.Instructions | ForEach-Object { [string]$_.Operand }) -join "`n"
    if ($tickIl -match 'ConfigurationCodec|TryReadMainParty|TryReadPartyScreen|CompositionCalculator|UpgradeTreeAnalyzer::.ctor') { throw 'Editor tick performs full game/config work.' }
    if ($tickIl -notmatch 'PlannerWorkBudget::.ctor' -or $tickIl -notmatch 'TroopSearchOperation::Advance') { throw 'Editor search is not budgeted.' }
    if ($fragment.SelectNodes('//EditableTextWidget').Count -ne 5) { throw 'Unexpected editor input count.' }
    $trainingVm = $assembly.MainModule.Types | Where-Object Name -eq 'TrainingEditorViewModel'
    $countInput = $trainingVm.Properties | Where-Object Name -eq 'CountText'
    if (-not $countInput.SetMethod.IsPublic -or $fragment.SelectNodes('//EditableTextWidget[@Text="@CountText" and @IsEnabled="@CanAssign" and @MaxLength="10"]').Count -ne 1) { throw 'Training integer input is not scoped/guarded.' }
    $trainingTick = $trainingVm.Methods | Where-Object Name -eq 'Tick'
    $trainingCalls = ($trainingTick.Body.Instructions | ForEach-Object { [string]$_.Operand }) -join "`n"
    if ($trainingCalls -notmatch 'UpgradeRouteOperation::Advance' -or $trainingCalls -match 'TryReadTrainingSource|TryReadAssignmentCounts|TroopClassifier|ConfigurationCodec') { throw 'Training tick must only advance finite routes or return.' }
    if ($tickIl -notmatch 'AllocationValidationOperation::Advance' -or $editorIl -notmatch 'CampaignPlannerSession::BeginPresetCommit') { throw 'Editor save validation is not staged.' }
    $guard = $editorVm.Methods | Where-Object Name -eq 'Guard'
    if (-not ($guard.Body.Instructions | Where-Object { $_.OpCode.Name -eq 'ldfld' -and $_.Operand.Name -eq 'commitJob' })) { throw 'Pending validation does not guard editor commands.' }
    $cancelEditor = $editorVm.Methods | Where-Object Name -eq 'ExecuteCancel'
    if (-not ($cancelEditor.Body.Instructions | Where-Object { [string]$_.Operand -match 'PresetEditorViewModel::Close' })) { throw 'Cancel must remain available during save validation.' }
    $commands = @($buttons | ForEach-Object { $_.GetAttribute('Command.Click') })
    $expectedCommands = @('ExecuteToggle','ExecutePrevious','ExecuteNext','ExecuteOpen','ExecuteNextPreset','ExecuteNew','ExecuteCopy','ExecuteDelete','ExecuteMode','ExecuteNextTarget','ExecuteRemove','ExecuteNextMatch','ExecuteAdd','ExecuteSave','ExecuteCancel','ExecuteTrainingMode','ExecutePickTrainingSource','ExecuteNextRoute','ExecuteClear')
    if (@(Compare-Object $commands $expectedCommands).Count -ne 0 -or $buttons.Count -ne $expectedCommands.Count) { throw 'Unexpected overview/editor commands.' }
    if ($fragment.SelectNodes('//*[@AcceptDrop or @Command.Drop]').Count -ne 0) { throw 'Overview must not accept troop transfers.' }
    Write-Output 'PASS: scoped overview/detail/row bindings, bounded paging, original UI preservation, staged catalog and quantity maintenance. No game was launched; layout/runtime are unverified.'
}
finally { $assembly.Dispose() }

& (Join-Path $PSScriptRoot 'Test-MemberStatusUi.ps1') -GameRoot $game -Configuration $Configuration -CecilPath $CecilPath
& (Join-Path $PSScriptRoot 'Test-PrisonerStatusUi.ps1') -GameRoot $game -Configuration $Configuration -CecilPath $CecilPath
