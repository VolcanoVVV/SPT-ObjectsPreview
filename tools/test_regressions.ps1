#Requires -Version 7.0
param(
    [ValidateSet('Debug', 'Release')][string]$Configuration = 'Debug',
    [string]$GamePath = 'V:\EFToffline\EFToffline - 4.1debug'
)
$ErrorActionPreference = 'Stop'
$project = Split-Path $PSScriptRoot -Parent
$dll = Join-Path $project "bin/$Configuration/Volcano-ObjectsPreview/Volcano-ObjectsPreview.dll"
$managed = Join-Path $GamePath 'EscapeFromTarkov_Data/Managed'
$core = Join-Path $GamePath 'BepInEx/core'
$sptPlugins = Join-Path $GamePath 'BepInEx/plugins/spt'
# Run in a fresh pwsh process per configuration; assemblies cannot be replaced in place.
$resolver = [ResolveEventHandler]{
    param($sender, $eventArgs)
    $name = ([Reflection.AssemblyName]::new($eventArgs.Name)).Name + '.dll'
    foreach ($directory in @($managed, $core, $sptPlugins)) {
        $candidate = Join-Path $directory $name
        if (Test-Path -LiteralPath $candidate) { return [Reflection.Assembly]::LoadFrom($candidate) }
    }
    return $null
}.GetNewClosure()
[AppDomain]::CurrentDomain.add_AssemblyResolve($resolver)
foreach ($name in @('UnityEngine.CoreModule', 'UnityEngine.UI', 'Unity.TextMeshPro', 'Comfort', 'Comfort.Unity', 'Assembly-CSharp')) {
    [void][Reflection.Assembly]::LoadFrom((Join-Path $managed "$name.dll"))
}
[void][Reflection.Assembly]::LoadFrom((Join-Path $core 'BepInEx.dll'))
$assembly = [Reflection.Assembly]::LoadFrom($dll)
$flags = [Reflection.BindingFlags]'Public,NonPublic,Static,Instance'
$script:passed = 0
function Check($condition, [string]$message) {
    if (-not $condition) { throw "FAIL: $message" }
    $script:passed++
}
function GetInternalType([string]$name) { return $assembly.GetType("ObjectsPreview.$name", $true) }
function Call([string]$type, [string]$method, [object[]]$arguments) {
    try { return ,(GetInternalType $type).GetMethod($method, $flags).Invoke($null, $arguments) }
    catch { throw "$type.$method ($($arguments.Count) arguments): $_" }
}
function Field($object, [string]$name) {
    return ,$object.GetType().GetField($name, $flags).GetValue($object)
}
function Property($object, [string]$name) {
    return ,$object.GetType().GetProperty($name, $flags).GetValue($object)
}
function SetField($object, [string]$name, $value) {
    $object.GetType().GetField($name, $flags).SetValue($object, $value)
}
function NewInternal([string]$name) { return [Activator]::CreateInstance((GetInternalType $name), $true) }
function Strings([string[]]$values) { return ,[Collections.Generic.List[string]]::new($values) }

