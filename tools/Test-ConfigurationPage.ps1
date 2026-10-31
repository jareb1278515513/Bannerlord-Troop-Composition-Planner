<# Validates the separate configuration screen and scoped movie bindings. Never launches the game. #>
[CmdletBinding()]
param([Parameter(Mandatory=$true)][string]$GameRoot,[ValidateSet('Debug','Release')][string]$Configuration='Release',[string]$CecilPath)
$ErrorActionPreference='Stop'
$root=[IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
if(-not $CecilPath){$CecilPath=Join-Path $GameRoot 'Modules/Bannerlord.Harmony/bin/Win64_Shipping_Client/Mono.Cecil.dll'}
Add-Type -Path $CecilPath
$assembly=[Mono.Cecil.AssemblyDefinition]::ReadAssembly((Join-Path $root "Source/TroopCompositionPlanner.Game/bin/$Configuration/TroopCompositionPlanner.Game.dll"))
function Require($condition,$message){if(-not $condition){throw $message}}
function Instructions($type,$name){return (($type.Methods | Where-Object {$_.Name -eq $name -and $_.HasBody} | ForEach-Object {$_.Body.Instructions | ForEach-Object { [string]$_.Operand }}) -join "`n")}
try {
    $editor=$assembly.MainModule.Types | Where-Object Name -eq 'PresetEditorViewModel'
    $screen=$assembly.MainModule.Types | Where-Object Name -eq 'ConfigurationScreen'
    Require ($screen.BaseType.FullName -eq 'System.Object') 'Configuration must not push a standalone native ScreenBase.'
    $pump=Instructions $screen 'Pump'
    Require ($pump -match 'LoadMovie' -and $pump -match 'TcpConfiguration' -and $pump -match 'SetInputRestrictions' -and $pump -match 'AddLayer') 'Deferred layer setup missing.'
    $close=Instructions $screen 'CloseFromEditor'
    Require ($close -match 'RequestClose' -and $close -notmatch 'ReleaseMovie|RemoveLayer') 'UI callback must only queue close.'
    $release=Instructions $screen 'Release'
    Require ($release -match 'ReleaseMovie' -and $release -match 'ResetInputRestrictions' -and $release -match 'RemoveLayer' -and $release -match 'get_IsFinalized') 'Layer cleanup must guard already-finalized native objects.'
    $allEditor=($editor.Methods | Where-Object HasBody | ForEach-Object {$_.Body.Instructions | ForEach-Object {[string]$_.Operand}}) -join "`n"
    Require ($allEditor -match 'ConfigurationLayerHost::RequestOpen' -and $allEditor -match 'BeginPresetEdit' -and $allEditor -match 'TryCommitPresetEdit') 'Page bypasses deferred lifecycle/transactions.'
    foreach ($type in $assembly.MainModule.Types) {
        $body=($type.Methods | Where-Object HasBody | ForEach-Object {$_.Body.Instructions | ForEach-Object {[string]$_.Operand}}) -join "`n"
        Require ($body -notmatch 'ScreenManager::(PushScreen|PopScreen|CleanAndPushScreen|ReplaceTopScreen)') 'Mod must not desynchronize the campaign screen stack.'
    }
    $uiHostType=$assembly.MainModule.Types | Where-Object Name -eq 'PlannerUiHost'
    Require ((Instructions $uiHostType 'Tick') -match 'ConfigurationLayerHost::Tick') 'Deferred host is not pumped by the application UI tick.'
    $tick=Instructions $editor 'Tick'
    Require ($tick -match 'TroopSearchOperation::Advance' -and $tick -notmatch 'AllocationValidationOperation|TrainingEditorViewModel') 'Search must remain staged and manual training jobs must be absent.'
    Require ($tick -notmatch 'TryReadMainParty|TryReadPartyScreen|CompositionCalculator|ConfigurationCodec|UpgradeTreeAnalyzer::.ctor') 'Stable page work performs full game work.'
    Require ($tick -match 'IsSelectableSoldier') 'Search catalog must filter non-soldier NPCs before adding entries.'
    $soldierFilter=Instructions $editor 'IsSelectableSoldier'
    foreach($getter in @('get_IsHero','get_IsTemplate','get_IsChildTemplate','get_IsSoldier','get_Occupation')) { Require ($soldierFilter -match $getter) 'Soldier catalog filter is missing native eligibility checks.' }
    foreach($name in @('BuildTargetRows','BuildSearchRows','BuildPresetRows')){
        $body=Instructions $editor $name
        Require ($body -match 'get_VisibleCount' -and $body -match 'get_Start') 'Rows must be limited to the current page.'
    }
    Require ((Instructions $editor 'ExecuteCancel') -match '::Close') 'Cancel must stay usable during validation.'

    [xml]$xml=Get-Content -LiteralPath (Join-Path $root 'Module/GUI/Prefabs/TcpConfiguration.xml') -Raw -Encoding UTF8
    function Check-Node($node,$scope){
        $current=$scope
        if($node.HasAttribute('DataSource')){
            $binding=$node.GetAttribute('DataSource'); Require ($binding -match '^\{(TargetRows|SearchRows|PresetRows)\}$') 'Unexpected movie data source.'
            $name=$Matches[1]; $p=$scope.Properties | Where-Object Name -ceq $name
            Require ($p -and @($p.CustomAttributes | Where-Object {$_.AttributeType.Name -eq 'DataSourceProperty'}).Count) 'Missing nested binding metadata.'
            $type=$p.PropertyType.GenericArguments[0].FullName
            $current=$assembly.MainModule.Types | Where-Object FullName -ceq $type
            Require ($node.SelectNodes('./ItemTemplate').Count -eq 1) 'List needs one item template.'
        }
        foreach($a in $node.Attributes){
            if($a.Value.StartsWith('@')){
                $p=$current.Properties | Where-Object {$_.Name -ceq $a.Value.Substring(1) -and @($_.CustomAttributes | Where-Object {$_.AttributeType.Name -eq 'DataSourceProperty'}).Count}
                Require $p ('Unbound property '+$a.Value+' on '+$current.Name)
                if($node.Name -eq 'EditableTextWidget' -and $a.Name -eq 'Text'){Require ($p.SetMethod.IsPublic) 'Text input is not writable.'}
            }
            if($a.Name.StartsWith('Command.')){Require (@($current.Methods | Where-Object {$_.IsPublic -and $_.Name -ceq $a.Value -and $_.Parameters.Count -eq 0}).Count -eq 1) 'Unbound movie command.'}
        }
        foreach($child in $node.SelectNodes('./*')){Check-Node $child $current}
    }
    Check-Node $xml.DocumentElement $editor
    Require ($xml.SelectNodes('//*[@Command.Click="ExecuteTraining" or @Command.Click="ExecuteTrainingMode" or @DataSource="{Training}"]').Count -eq 0) 'Manual training controls must be removed.'
    foreach($binding in @('@CapacityText','@PercentageText')) {
        Require ($xml.SelectNodes('//BrushWidget[@Brush="SaveLoad.Search.Button"]/Children/EditableTextWidget[@Text="'+$binding+'" and @IsFocusable="true" and @DoNotAcceptEvents="false"]').Count -eq 1) 'Numeric inputs need a visible native frame and focus.'
    }
    Require ($xml.SelectNodes('//ListPanel[@DataSource="{SearchRows}"]/ItemTemplate/ButtonWidget[@Command.Click="ExecuteSelect"]').Count -eq 1) 'Search results must be directly selectable.'
    Require ($xml.SelectNodes('//ListPanel[@DataSource="{TargetRows}"]//EditableTextWidget[@Text="@PercentageText"]').Count -eq 1) 'Ratios must be editable per target row.'
    Require ($xml.SelectNodes('//EditableTextWidget[@Text="@QueryText" and @MaxLength="128"]').Count -eq 1) 'Name search input missing.'
    $searchInput=$xml.SelectSingleNode('//BrushWidget[@Id="TroopSearchInput" and @Brush="SaveLoad.Search.Button" and @SuggestedHeight="55"]/Children/EditableTextWidget[@Id="TroopSearchText"]')
    Require ($searchInput -and $searchInput.WidthSizePolicy -eq 'StretchToParent' -and $searchInput.HeightSizePolicy -eq 'StretchToParent') 'Search must use the native visible input frame with a full-size editable child.'
    Require ($searchInput.DefaultSearchText -ceq '@SearchPlaceholderText' -and $searchInput.Text -ceq '@QueryText' -and $searchInput.IsEnabled -ceq '@IsEditable') 'Search placeholder/edit binding missing.'
    Require ($searchInput.IsFocusable -ceq 'true' -and $searchInput.DoNotAcceptEvents -ceq 'false') 'Search must accept clicks and focus.'
    foreach($margin in @('MarginLeft','MarginRight','MarginTop','MarginBottom')) { Require ($searchInput.GetAttribute($margin) -ceq '10') 'Search input must keep native text/cursor padding.' }
    $textCatalog=$assembly.MainModule.Types | Where-Object Name -eq 'PlannerText'
    $catalogInstructions=Instructions $textCatalog '.cctor'
    Require ($catalogInstructions -match '选择兵种' -and $catalogInstructions -notmatch '[▾▼]') 'Dropdown label must not contain unsupported arrow glyphs.'
    Require ($xml.SelectNodes('//*[@Command.Click="ExecuteNextTarget" or @Command.Click="ExecuteNextMatch"]').Count -eq 0) 'One-at-a-time troop navigation must not return.'
    Require ($xml.SelectNodes('//ListPanel[@DataSource="{PresetRows}"]/ItemTemplate/ButtonWidget[@Command.Click="ExecuteSelect"]').Count -eq 1) 'Presets must be directly selectable by name.'
    Require ($xml.SelectNodes('//*[@Command.Click="ExecutePresetList"]').Count -eq 1 -and $xml.SelectNodes('//*[@Command.Click="ExecuteNextPreset"]').Count -eq 0) 'Preset selection must not require cycling.'
    $nameInput=$xml.SelectSingleNode('//BrushWidget[@Id="PresetNameInput" and @Brush="SaveLoad.Search.Button"]/Children/EditableTextWidget[@Text="@NameText"]')
    Require ($nameInput -and $nameInput.IsFocusable -ceq 'true' -and $nameInput.DoNotAcceptEvents -ceq 'false' -and $nameInput.DefaultSearchText -ceq '@NameLabel') 'Preset rename needs a visible focusable native input.'
    $selectionMethods=@($editor.Methods) + @($editor.NestedTypes | ForEach-Object { $_.Methods })
    $selectionBody=($selectionMethods | Where-Object HasBody | ForEach-Object { $_.Body.Instructions | ForEach-Object { [string]$_.Operand } }) -join "`n"
    Require ($selectionBody -match 'PresetEditingModel::TrySelect\(System.String') 'Preset choice must use the transactional stable-id model entry.'
    Require ($xml.SelectNodes('//*[@Command.Click="ExecuteCancel" and @IsEnabled]').Count -eq 0) 'Cancel cannot be disabled during validation.'
    Require ($xml.SelectNodes('//*[@AcceptDrop or @Command.Drop]').Count -eq 0) 'Configuration must not accept troop transfers.'
    Write-Output 'PASS: deferred full-page layer, unchanged native screen stack, native framed inputs, bounded lists, scoped bindings and atomic configuration transactions; manual training controls absent. Actual rendering/input remain unverified.'
} finally {$assembly.Dispose()}
