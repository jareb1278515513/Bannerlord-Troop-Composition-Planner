<#
.SYNOPSIS
Checks persistence integration and the local IDataStore contract using metadata only.
Never loads game assemblies for execution, launches the game, or opens user saves.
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
$gameAssembly = $null; $core = $null; $campaign = $null
function Require($condition, [string]$message) { if (-not $condition) { throw $message } }
function Method($type, [string]$name) {
    $method = @($type.Methods | Where-Object { $_.Name -eq $name })
    Require ($method.Count -eq 1 -and $method[0].HasBody) ('Expected one method: ' + $name)
    return $method[0]
}
function Calls($method) {
    return @($method.Body.Instructions | Where-Object { $_.OpCode.Name -in @('call','callvirt','newobj') } | ForEach-Object { $_.Operand.ToString() })
}
try {
    $gameAssembly = [Mono.Cecil.AssemblyDefinition]::ReadAssembly((Join-Path $root "Source/TroopCompositionPlanner.Game/bin/$Configuration/TroopCompositionPlanner.Game.dll"))
    $core = [Mono.Cecil.AssemblyDefinition]::ReadAssembly((Join-Path $root "Source/TroopCompositionPlanner.Game/bin/$Configuration/TroopCompositionPlanner.Core.dll"))
    $campaign = [Mono.Cecil.AssemblyDefinition]::ReadAssembly((Join-Path $game 'bin/Win64_Shipping_Client/TaleWorlds.CampaignSystem.dll'))
    $adapter = $gameAssembly.MainModule.Types | Where-Object { $_.Name -eq 'PlannerConfigurationStore' }
    $session = $gameAssembly.MainModule.Types | Where-Object { $_.Name -eq 'CampaignPlannerSession' }
    $behavior = $gameAssembly.MainModule.Types | Where-Object { $_.Name -eq 'PlannerCampaignBehavior' }
    $repository = $core.MainModule.Types | Where-Object { $_.Name -eq 'PresetRepository' }
    $codec = $core.MainModule.Types | Where-Object { $_.Name -eq 'ConfigurationCodec' }
    Require ($adapter -and $session -and $behavior -and $repository -and $codec) 'Missing persistence types.'
    Require (-not @($core.MainModule.AssemblyReferences | Where-Object { $_.Name -match 'TaleWorlds|UIExtender|Harmony' }).Count) 'Core references game/UI assemblies.'
    Require (-not @($repository.Fields | Where-Object { $_.IsStatic }).Count) 'Repository holds static campaign state.'
    Require ((Calls (Method $session '.ctor')) -match 'PresetRepository::.ctor') 'Session does not own a fresh repository.'
    Require ((Calls (Method $session 'Dispose')) -match 'PresetRepository::Dispose') 'Session does not release its repository.'

    $sync = Method $adapter 'Sync'; $syncCalls = Calls $sync
    Require ($syncCalls -match 'IDataStore::get_IsSaving' -and $syncCalls -match 'IDataStore::get_IsLoading') 'Missing explicit load/save modes.'
    $payloadKey = @($adapter.Fields | Where-Object { $_.Name -eq 'PayloadKey' })
    Require ($payloadKey.Count -eq 1 -and $payloadKey[0].Constant -ceq 'troop_composition_planner.configuration') 'Save key changed without migration.'
    $syncInstructions = @($sync.Body.Instructions | Where-Object { $_.OpCode.Name -in @('call','callvirt') -and $_.Operand.Name -eq 'SyncData' })
    Require ($syncInstructions.Count -eq 2) 'Expected only load/save calls for one string payload.'
    foreach ($instruction in $syncInstructions) {
        Require ($instruction.Operand.DeclaringType.FullName -eq 'TaleWorlds.CampaignSystem.IDataStore') 'Unexpected data store call.'
        Require ($instruction.Operand.GenericArguments.Count -eq 1 -and $instruction.Operand.GenericArguments[0].FullName -eq 'System.String') 'Non-string campaign payload.'
    }
    Require ($syncCalls -match 'CampaignPlannerSession::LoadConfiguration' -and $syncCalls -match 'CampaignPlannerSession::TryPrepareSave') 'Missing session routing.'
    Require (@($sync.Body.ExceptionHandlers | Where-Object { $_.CatchType.FullName -eq 'System.Exception' }).Count -ge 1) 'Adapter exceptions can escape.'
    Require (-not ($syncCalls -match 'Roster|PartySnapshotReader|System.IO|ConfigurationCodec')) 'Adapter performs unrelated work.'
    Require ((Calls (Method $behavior 'SyncData')) -match 'PlannerConfigurationStore::Sync') 'Behavior does not route persistence.'
    Require ((Calls (Method $behavior 'Tick')) -match 'CampaignPlannerSession::Tick') 'Behavior bypasses capture-aware session tick.'

    $capture = Method $session 'CaptureConfirmedAllocations'
    $captureCalls = Calls $capture
    $firstPreset = @($capture.Body.Instructions | Where-Object { $_.OpCode.Name -eq 'callvirt' -and $_.Operand.Name -eq 'get_Preset' })[0]
    $referenceGate = $firstPreset -and ($firstPreset.Next.OpCode.Name -eq 'ceq' -or
        ($firstPreset.Next.OpCode.Name -in @('bne.un','bne.un.s') -and $firstPreset.Next.Next.OpCode.Name -eq 'ret'))
    Require ($referenceGate -and $firstPreset.Previous.Previous.Previous.Operand.Name -eq 'observedRuntimePreset') 'Stable capture reference gate missing (check Debug/Release intrinsic forms).'
    Require ($captureCalls -match 'PlannerRefreshCoordinator::get_Preset') 'Capture does not use permanent preset.'
    Require (-not ($captureCalls -match 'get_Result|Roster|ConfigurationCodec|TryGetSavePayload')) 'Tick captures previews or serializes data.'
    Require (-not ((Calls (Method $repository 'TryCaptureConfirmedPreset')) -match 'ConfigurationCodec')) 'Allocation shrink serializes on tick.'
    $prepareCalls = Calls (Method $session 'TryPrepareSave')
    Require ($prepareCalls.Count -ge 2 -and $prepareCalls[0] -match 'CaptureConfirmedAllocations' -and $prepareCalls[-1] -match 'TryGetSavePayload') 'Save does not capture pending confirmed shrink first.'
    $commitCalls = Calls (Method $session 'TryCommitPresetEdit')
    Require ($commitCalls[0] -match 'CaptureConfirmedAllocations' -and $commitCalls[-1] -match 'ApplyActivePreset') 'Editor save bypasses capture/apply boundary.'
    Require ($commitCalls -match 'AllocationValidationOperation::MatchesDraft' -and $commitCalls -match 'AllocationValidationOperation::CountsMatch' -and
        $commitCalls -match 'PartySnapshotReader::TryReadAssignmentCounts') 'Commit does not recheck the validated draft/graph and real counts.'
    $beginCalls = Calls (Method $session 'BeginPresetCommit')
    Require ($beginCalls -match 'PartySnapshotReader::TryReadAssignmentCounts' -and $beginCalls -match 'AllocationValidationOperation::.ctor') 'Save validation does not use real count inputs.'
    Require (-not ($beginCalls -match 'TryReadPartyScreen|TryReadMainParty|::get_Result|Prisoner')) 'Validation uses preview/prisoner counts or a full roster snapshot.'
    $sourceCalls = Calls (Method $session 'TryReadTrainingSource')
    Require ($sourceCalls -match 'PartySnapshotReader::TryReadAssignmentCounts' -and -not ($sourceCalls -match 'TryReadPartyScreen|Prisoner|get_Result')) 'Training picker does not use the real member-count adapter.'
    Require (-not ((Calls (Method $session 'LoadConfiguration')) -match 'Roster|PartySnapshotReader')) 'Loading performs roster reads.'

    # Inspect the actual nested implementation; do not infer false from the interface alone.
    $container = $campaign.MainModule.Types | Where-Object { $_.FullName -eq 'TaleWorlds.CampaignSystem.CampaignBehaviorDataStore' }
    $native = $container.NestedTypes | Where-Object { $_.Name -eq 'BehaviorSaveData' }
    Require (@($native.Interfaces | Where-Object { $_.InterfaceType.FullName -eq 'TaleWorlds.CampaignSystem.IDataStore' }).Count -eq 1) 'Local IDataStore implementation changed.'
    $nativeSync = Method $native 'SyncData'; $nativeCalls = Calls $nativeSync
    Require ($nativeCalls -match 'Dictionary`2.*::TryGetValue' -and $nativeCalls -match 'Dictionary`2.*::Add') 'Local store no longer uses expected key lookup/save contract.'
    $instructions = @($nativeSync.Body.Instructions)
    $lookup = @($instructions | Where-Object { $_.OpCode.Name -eq 'callvirt' -and $_.Operand.Name -eq 'TryGetValue' })
    Require ($lookup.Count -eq 1) 'Expected one native key lookup.'
    $branch = $lookup[0].Next
    Require ($branch.OpCode.Name -in @('brfalse','brfalse.s') -and $branch.Operand.OpCode.Name -eq 'ldc.i4.0' -and $branch.Operand.Next.OpCode.Name -eq 'ret') 'Missing-key branch is not false.'
    Require ($instructions[-3].OpCode.Name -eq 'ret' -and $instructions[-4].OpCode.Name -eq 'ldc.i4.1') 'Native successful load no longer returns true.'
    Require (@($instructions | Where-Object { $_.OpCode.Name -eq 'unbox.any' }).Count -eq 1) 'Native typed load changed; recheck wrong-type failures.'

    $xml = [xml][IO.File]::ReadAllText((Join-Path $root 'Module/GUI/Extensions/PartyOverview.xml'))
    Require ($xml.SelectNodes('//*[@Text="@ConfigurationStatusText"]').Count -eq 1) 'Recovery status not bound in overview.'
    $overview = $gameAssembly.MainModule.Types | Where-Object { $_.Name -eq 'PartyOverviewViewModel' }
    Require (@($overview.Properties | Where-Object { $_.Name -eq 'ConfigurationStatusText' -and @($_.CustomAttributes | Where-Object { $_.AttributeType.FullName -eq 'TaleWorlds.Library.DataSourceProperty' }).Count }).Count -eq 1) 'Recovery status property is not exported.'
    Write-Output 'PASS: string-only per-session persistence, typed native missing-key contract, permanent allocation capture, lazy serialization, cleanup and recovery binding. Metadata only; real saves/runtime remain unverified.'
}
finally {
    if ($gameAssembly) { $gameAssembly.Dispose() }
    if ($core) { $core.Dispose() }
    if ($campaign) { $campaign.Dispose() }
}