try {
    Check ($assembly.GetName().Name -eq 'Volcano-ObjectsPreview') 'client assembly uses the public 1.0 filename'
    Check ($assembly.GetName().Version.ToString() -eq '1.0.0.0') 'client assembly reports version 1.0.0'
    $clientProjectSource = Get-Content -Raw (Join-Path $project 'ObjectsPreview.csproj')
    Check ($clientProjectSource.Contains('BepInEx\plugins\Volcano-ObjectsPreview') -and
        $clientProjectSource.Contains('<AssemblyName>Volcano-ObjectsPreview</AssemblyName>')) 'client build and deployment names are synchronized'
    $deploymentSource = Get-Content -Raw (Join-Path $project 'tools/build_and_deploy.ps1')
    Check ($deploymentSource.Contains('legacy-client-directory') -and
        $deploymentSource.Contains('customGuideSource')) 'folder migration backs up the legacy client and preserves custom guides'
    $knownConditionTypes = @(
        'CounterCreator','CompleteCondition','Kills','Shots','FindItem','HandoverItem',
        'WeaponAssembly','SellItemToTrader','VisitPlace','LeaveItemAtLocation','PlaceBeacon',
        'LaunchFlare','ExitName','ExitStatus','Quest','Skill','Level','PrestigeLevel',
        'TraderLoyalty','TraderStanding','HideoutArea','GlobalVariableValue','ArenaGameMode',
        'ArenaMatchPlace','ArenaPlayerInTeamPlace','UnderArtilleryFire','Location','InZone',
        'Equipment','HealthEffect','HealthBuff','Time','UseItem'
    )
    foreach ($typeName in $knownConditionTypes) {
        Check (Call 'Conditions.ConditionTemplateRegistry' 'IsKnownType' @($typeName)) "condition template registered: $typeName"
    }
    $classifierSource = Get-Content -Raw (Join-Path $project 'Conditions/ObjectiveClassifier.cs')
    $dynamicMapSource = (Get-Content -Raw (Join-Path $project 'Integrations/DynamicMapsBridge*.cs')) -join [Environment]::NewLine
    $staticLocationSource = Get-Content -Raw (Join-Path $project 'Integrations/StaticObjectiveLocationProvider.cs')
    Check (-not ($classifierSource + $dynamicMapSource + $staticLocationSource).Contains('.ChildConditions')) 'quest traversal avoids broken SPT ChildConditions reflection property'
    $controllerSource = (Get-Content -Raw (Join-Path $project 'UI/ObjectivePreviewController*.cs')) -join [Environment]::NewLine
    Check ($controllerSource.Contains('BuildComposedTooltip')) 'non-combat tooltip presentation passes through composition layer'

    $compositionModel = NewInternal 'Models.ObjectivePreviewModel'
    $composition = NewInternal 'Models.ObjectiveConditionComposition'
    $roleType = GetInternalType 'Models.ObjectiveConditionRole'
    $rootNode = NewInternal 'Models.ObjectiveConditionNode'
    SetField $rootNode 'DisplayName' '复合目标'
    SetField $rootNode 'IsKnown' $true
    SetField $rootNode 'IsStructural' $true
    SetField $composition 'Root' $rootNode
    (Field $composition 'CompletionNodes').Add($rootNode)
    foreach ($fixture in @(
        @('装备限制','Equipment',60),
        @('地图','Location',50),
        @('击杀','Primary',30)
    )) {
        $node = NewInternal 'Models.ObjectiveConditionNode'
        SetField $node 'DisplayName' $fixture[0]
        SetField $node 'Role' ([Enum]::Parse($roleType, $fixture[1]))
        SetField $node 'Priority' ([int]$fixture[2])
        (Field $composition 'CompletionNodes').Add($node)
    }
    $dependencyNode = NewInternal 'Models.ObjectiveConditionNode'
    SetField $dependencyNode 'DisplayName' '前置目标'
    SetField $dependencyNode 'Role' ([Enum]::Parse($roleType, 'Dependency'))
    (Field $composition 'VisibilityNodes').Add($dependencyNode)
    (Field $composition 'UnknownConditionTypes').Add('ModCustomRule')
    SetField $compositionModel 'Composition' $composition
    $settingsType = GetInternalType 'Settings'
    New-Item -ItemType Directory -Force -Path (Join-Path $project "obj/tests") | Out-Null
    $testConfig = [BepInEx.Configuration.ConfigFile]::new((Join-Path $project "obj/tests/tooltip-settings-$Configuration.cfg"), $false)
    $testConfig.SaveOnConfigSet = $false
    [void](Call 'Settings' 'Bind' (,$testConfig))
    $showCombination = $settingsType.GetField('ShowTooltipCombination', $flags).GetValue($null)
    $showDependencies = $settingsType.GetField('ShowTooltipDependencies', $flags).GetValue($null)
    Check (-not $showCombination.Value -and -not $showDependencies.Value) 'tooltip combination and unlock settings default off'
    $hiddenSummary = Call 'UI.ObjectiveCompositionFormatter' 'BuildPriorityBlock' @($compositionModel)
    Check (-not $hiddenSummary.Contains('条件组合') -and -not $hiddenSummary.Contains('解锁条件')) 'default tooltip hides both optional summaries'
    Check ($hiddenSummary.Contains('ModCustomRule')) 'optional switches do not hide unknown condition warnings'
    $showCombination.Value = $true
    $combinationOnly = Call 'UI.ObjectiveCompositionFormatter' 'BuildPriorityBlock' @($compositionModel)
    Check ($combinationOnly.Contains('条件组合') -and -not $combinationOnly.Contains('解锁条件')) 'combination setting operates independently'
    $showCombination.Value = $false
    $showDependencies.Value = $true
    $dependenciesOnly = Call 'UI.ObjectiveCompositionFormatter' 'BuildPriorityBlock' @($compositionModel)
    Check (-not $dependenciesOnly.Contains('条件组合') -and $dependenciesOnly.Contains('解锁条件')) 'unlock setting operates independently'
    $showCombination.Value = $true
    $compositionText = Call 'UI.ObjectiveCompositionFormatter' 'BuildPriorityBlock' @($compositionModel)
    Check ($compositionText.Contains('击杀 + 地图 + 装备限制')) 'composition summary sorts reusable condition templates by information priority'
    Check ($compositionText.Contains('解锁条件') -and $compositionText.Contains('ModCustomRule')) 'dependencies and unknown mod conditions remain visible'

    $showCombination.Value = $false
    $showDependencies.Value = $false

    # All six game enum names and their serialized forms must preserve strictness.
    $symbols = @{ Less='<'; LessOrEqual='≤'; More='>'; MoreOrEqual='≥'; Equal='='; NotEqual='≠'; '<'='<'; '<='='≤'; '>'='>'; '>='='≥'; '='='='; '=='='='; '!='='≠' }
    foreach ($entry in $symbols.GetEnumerator()) {
        $actual = Call 'UI.StatusObjectiveFormatter' 'CompareSymbol' @($entry.Key)
        Check ($actual -ceq ($entry.Value + ' ')) "status/combat comparison $($entry.Key)"
        $actual = Call 'UI.ProgressObjectiveResolver' 'CompareSymbol' @($entry.Key)
        Check ($actual -ceq $entry.Value) "progress comparison $($entry.Key)"
    }

    $obdolbos2 = Call 'UI.StatusObjectiveFormatter' 'LocalizeBuff' @('Buffs_Obdolbos2')
    Check ($obdolbos2 -ne 'Buffs_Obdolbos2' -and $obdolbos2.Contains('Obdolbos 2')) 'vanilla Obdolbos 2 buff is localized'
    Check ((Call 'UI.StatusObjectiveFormatter' 'LocalizeBuff' @('Buffs_ModOnly')) -eq 'Buffs_ModOnly') 'unknown mod buff remains untouched'

    foreach ($areaText in @(
        'Eliminate ex-USEC traitors around the water treatment plant',
        '在污水厂附近消灭叛徒',
        '在废水处理厂周围消灭叛徒'
    )) {
        Check (Call 'Conditions.ObjectiveClassifier' 'DescriptionMentionsSpecificArea' @($areaText)) "specific-area prose detected: $areaText"
    }
    Check (-not (Call 'Conditions.ObjectiveClassifier' 'DescriptionMentionsSpecificArea' @('Eliminate Rogues on Lighthouse'))) 'whole-map combat prose is not treated as an unstructured area'

    $questPreview = NewInternal 'Models.QuestObjectivePreview'
    (Field $questPreview 'RequiredStatuses').Add('Started')
    $constraint = Call 'UI.QuestObjectiveResolver' 'BuildConstraintExplanation' @($questPreview)
    Check ($constraint.Contains('维持“进行中”') -and $constraint.Contains('完成或失败')) 'Started-only linked quest explains the failure boundary'

    $failure = NewInternal 'Models.QuestFailurePreview'
    $rule = NewInternal 'Models.QuestFailureRulePreview'
    $ruleKind = GetInternalType 'Models.QuestFailureRuleKind'
    SetField $rule 'Kind' ([Enum]::Parse($ruleKind, 'Kill'))
    SetField $rule 'RequiredCount' 1
    SetField $rule 'Target' 'Savage'
    (Field $rule 'SavageRoles').Add('bossTagilla')
    (Field $failure 'Rules').Add($rule)
    $failureText = Call 'UI.QuestFailureFormatter' 'Build' @($failure, (Strings @('factory4_day')))
    Check ($failureText.Contains('任务失败条件') -and $failureText.Contains('Tagilla')) 'kill-based quest failure is shown generically'

    $combatTooltipSource = Get-Content -Raw (Join-Path $project 'UI/CombatObjectiveTooltip.cs')
    Check (-not $combatTooltipSource.Contains('StatusVisual')) 'status body diagram was removed from combat carousel'
    Check (-not $combatTooltipSource.Contains('model.Status.BodyParts.Count == 0')) 'body-part metadata no longer suppresses native status icon'
    Check ($combatTooltipSource.Contains('CreateInlineStatusIcons')) 'combat details attach native effect icons'
    $itemIconCacheSource = Get-Content -Raw (Join-Path $project 'UI/ItemIconCache.cs')
    Check ($itemIconCacheSource.Contains('PriorityTemplates') -and
        $itemIconCacheSource.Contains('SelectNextRequest')) 'item icon camera remains serial but promotes visible tooltip requests'
    Check (-not $itemIconCacheSource.Contains('SemaphoreSlim')) 'item icon priority is decided before entering the shared camera renderer'
    Check ($combatTooltipSource.Contains('PrefetchNextWeaponPage') -and
        $combatTooltipSource.Contains('ItemIconCache.Request(templateIds[index], null, false)')) 'combat tooltip prefetches the next weapon page without UI callbacks'
    Check ($combatTooltipSource.Contains('_weaponFallbacks')) 'weapon cells retain readable fallback names while sprites render'
    Check (-not (Call 'UI.CombatObjectiveTooltip' 'CanAdvanceWeaponPage' @($false, [float]1, [float]0, [float]5))) 'an unresolved weapon page is held before its load deadline'
    Check (Call 'UI.CombatObjectiveTooltip' 'CanAdvanceWeaponPage' @($true, [float]2, [float]1, [float]5)) 'a ready weapon page advances after its display interval'
    Check (Call 'UI.CombatObjectiveTooltip' 'CanAdvanceWeaponPage' @($false, [float]6, [float]10, [float]5)) 'a failed weapon page cannot stop the carousel forever'

    Check (-not (Call 'UI.CombatObjectiveTooltip' 'CanAdvanceWeaponPage' @($true, [float]8, [float]9, [float]8))) 'late loaded page still receives its full reading interval'
    $pageLoad = NewInternal 'UI.TooltipPageLoadState'
    function PageCall([string]$method, [object[]]$arguments) {
        return $pageLoad.GetType().GetMethod($method, $flags).Invoke($pageLoad, $arguments)
    }
    $version = PageCall 'Begin' @([int]4, [float]0, [float]1.5)
    Check (-not (PageCall 'CanAdvance' @([float]2))) 'four-slot page waits while icons are unresolved'
    1..3 | ForEach-Object { [void](PageCall 'Complete' @([int]$version, [float]1, [float]1.5)) }
    Check (-not (PageCall 'CanAdvance' @([float]7))) 'partially loaded page does not rotate early'
    [void](PageCall 'Complete' @([int]$version, [float]7.9, [float]1.5))
    Check (-not (PageCall 'CanAdvance' @([float]8.1))) 'load timeout does not override full reading time once ready'
    Check (PageCall 'CanAdvance' @([float]9.5)) 'fully loaded page eventually advances'
    $nextVersion = PageCall 'Begin' @([int]1, [float]10, [float]1.5)
    [void](PageCall 'Complete' @([int]$version, [float]10, [float]1.5))
    Check (-not (PageCall 'CanAdvance' @([float]12))) 'stale callback cannot complete a new page'
    Check (PageCall 'CanAdvance' @([float]18)) 'unresolved page advances at bounded timeout'
    [void](PageCall 'Complete' @([int]$nextVersion, [float]18, [float]1.5))
    [void](PageCall 'Complete' @([int]$nextVersion, [float]30, [float]1.5))
    Check (PageCall 'CanAdvance' @([float]20)) 'duplicate completion cannot extend reading time'
    [void](PageCall 'Begin' @([int]0, [float]0, [float]10))
    Check (-not (PageCall 'CanAdvance' @([float]8))) 'cached page respects long configured rotation interval'
    Check (PageCall 'CanAdvance' @([float]10)) 'cached page advances at configured interval'

    $itemRequirement = [EFT.Quests.ConditionHandoverItem]::new()
    $itemRequirement.maxDurability = 100
    Check ([string]::IsNullOrEmpty((Call 'UI.ItemRequirementFormatter' 'Build' @($itemRequirement, $false)))) 'default item condition does not add noise'
    $itemRequirement.minDurability = 90
    $itemRequirement.dogtagLevel = 25
    $itemRequirement.isEncoded = $true
    $itemText = Call 'UI.ItemRequirementFormatter' 'Build' @($itemRequirement, $true)
    Check ($itemText.Contains('90%–100%') -and $itemText.Contains('≥ 25') -and $itemText.Contains('已编码')) 'explicit durability, dogtag and encoding requirements are visible'
    $itemRequirement.isEncoded = $false
    Check ((Call 'UI.ItemRequirementFormatter' 'Build' @($itemRequirement, $true)).Contains('未编码')) 'recodable targets also expose required unencoded state'
    $itemRequirement.minDurability = 0
    $itemRequirement.maxDurability = 15
    Check ((Call 'UI.ItemRequirementFormatter' 'Build' @($itemRequirement, $false)).Contains('0%–15%')) 'low durability requirement preserves upper bound'
    $itemRequirement.maxDurability = 0
    Check (-not (Call 'UI.ItemRequirementFormatter' 'Build' @($itemRequirement, $false)).Contains('剩余资源')) 'disabled zero durability range is not invented as a restriction'

    $useRule = NewInternal 'Models.QuestFailureRulePreview'
    SetField $useRule 'Kind' ([Enum]::Parse($ruleKind, 'UseItem'))
    SetField $useRule 'RequiredCount' 3
    $useFailure = NewInternal 'Models.QuestFailurePreview'
    (Field $useFailure 'Rules').Add($useRule)
    Check ((Call 'UI.QuestFailureFormatter' 'Build' @($useFailure, (Strings @()))).Contains('累计 3 次')) 'use-item failure threshold is not incorrectly described as one use'

    # Direction matters, even when both map names occur in the objective.
    $routes = @(
        @('使用转移功能从森林转移到储备站', 'Woods', 'RezervBase', 'Reserve', 'Woods'),
        @('从森林转移至储备站', 'Woods', 'RezervBase', 'Reserve', 'Woods'),
        @('使用转移功能从街区转移到立交桥（在单次战局中）', 'TarkovStreets', 'Interchange', 'Interchange', 'Streets of Tarkov'),
        @('Transit from Ground Zero to Streets of Tarkov', 'Sandbox', 'TarkovStreets', 'Streets of Tarkov', 'Ground Zero'),
        @('Use the transit from The Lab to Streets of Tarkov', 'laboratory', 'TarkovStreets', 'Streets of Tarkov', 'The Lab'),
        @('使用立交桥的转移功能前往塔科夫街区', 'Interchange', 'TarkovStreets', '塔科夫街区', '立交桥'),
        @('Use the transit system on Interchange to reach Streets of Tarkov', 'Interchange', 'TarkovStreets', 'Streets of Tarkov', 'Interchange'),
        @('Воспользуйтесь переходом на Развязке, чтобы попасть на Улицы Таркова', 'Interchange', 'TarkovStreets', 'Улицы Таркова', 'Развязке'),
        @('Совершить переход из Леса в Резерв', 'Woods', 'RezervBase', 'Reserve', 'Woods')
    )
    foreach ($route in $routes) {
        $arguments = [object[]]@($route[0], $null, $null)
        $result = Call 'Conditions.ObjectiveClassifier' 'TryGetTransitRouteMaps' $arguments
        Check ($result -and $arguments[1].Count -eq 1 -and $arguments[1][0] -eq $route[1]) "departure: $($route[0])"
        Check ($arguments[2].Count -eq 1 -and $arguments[2][0] -eq $route[2]) "destination: $($route[0])"
        Check (Call 'Integrations.DynamicMapsBridge' 'TransitMarkerMatchesDescription' @("Transit to $($route[3])", $route[0])) "forward marker: $($route[0])"
        Check (-not (Call 'Integrations.DynamicMapsBridge' 'TransitMarkerMatchesDescription' @("Transit to $($route[4])", $route[0]))) "reverse marker rejected: $($route[0])"
    }
    foreach ($description in @('在森林生存并撤离', 'Survive on Woods or Reserve', '从森林或海关转移到储备站')) {
        Check (-not (Call 'Integrations.DynamicMapsBridge' 'TransitMarkerMatchesDescription' @('Transit to Reserve', $description))) "ambiguous/non-transit text: $description"
    }
    Check (Call 'Integrations.DynamicMapsBridge' 'ShouldIncludeOrdinaryExtractionMarkers' (,(Strings @('Survived','Transit')))) 'mixed Survived + Transit objective keeps ordinary extraction carousel'
    Check (-not (Call 'Integrations.DynamicMapsBridge' 'ShouldIncludeOrdinaryExtractionMarkers' (,(Strings @('Transit'))))) 'Transit-only objective does not show unrelated ordinary extracts'
    Check (Call 'Integrations.DynamicMapsBridge' 'ShouldIncludeOrdinaryExtractionMarkers' (,(Strings @()))) 'ExitName objective without status still collects ordinary extracts'

    foreach ($factoryCase in @(
        @('Eliminate PMCs during day on Factory', 'factory4_day'),
        @('Eliminate PMCs during night on Factory', 'factory4_night'),
        @('在白天于工厂消灭PMC', 'factory4_day'),
        @('在夜晚于工厂消灭PMC', 'factory4_night'),
        @('Убить ЧВК днём на Заводе', 'factory4_day'),
        @('Убить ЧВК ночью на Заводе', 'factory4_night')
    )) {
        Check ((Call 'Conditions.ObjectiveClassifier' 'FactoryMapFromDescription' @($factoryCase[0])) -eq $factoryCase[1]) "Factory time variant: $($factoryCase[0])"
    }
    Check ((Call 'Conditions.ObjectiveClassifier' 'MapInternalNameFromQuestLocation' @('55f2d3fd4bdc2d5f408b4567')) -eq 'factory4_day') 'day Factory location GUID remains day'
    Check ((Call 'Conditions.ObjectiveClassifier' 'MapInternalNameFromQuestLocation' @('59fc81d786f774390775787e')) -eq 'factory4_night') 'night Factory location GUID remains night'
    Check ((Call 'Integrations.DynamicMapsBridge' 'ResolveMapDisplayName' @('factory4_day')).Contains('白天')) 'day Factory display is qualified'
    Check ((Call 'Integrations.DynamicMapsBridge' 'ResolveMapDisplayName' @('factory4_night')).Contains('夜间')) 'night Factory display is qualified'

    # Localized prose is only a fallback/augmentation for structured map data.
    # Building names and exclusions must not become positive map requirements.
    foreach ($case in @(
        @('在海关的工厂厂房内击杀任意目标', @('bigmap')),
        @('在除工厂外的任意地点击杀目标', @()),
        @('在工厂除外的任意地点击杀目标', @()),
        @('Eliminate targets on every location except Factory', @()),
        @('Eliminate targets in the Factory building on Customs', @('bigmap')),
        @('在海关、工厂或森林击杀目标', @('bigmap','factory4_day','Woods'))
    )) {
        $maps = [Collections.Generic.List[string]]::new()
        [void](Call 'Conditions.ObjectiveClassifier' 'AddMapInternalNamesFromDescription' @($case[0], $maps))
        Check ($maps.Count -eq $case[1].Count) "map prose count: $($case[0])"
        foreach ($expectedMap in $case[1]) {
            Check ($maps.Contains($expectedMap)) "map prose includes $expectedMap`: $($case[0])"
        }
    }

    # Spatial objectives resolve structured constraints before zone metadata, then labelled prose.
    foreach ($case in @(
        @('在森林找到坠毁的飞机', @(), @(), @('any'), @('Woods'), $true),
        @('Find the crash site on Woods', @(), @(), @('any'), @('Woods'), $true),
        @('在森林找到目标', @('bigmap'), @('Woods'), @('any'), @('bigmap'), $false),
        @('在森林找到目标', @(), @('Shoreline'), @('any'), @('Shoreline'), $false),
        @('找到目标', @(), @(), @('any'), @(), $false),
        @('找到目标', @(), @(), @('Woods'), @('Woods'), $false),
        @('在除工厂外的任意地点找到目标', @(), @(), @('any'), @(), $false),
        @('在森林找到目标', @('mod_custom_map'), @(), @('any'), @('mod_custom_map'), $false)
    )) {
        $maps = Strings $case[3]
        $inferred = Call 'Conditions.SpatialObjectiveResolver' 'ResolveMaps' @(
            $case[0], (Strings $case[1]), (Strings $case[2]), $maps)
        Check ($inferred -eq $case[5] -and ($maps -join '|') -eq ($case[4] -join '|')) "spatial map precedence: $($case[0]) / $($case[1]) / $($case[2])"
    }
    $visit = [EFT.Quests.ConditionVisitPlace]::new()
    $visit.target = 'generic_visit_zone'
    $visitZones = Call 'Conditions.SpatialObjectiveResolver' 'GetZoneIds' @($visit)
    Check ($visitZones.Count -eq 1 -and $visitZones[0] -eq 'generic_visit_zone') 'VisitPlace string target is a zone ID'
    $inZone = [EFT.Quests.ConditionInZone]::new()
    $inZone.zoneIds = @('generic_area_zone','generic_visit_zone')
    $itemTarget = [EFT.Quests.ConditionHandoverItem]::new()
    $itemTarget.target = @('generic_item_template')
    Check ((Call 'Conditions.SpatialObjectiveResolver' 'GetZoneIds' @($itemTarget)).Count -eq 0) 'item template targets never become spatial zone IDs'
    Check ((Call 'Conditions.SpatialObjectiveResolver' 'GetZoneIds' @($inZone)).Count -eq 2) 'InZone retains all zone candidates'
    $spatialCounter = [EFT.Quests.ConditionCounterCreator]::new()
    $spatialCounter.Conditions = [EFT.Quests.ConditionCollection]::new()
    $spatialCounter.Conditions.Add($visit)
    $spatialCounter.Conditions.Add($inZone)
    $spatialCounter.Conditions.Add($itemTarget)
    $spatialCounter.Conditions.Add($spatialCounter)
    $visibilityZone = [EFT.Quests.ConditionVisitPlace]::new()
    $visibilityZone.target = 'visibility_dependency_zone'
    $spatialCounter.VisibilityConditions = @($visibilityZone)
    $nestedZones = Call 'Conditions.SpatialObjectiveResolver' 'GetZoneIds' @($spatialCounter)
    Check ($nestedZones.Count -eq 2 -and $nestedZones[0] -eq 'generic_visit_zone') 'nested counter deduplicates zone IDs, ignores item targets and terminates cycles'
    Check (-not $nestedZones.Contains('visibility_dependency_zone')) 'visibility requirements are not confused with completion locations'
    Check (Call 'Integrations.AreaGeometryProvider' 'MapMatches' @('Woods', (Strings @('any')))) 'task-wide any does not suppress known zone coordinates'
    Check (-not (Call 'Integrations.AreaGeometryProvider' 'MapMatches' @('Shoreline', (Strings @('any','Woods'))))) 'any alongside a specific map does not broaden the objective'

    # Inject only in-memory cache records. No live BepInEx cache or user data is read/written.
    $provider = GetInternalType 'Integrations.AreaGeometryProvider'
    $provider.GetField('_loaded', $flags).SetValue($null, $true)
    $records = $provider.GetField('Records', $flags).GetValue($null)
    $locationsType = GetInternalType 'Integrations.StaticObjectiveLocationProvider'
    $locationsType.GetField('_loaded', $flags).SetValue($null, $true)
    $locations = $locationsType.GetField('LocationsByZone', $flags).GetValue($null)
    function AddLearned($zone, $map, [float]$height) {
        $record = NewInternal 'Integrations.AreaGeometryProvider+AreaRecord'
        $record.ZoneId = $zone; $record.MapInternalName = $map
        $record.CenterY = $height; $record.Exact = $true
        $shape = NewInternal 'Integrations.AreaGeometryProvider+ShapeRecord'
        foreach ($xy in @(@(0,0), @(10,0), @(0,10))) {
            $point = NewInternal 'Integrations.AreaGeometryProvider+PointRecord'
            $point.X = $xy[0]; $point.Z = $xy[1]; $shape.Points.Add($point)
        }
        $record.Shapes.Add($shape)
        $records["$map|$zone"] = $record
        return $record
    }
    function AddLocation($zone, $map, [float]$x) {
        $location = NewInternal 'Integrations.StaticObjectiveLocation'
        $location.GetType().GetProperty('MapInternalName', $flags).SetValue($location, $map)
        $vectorType = [UnityEngine.Vector3]
        $vector = [Activator]::CreateInstance($vectorType, [object[]]@($x, [float]100, [float]5))
        $location.GetType().GetProperty('MapPosition', $flags).SetValue($location, $vector)
        if (-not $locations.ContainsKey($zone)) {
            $listType = [Collections.Generic.List``1].MakeGenericType((GetInternalType 'Integrations.StaticObjectiveLocation'))
            $locations[$zone] = [Activator]::CreateInstance($listType)
        }
        $locations[$zone].Add($location)
    }
    $first = AddLearned 'zone1' 'Interchange' 5
    foreach ($i in 1..7) { AddLocation "zone$i" 'Interchange' ($i * 100) }
    $zones = Strings @(1..7 | ForEach-Object { "zone$_" })
    $areas = Call 'Integrations.AreaGeometryProvider' 'BuildResolvedPreviews' @($zones, (Strings @('Interchange')))
    Check ($areas.Count -eq 1) 'partial cache stays on one map'
    $area = $areas[0]
    Check ((Field $area 'Shapes').Count -eq 7) 'one cached plus six static zones all drawn'
    Check ((Field $area 'ZoneCount') -eq 7 -and -not (Field $area 'IsExact')) 'partial cache count and precision'
    Check ((Field $area 'DisplaySource') -eq '精确 1 区域 · 近似 6 区域') 'mixed precision caption'

    [void](AddLearned 'zone1' 'Woods' 25)
    [void](AddLearned 'generic_visit_zone' 'Woods' 12)
    $classifiedVisit = Call 'Conditions.ObjectiveClassifier' 'Classify' @($null, $visit)
    Check ((Field $classifiedVisit 'Kind').ToString() -eq 'Map' -and
        (Field $classifiedVisit 'MapInternalNames').Contains('Woods') -and
        -not (Field $classifiedVisit 'LocationMapInferred')) 'actual VisitPlace classification derives a reliable map from learned geometry'
    $positionArgs = [object[]]@($null, $visit, (Strings @('any')), $null, $null)
    Check (Call 'Integrations.DynamicMapsBridge' 'TryResolvePositions' $positionArgs) 'map navigation resolves a catalog-free VisitPlace from persisted geometry'
    Check ($positionArgs[3].Count -eq 1 -and (Property $positionArgs[3][0] 'MapInternalName') -eq 'Woods') 'learned navigation retains the zone map instead of the quest any placeholder'
    AddLocation 'generic_visit_zone' 'Woods' 100
    AddLocation 'generic_visit_zone' 'Woods' 200
    $positionArgs = [object[]]@($null, $visit, (Strings @('Woods')), $null, $null)
    Check ((Call 'Integrations.DynamicMapsBridge' 'TryResolvePositions' $positionArgs) -and
        $positionArgs[3].Count -eq 2 -and (Property $positionArgs[3][0] 'MapPosition').x -eq 100) 'existing static candidates keep their individual positions instead of becoming an area centroid'
    $knownMaps = Strings @()
    [void](Call 'Integrations.AreaGeometryProvider' 'AddKnownMaps' @((Strings @('zone1')), $knownMaps))
    Check ($knownMaps.Count -eq 2 -and $knownMaps.Contains('Woods') -and $knownMaps.Contains('Interchange')) 'learned zone map lookup preserves multiple maps'
    $areas = Call 'Integrations.AreaGeometryProvider' 'BuildResolvedPreviews' @((Strings @('zone1')), (Strings @()))
    Check ($areas.Count -eq 2) 'same zone on different maps yields two previews'
    foreach ($area in $areas) { Check ((Field $area 'Shapes').Count -eq 1) 'no coordinates mixed between maps' }
    $areas = Call 'Integrations.AreaGeometryProvider' 'BuildResolvedPreviews' @($zones, (Strings @('Shoreline')))
    Check ($areas.Count -eq 0) 'do not fall back to a mismatched map'
    $areas = Call 'Integrations.AreaGeometryProvider' 'BuildResolvedPreviews' @((Strings @('zone1','missing','zone1')), (Strings @('Interchange')))
    Check ((Field $areas[0] 'ZoneCount') -eq 1) 'duplicate zones counted once'
    Check ((Field $areas[0] 'DisplaySource').Contains('另有 1 区域暂无位置')) 'unresolved zones disclosed'
    $second = AddLearned 'height-test' 'Interchange' 15
    Check (-not (Call 'Integrations.AreaGeometryProvider' 'GeometryEquals' @($first, $second))) 'height-only change invalidates learned geometry'
    $second.CenterY = 5
    Check (Call 'Integrations.AreaGeometryProvider' 'GeometryEquals' @($first, $second)) 'unchanged geometry remains equal'
    $first.Shapes.Clear()
    $areas = Call 'Integrations.AreaGeometryProvider' 'BuildResolvedPreviews' @((Strings @('zone1')), (Strings @('Interchange')))
    Check ((Field $areas[0] 'Shapes').Count -eq 1 -and -not (Field $areas[0] 'IsExact')) 'empty learned geometry falls back to static location'
    Check ((Field $areas[0] 'MapCenter').z -eq 5) 'fallback preserves world height in map-space z'

    # Cross-check shipped Chinese/English transit strings against the local SPT database.
    $database = Join-Path $GamePath 'SPT_Runtime/SPT_Data/database'
    $samples = @{
        '66ab970848ddbe9d4a0c49ab' = @('Woods','RezervBase')
        '66aa61663aa37705c502427c' = @('TarkovStreets','Interchange')
        '66aa5be8035c6a410dc570b2' = @('Sandbox','TarkovStreets')
        '66aa74571e5e199ecd094f1b' = @('bigmap','factory4_day')
    }
    foreach ($language in @('ch','en')) {
        $locale = Get-Content -LiteralPath (Join-Path $database "locales/global/$language.json") -Raw | ConvertFrom-Json -AsHashtable
        foreach ($sample in $samples.GetEnumerator()) {
            $arguments = [object[]]@($locale[$sample.Key], $null, $null)
            $result = Call 'Conditions.ObjectiveClassifier' 'TryGetTransitRouteMaps' $arguments
            Check ($result -and $arguments[1][0] -eq $sample.Value[0] -and $arguments[2][0] -eq $sample.Value[1]) "local $language transit objective $($sample.Key)"
        }
    }

    # A late old-generation callback must not remove the newer in-flight request.
    $icons = GetInternalType 'UI.KillIconResolver'
    $icons.GetField('_generation', $flags).SetValue($null, 10)
    $inflight = $icons.GetField('RequestsInFlight', $flags).GetValue($null)
    [void]$inflight.Add('test-icon')
    [void](Call 'UI.KillIconResolver' 'OnIconLoaded' @('test-icon', $null, 9))
    Check ($inflight.Contains('test-icon')) 'old icon callback leaves new request intact'
    # Uninitialized managed shell: rejected before touching any Unity native object.
    $controller = [Runtime.Serialization.FormatterServices]::GetUninitializedObject((GetInternalType 'UI.ObjectivePreviewController'))
    SetField $controller '_bindVersion' 2
    $combatRenderer = Property $controller 'CombatView'
    $itemRenderer = Property $controller 'ItemView'
    SetField $combatRenderer '_killIconPending' $true
    $combatRenderer.GetType().GetMethod('OnKillIconLoaded', $flags).Invoke($combatRenderer, @($null, 1))
    Check (Field $combatRenderer '_killIconPending') 'rebound controller rejects late previous binding'

    # Linked quest rows for the same trader must join one avatar request instead
    # of racing several GetAvatar calls and leaving some rows on a text fallback.
    $progressResolver = GetInternalType 'UI.ProgressObjectiveResolver'
    $avatarRequests = $progressResolver.GetField('TraderIconRequests', $flags).GetValue($null)
    $callbackList = [Activator]::CreateInstance($avatarRequests.GetType().GetGenericArguments()[1])
    $callback = [Action[UnityEngine.Sprite]]{ param($sprite) }
    $callbackList.Add($callback)
    $avatarRequests['test-trader'] = $callbackList
    $traderPreview = NewInternal 'Models.ProgressObjectivePreview'
    SetField $traderPreview 'Kind' ([Enum]::Parse((GetInternalType 'Models.ProgressObjectiveKind'), 'TraderStanding'))
    SetField $traderPreview 'TargetId' 'test-trader'
    [void](Call 'UI.ProgressObjectiveResolver' 'RequestTraderIcon' @($traderPreview, $callback))
    Check ($avatarRequests['test-trader'].Count -eq 2) 'same-trader avatar requests are coalesced'
    [void](Call 'UI.ProgressObjectiveResolver' 'Shutdown' @())
    Check ($avatarRequests.Count -eq 0) 'trader avatar cache and waiters are cleared on shutdown'

    # Kill objectives rotate a body-part diagram only when the condition actually
    # restricts the fatal hit location. Shot keeps its existing body-first layout.
    $combatModel = NewInternal 'Models.ObjectivePreviewModel'
    $combatPreview = NewInternal 'Models.CombatObjectivePreview'
    SetField $combatModel 'Combat' $combatPreview
    SetField $combatModel 'Kind' ([Enum]::Parse((GetInternalType 'Models.ObjectivePreviewKind'), 'Kill'))
    Check (-not (Call 'UI.BodyPartDiagramFactory' 'HasKillBodyPartRequirement' @($combatModel))) 'unrestricted kill does not add body diagram rotation'
    (Field $combatPreview 'BodyParts').Add('Head')
    Check (Call 'UI.BodyPartDiagramFactory' 'HasKillBodyPartRequirement' @($combatModel)) 'headshot kill adds body diagram rotation'
    $fallbackParts = Call 'UI.BodyPartDiagramFactory' 'GetFallbackParts' @()
    Check ($fallbackParts.Count -eq 7) 'body diagram fallback is available before the battle HUD has loaded'
    Check (($fallbackParts | Where-Object { (Property $_ 'Name') -eq 'Head' }).Count -eq 1) 'fallback body diagram contains a distinct head hit region'
    SetField $combatModel 'Kind' ([Enum]::Parse((GetInternalType 'Models.ObjectivePreviewKind'), 'Shot'))
    Check (-not (Call 'UI.BodyPartDiagramFactory' 'HasKillBodyPartRequirement' @($combatModel))) 'shot retains its dedicated body-first presentation'

    # Server metadata overlays third-party quest maps and WTT zone transforms, but
    # remains optional and does not touch the on-disk client fallback catalog.
    [void](Call 'Integrations.ServerMetadataProvider' 'BeginLoad' @())
    $serverProviderType = GetInternalType 'Integrations.ServerMetadataProvider'
    Check ($serverProviderType.GetField('_started', $flags).GetValue($null)) 'server metadata loading is enabled at plugin startup'
    Check (-not $serverProviderType.GetField('_loading', $flags).GetValue($null)) 'initial server request is deferred until the SPT backend URL exists'
    $serverJson = '{"schemaVersion":1,"componentVersion":"test","quests":[{"id":"third-party-quest","map":"bigmap"}],"zones":[{"id":"third-party-zone","map":"bigmap","objectiveIds":["third-party-objective"],"position":{"x":10,"y":5,"z":20},"rotation":{"x":0,"y":45,"z":0},"scale":{"x":4,"y":2,"z":8},"groups":[{"position":{"x":30,"y":6,"z":40},"rotation":{"x":0,"y":0,"z":0},"scale":{"x":6,"y":2,"z":10}}]}]}'
    Check (Call 'Integrations.ServerMetadataProvider' 'ApplyJson' @($serverJson)) 'server metadata schema is accepted'
    $zoneCatalog = $provider.GetField('KnownZoneIds', $flags).GetValue($null)
    $provider.GetField('_currentWorldCaptured', $flags).SetValue($null, $true)
    $catalogJson = $serverJson.Replace('"schemaVersion":1', '"schemaVersion":1,"locationZoneIds":["uncatalogued_visit_zone","uncatalogued_visit_zone",null,""]')
    Check (Call 'Integrations.ServerMetadataProvider' 'ApplyJson' @($catalogJson)) 'new optional zone catalog is accepted with no geometry'
    Check ($zoneCatalog.Contains('uncatalogued_visit_zone') -and -not $zoneCatalog.Contains('')) 'metadata registers only valid zone IDs for later scene capture'
    Check (-not $provider.GetField('_currentWorldCaptured', $flags).GetValue($null)) 'late new zone IDs rearm the one-time scene scan'
    $provider.GetField('_currentWorldCaptured', $flags).SetValue($null, $true)
    [void](Call 'Integrations.ServerMetadataProvider' 'ApplyJson' @($catalogJson))
    Check ($provider.GetField('_currentWorldCaptured', $flags).GetValue($null)) 'duplicate zone catalog does not trigger repeated scene scans'
    $staleGeneration = [int]$serverProviderType.GetField('_generation', $flags).GetValue($null) - 1
    Check (-not (Call 'Integrations.ServerMetadataProvider' 'ApplyJsonGeneration' @(
        '{"schemaVersion":1,"locationZoneIds":["stale_visit_zone"]}', $staleGeneration))) 'stale metadata generation is rejected'
    Check (-not $zoneCatalog.Contains('stale_visit_zone')) 'stale metadata cannot contaminate the zone catalog'
    Check (Call 'Integrations.ServerMetadataProvider' 'ApplyJson' @($serverJson)) 'older server envelopes without zone catalog remain compatible'
    $serverMaps = [Collections.Generic.List[string]]::new()
    [void](Call 'Integrations.ServerMetadataProvider' 'AddQuestMaps' @('third-party-quest', $serverMaps))
    Check ($serverMaps.Count -eq 1 -and $serverMaps[0] -eq 'bigmap') 'server quest map supplements the client model'
    $revision = (GetInternalType 'Integrations.ServerMetadataProvider').GetProperty('Revision', $flags).GetValue($null)
    $zoneArguments = [object[]]@(([int]$revision - 1), 0, $null)
    Check (Call 'Integrations.ServerMetadataProvider' 'TryGetZonesAfter' $zoneArguments) 'server zone snapshot is revisioned'
    Check ($zoneArguments[2].Count -eq 1 -and (Property $zoneArguments[2][0] 'Id') -eq 'third-party-zone') 'server zone ID survives transport parsing'
    Check ([Math]::Abs((Property (Property $zoneArguments[2][0] 'Position') 'Z') - 20) -lt 0.001) 'server zone world transform survives transport parsing'
    Check ((Property $zoneArguments[2][0] 'Groups').Count -eq 1) 'grouped server zone transforms survive transport parsing'
    $serverLocationArguments = [object[]]@((Strings @('third-party-zone')), $null)
    Check (Call 'Integrations.StaticObjectiveLocationProvider' 'TryGetLocationsByZoneIds' $serverLocationArguments) 'server zone is merged into the out-of-raid location index'
    Check ($serverLocationArguments[1].Count -eq 2) 'primary and grouped server zone positions both enter the client index'
    $serverObjectiveLocations = $locationsType.GetField('ServerLocationsByObjective', $flags).GetValue($null)
    Check ($serverObjectiveLocations.ContainsKey('third-party-objective') -and $serverObjectiveLocations['third-party-objective'].Count -eq 2) 'server objective ID directly indexes its out-of-raid zone positions'
    $serverLocation = $serverLocationArguments[1][0]
    Check ((Property $serverLocation 'MapInternalName') -eq 'bigmap') 'server zone retains its canonical map in the client index'
    $serverMapPosition = Property $serverLocation 'MapPosition'
    Check ([Math]::Abs($serverMapPosition.x - 10) -lt 0.001 -and
        [Math]::Abs($serverMapPosition.y - 20) -lt 0.001 -and
        [Math]::Abs($serverMapPosition.z - 5) -lt 0.001) 'server world xyz converts to Dynamic Maps xzy order'
    [void](Call 'Integrations.AreaGeometryProvider' 'MergeServerZoneGeometry' @())
    $serverArea = $records['bigmap|third-party-zone']
    Check ($null -ne $serverArea -and (Property $serverArea 'Exact')) 'server box transform becomes exact client area geometry'
    Check ((Property $serverArea 'Shapes').Count -eq 2 -and (Property (Property $serverArea 'Shapes')[0] 'Points').Count -eq 4) 'primary and grouped server boxes produce four-corner map outlines'

    # Guide merging uses an in-memory index and leaves all files untouched.
    $guideType = GetInternalType 'Integrations.ObjectiveGuideProvider'
    [void](Call 'Integrations.ObjectiveGuideProvider' 'EnsureLoaded' @())
    foreach ($json in @(
        '{"questId":"regression-quest","title":"任务后备","description":"后备说明"}',
        '{"questId":"regression-quest","conditionId":"append","title":"精确说明","steps":["步骤一"]}',
        '{"questId":"regression-quest","conditionId":"replace","description":"替换说明","replaceOriginal":true}'
    )) {
        [void](Call 'Integrations.ObjectiveGuideProvider' 'ReadEntry' (,[Newtonsoft.Json.Linq.JObject]::Parse($json)))
    }
    foreach ($id in @('append','replace','fallback')) {
        $model = NewInternal 'Models.ObjectivePreviewModel'
        SetField $model 'QuestId' 'regression-quest'
        SetField $model 'ConditionId' $id
        SetField $model 'Description' '原始任务说明'
        [void](Call 'Integrations.ObjectiveGuideProvider' 'Apply' @($model))
        $description = Field $model 'Description'
        switch ($id) {
            'append' { Check ($description.Contains('原始任务说明') -and $description.Contains('步骤一') -and -not $description.Contains('任务后备')) 'precise guide append and steps' }
            'replace' { Check ($description -eq '替换说明') 'guide replaces original text' }
            'fallback' { Check ($description.Contains('原始任务说明') -and $description.Contains('任务后备')) 'quest-level guide fallback' }
        }
        SetField $controller '_model' $model
        $suffix = $itemRenderer.GetType().GetMethod('ItemDescriptionSuffix', $flags).Invoke($itemRenderer, @())
        Check ($suffix -eq ("`n`n" + $description)) "item/assembly description output: $id"
    }
    # Use .NET Framework for the real Harmony logger's old/new positive control.
    $warningOutput = Join-Path $project "obj/tests/$Configuration"
    New-Item -ItemType Directory -Path $warningOutput -Force | Out-Null
    $warningExe = Join-Path $warningOutput 'ArtilleryWarningRegression.exe'
    & (Join-Path $env:WINDIR 'Microsoft.NET/Framework64/v4.0.30319/csc.exe') /nologo /target:exe "/out:$warningExe" "/reference:$core/0Harmony.dll" (Join-Path $PSScriptRoot 'ArtilleryWarningRegression.cs')
    if ($LASTEXITCODE -ne 0) { throw 'Warning regression compilation failed' }
    # Only the isolated .NET Framework test runner needs to load game references from a mapped drive.
    '<configuration><runtime><loadFromRemoteSources enabled="true"/></runtime></configuration>' |
        Set-Content -LiteralPath "$warningExe.config" -Encoding utf8
    & $warningExe $GamePath $dll
    Check ($LASTEXITCODE -eq 0) 'old/new Harmony warning regression under .NET Framework'
        $zoneType = [CommonAssets.Scripts.ArtilleryShelling.ArtilleryShellingZone]
        $zone = [Runtime.Serialization.FormatterServices]::GetUninitializedObject($zoneType)
        $zone.UsedInPlanedShelling = $true
        $zone.Rotate = 35
        foreach ($member in @('UsedInPlanedShelling','Rotate','Center','GridStep','Points')) {
            $expected = $zoneType.GetField($member).GetValue($zone)
            $actual = Call 'Integrations.ArtilleryAreaProvider' 'ReadMember' @($zone, $member)
            Check ($actual.Equals($expected)) "read actual artillery field $member"
        }
        $entry = [Collections.Generic.KeyValuePair[string,string]]::new('map','configuration')
        Check ((Call 'Integrations.ArtilleryAreaProvider' 'ReadMember' @($entry, 'Key')) -eq 'map') 'dictionary entry property remains supported'
    Add-Type -TypeDefinition @'
public class ReflectionBaseFixture { private string Hidden { get { return "base"; } } }
public class ReflectionFixture : ReflectionBaseFixture {
    public string Failure { get { throw new System.InvalidOperationException("read failed"); } }
}
'@
    $fixture = [ReflectionFixture]::new()
    Check ((Call 'Integrations.ArtilleryAreaProvider' 'ReadMember' @($fixture, 'Hidden')) -eq 'base') 'inherited private property supported'
    $failed = $false
    try { [void](Call 'Integrations.ArtilleryAreaProvider' 'ReadMember' @($fixture, 'Failure')) } catch { $failed = $true }
    Check $failed 'real getter failures still propagate to provider logging'

    $normalized = Call 'Integrations.WeaponBuildLauncher' 'NormalizeRequiredParts' (,(Strings @(' partA ','parta','', $null,'partB')))
    Check ($normalized.Count -eq 2 -and $normalized[0] -eq 'partA' -and $normalized[1] -eq 'partB') 'recipe duplicates and empty IDs do not inflate diagnosis counts'
    $report = NewInternal 'Models.WeaponBuildReport'
    SetField $report 'RequiredCount' 5
    SetField $report 'InstalledCount' 1
    $reasons = @('无法创建配件','未找到兼容槽位','兼容槽位被另一必需配件占用','安装被拒绝')
    foreach ($value in 0..3) {
        $issue = NewInternal 'Models.WeaponBuildIssue'
        SetField $issue 'TemplateId' "part$value"
        SetField $issue 'Kind' ([Enum]::ToObject((GetInternalType 'Models.WeaponBuildIssueKind'), $value))
        (Field $report 'Issues').Add($issue)
    }
    $localize = [Func[string,string]]{ param($id) "配件名称-$id" }
    $diagnosis = $report.GetType().GetMethod('Format', $flags).Invoke($report, @($localize))
    Check ($diagnosis.Contains('推荐预览配件：1/5')) 'diagnosis includes installed/required counts'
    foreach ($reason in $reasons) { Check ($diagnosis.Contains($reason)) "diagnosis distinguishes $reason" }
    Check ($diagnosis.Contains('配件名称-part0') -and $diagnosis.Contains('能否提交仍以任务条件检查为准')) 'diagnosis localizes part names and explains scope'
    SetField $itemRenderer '_weaponBuildReport' $report
    $suffix = $itemRenderer.GetType().GetMethod('WeaponBuildDiagnosticsSuffix', $flags).Invoke($itemRenderer, @())
    Check ($suffix.Contains('推荐预览配件：1/5')) 'controller includes report in item and gear tooltips'
    (Field $report 'Issues').Clear()
    SetField $report 'InstalledCount' 5
    $diagnosis = $report.GetType().GetMethod('Format', $flags).Invoke($report, @($null))
    Check ($diagnosis.Contains('5/5') -and -not $diagnosis.Contains('未装入推荐预览')) 'complete preview has no spurious failure list'
    SetField $report 'Failure' '枪体预设不可用于组装'
    $diagnosis = $report.GetType().GetMethod('Format', $flags).Invoke($report, @($null))
    Check ($diagnosis.Contains('生成失败') -and $diagnosis.Contains('默认武器预览') -and -not $diagnosis.Contains('5/5')) 'fatal preview failure cannot appear as successful assembly'
    Add-Type -TypeDefinition @'
public class ExtractionMapFixture {
    public string[] MapInternalNames { get; set; }
    public object[] StaticMarkers { get; set; }
}
public class ExtractionMarkerFixture {
    public string Category { get; set; }
    public string Text { get; set; }
    public object Position { get; set; }
}
'@
    function ExitMarker([string]$name, [float]$x, [string]$category = 'Extract') {
        $marker = [ExtractionMarkerFixture]::new()
        $marker.Category = $category; $marker.Text = $name
        $marker.Position = [UnityEngine.Vector3]::new($x, [float]100, [float]7)
        return $marker
    }
    $map = [ExtractionMapFixture]::new()
    $map.MapInternalNames = @('bigmap')
    $map.StaticMarkers = @((ExitMarker 'Dorms V-Ex' 10), (ExitMarker 'ZB-1011' 20),
        (ExitMarker 'Transit to Woods' 30 'Transit'), (ExitMarker 'Duplicate position' 20),
        (ExitMarker 'Invalid' ([float]::NaN)), (ExitMarker '' 40))
    $otherMap = [ExtractionMapFixture]::new()
    $otherMap.MapInternalNames = @('Woods')
    $otherMap.StaticMarkers = @((ExitMarker 'Dorms V-Ex' 50))
    $definitions = [object[]]@($map, $otherMap)
    $points = Call 'Integrations.ExtractionPreviewProvider' 'Collect' @($definitions, (Strings @('bigmap')), (Strings @()))
    Check ($points.Count -eq 2) 'map-only extraction includes distinct finite named extracts, excludes transit and duplicates'
    Check ((Field $points[0] 'Name') -eq 'Dorms V-Ex' -and (Field $points[1] 'Name') -eq 'ZB-1011') 'extraction carousel order is stable'
    $specified = Call 'Integrations.ExtractionPreviewProvider' 'Collect' @($definitions, (Strings @('bigmap')), (Strings @('dorms v-ex')))
    Check ($specified.Count -eq 1 -and (Field $specified[0] 'MapInternalName') -eq 'bigmap') 'specified exit cannot leak matches from another map'
    $missing = Call 'Integrations.ExtractionPreviewProvider' 'Collect' @($definitions, (Strings @('bigmap')), (Strings @('unknown-exit')))
    Check ($missing.Count -eq 0) 'unmatched specified exit must not display all exits'
    $qualifiedMap = [ExtractionMapFixture]::new()
    $qualifiedMap.MapInternalNames = @('Sandbox')
    $qualifiedMap.StaticMarkers = @((ExitMarker '北门（载具撤离点）' 60))
    $proseMatched = Call 'Integrations.ExtractionPreviewProvider' 'CollectWithDescription' @(
        [object[]]@($qualifiedMap), (Strings @('Sandbox')), (Strings @('unknown_mod_exit')), '从北门撤离')
    Check ($proseMatched.Count -eq 1) 'unknown mod exit IDs match the localized marker stem in objective prose'
    $empty = Call 'Integrations.ExtractionPreviewProvider' 'Collect' @($definitions, (Strings @()), (Strings @()))
    Check ($empty.Count -eq 0) 'unknown map does not display every map in catalog'
    $multiple = Call 'Integrations.ExtractionPreviewProvider' 'Collect' @($definitions, (Strings @('bigmap','Woods')), (Strings @()))
    Check ($multiple.Count -eq 3) 'multi-map objective preserves each map identity'
    $variant = [ExtractionMapFixture]::new()
    $variant.MapInternalNames = @('bigmap'); $variant.StaticMarkers = @((ExitMarker 'Other map source' 900))
    $dedup = Call 'Integrations.ExtractionPreviewProvider' 'Collect' @([object[]]@($map,$variant), (Strings @('bigmap')), (Strings @()))
    Check ($dedup.Count -eq 2) 'alternate definitions do not mix incompatible coordinate sources'
    $markerArea = Call 'UI.AreaMapPreviewFactory' 'CreateExtractionMarker' (,$specified[0])
    Check ((Field $markerArea 'Kind').ToString() -eq 'ExtractionPoint') 'point is labeled as extraction marker rather than collider boundary'
    Check ((Field $markerArea 'MapCenter').z -eq 7 -and (Field $markerArea 'MapCenter').x -eq 10) 'extraction marker preserves position and floor height'
    $shape = (Field $markerArea 'Shapes')[0]
    Check ((Field $shape 'Points').Count -eq 24) 'point marker has round outline'
    $rotated = Call 'UI.AreaMapPreviewFactory' 'Rotate' @([UnityEngine.Vector2]::new(10,20), [float]90)
    Check ([Math]::Abs($rotated.x + 20) -lt 0.001 -and [Math]::Abs($rotated.y - 10) -lt 0.001) 'shared map rotation keeps marker and crop center aligned'
    $mapPath = Join-Path $GamePath 'BepInEx/plugins/mpstark-dynamicmaps/Maps/Customs_TarkovDev/Customs_TarkovDev.jsonc'
    $mapData = Get-Content -LiteralPath $mapPath -Raw | ConvertFrom-Json
    $realMap = [ExtractionMapFixture]::new()
    $realMap.MapInternalNames = $mapData.MapInternalNames
    $realMap.StaticMarkers = @($mapData.StaticMarkers | ForEach-Object {
        $m = ExitMarker $_.Text ([float]$_.Position.x) $_.Category
        $m.Position = [UnityEngine.Vector3]::new([float]$_.Position.x,[float]$_.Position.y,[float]$_.Position.z)
        $m
    })
    $realPoints = Call 'Integrations.ExtractionPreviewProvider' 'Collect' @([object[]]@( $realMap ), (Strings @('bigmap')), (Strings @()))
    Check ($realPoints.Count -gt 1) 'shipped Customs map produces carousel candidates'
    $flare = Call 'Integrations.ExtractionPreviewProvider' 'Collect' @([object[]]@( $realMap ), (Strings @('bigmap')), (Strings @('customs_sniper_exit')))
    Check ($flare.Count -eq 1 -and
        (Call 'Integrations.DynamicMapsBridge' 'AnyExitMatchesMarker' @((Strings @('customs_sniper_exit')), (Field $flare[0] 'Name')))) 'real localized Customs flare exit ID resolves to its map marker'
    $groundZeroPath = Join-Path $GamePath 'BepInEx/plugins/mpstark-dynamicmaps/Maps/GroundZero_TarkovDev/GroundZero_TarkovDev.jsonc'
    $groundZeroData = Get-Content -LiteralPath $groundZeroPath -Raw | ConvertFrom-Json
    $groundZeroMap = [ExtractionMapFixture]::new()
    $groundZeroMap.MapInternalNames = $groundZeroData.MapInternalNames
    $groundZeroMap.StaticMarkers = @($groundZeroData.StaticMarkers | ForEach-Object {
        $m = ExitMarker $_.Text ([float]$_.Position.x) $_.Category
        $m.Position = [UnityEngine.Vector3]::new([float]$_.Position.x,[float]$_.Position.y,[float]$_.Position.z)
        $m
    })
    $emercom = Call 'Integrations.ExtractionPreviewProvider' 'CollectWithDescription' @(
        [object[]]@($groundZeroMap), (Strings @('Sandbox')), (Strings @('EMERCOM 检查站')), '从EMERCOM检查点离开市中心')
    Check ($emercom.Count -eq 1 -and (Field $emercom[0] 'Name').Contains('Emercom')) 'real Ground Zero EMERCOM marker matches the localized exit name'
    $locationKind = [Enum]::Parse((GetInternalType 'Integrations.ObjectiveAreaKind'), 'LocationPoint')
    $locationArea = Call 'UI.AreaMapPreviewFactory' 'CreatePointMarker' @($specified[0], $locationKind)
    Check ((Field $locationArea 'Kind').ToString() -eq 'LocationPoint') 'general location marker is distinct from extract and collider'
    Check ((Field $locationArea 'MapCenter').Equals((Field $specified[0] 'MapPosition')) -and
        (Field $locationArea 'MapInternalName') -eq 'bigmap') 'general map preview preserves coordinates, floor and map'

    # Exercise the supported cell sizes, both extreme pivots, and two independent buttons.
    foreach ($cellSize in @(30,32,46,72)) {
        $size = Call 'UI.ObjectiveButtonLayout' 'ButtonSize' @([float]$cellSize)
        Check ($size -ge 22 -and $size -le 28 -and $size -le $cellSize) "auxiliary button stays within row height at size $cellSize"
        foreach ($pivotValue in @(0,0.5,1)) {
            $position = [UnityEngine.Vector2]::new(100,50)
            $dimensions = [UnityEngine.Vector2]::new($cellSize,$cellSize)
            $pivot = [UnityEngine.Vector2]::new($pivotValue,$pivotValue)
            $near = Call 'UI.ObjectiveButtonLayout' 'SideButtonCenter' @($position,$dimensions,$pivot,$size,0)
            $far = Call 'UI.ObjectiveButtonLayout' 'SideButtonCenter' @($position,$dimensions,$pivot,$size,1)
            $left = $position.x - $cellSize * $pivotValue
            Check ([Math]::Abs($left - ($near.x + $size/2) - 4) -lt 0.001 -and
                [Math]::Abs(($near.x - $size/2) - ($far.x + $size/2) - 4) -lt 0.001) "map/build/item have separate hit rectangles at size $cellSize pivot $pivotValue"
            $bottom = $position.y - $cellSize * $pivotValue
            Check ($near.y - $size/2 -ge $bottom -and $near.y + $size/2 -le $bottom + $cellSize -and
                $far.y -eq $near.y) "buttons cannot protrude into previous row at size $cellSize pivot $pivotValue"
        }
    }

    # Stale exit/disable events must return before closing Unity tooltips or invoking old hover cleanup.
    $inputType = GetInternalType 'UI.ObjectiveCellInput'
    $oldInput = [Runtime.Serialization.FormatterServices]::GetUninitializedObject($inputType)
    $currentInput = [Runtime.Serialization.FormatterServices]::GetUninitializedObject($inputType)
    $ownerField = $inputType.GetField('_tooltipOwner', $flags)
    $ownerField.SetValue($null, $currentInput)
    SetField $oldInput '_pointerExit' ([Action]{ throw 'Stale tooltip cleanup must not run' })
    try {
        $inputType.GetMethod('OnPointerExit', $flags).Invoke($oldInput, @( $null ))
        Check ([object]::ReferenceEquals($ownerField.GetValue($null), $currentInput)) 'old pointer exit preserves current tooltip owner'
        $inputType.GetMethod('OnDisable', $flags).Invoke($oldInput, @())
        Check ([object]::ReferenceEquals($ownerField.GetValue($null), $currentInput)) 'old pooled input disable preserves current tooltip owner'
        $inputType.GetMethod('OnDestroy', $flags).Invoke($oldInput, @())
        Check ([object]::ReferenceEquals($ownerField.GetValue($null), $currentInput)) 'old input destruction preserves current tooltip owner'
        Check (Call 'UI.ObjectiveCellInput' 'ReleaseTooltipOwner' @($currentInput)) 'current tooltip owner can release its tooltip'
        Check ($null -eq $ownerField.GetValue($null)) 'released tooltip does not retain a pooled row'
    } finally { $ownerField.SetValue($null, $null) }
    Write-Output "PASS: $script:passed assertions ($Configuration). Native UI/navigation still requires in-game regression."
} finally {
    [AppDomain]::CurrentDomain.remove_AssemblyResolve($resolver)
}

