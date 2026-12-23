#Requires -Version 7.0
param(
    [ValidateSet('Debug', 'Release')][string]$Configuration = 'Debug',
    [string]$GamePath = 'V:\EFToffline\EFToffline - 4.1debug'
)
$ErrorActionPreference = 'Stop'
$project = Split-Path $PSScriptRoot -Parent
$serverProjectSource = Get-Content -LiteralPath (Join-Path $project 'ServerMod/ObjectsPreview.Server/ObjectsPreview.Server.csproj') -Raw
$runtime = Join-Path $GamePath 'SPT_Runtime'
$wtt = Join-Path $runtime 'user/mods/WTT-ServerCommonLib'
$eternal = Join-Path $runtime 'user/mods/EternalCycleServer'
$dotnetSdk = Join-Path (Split-Path (Get-Command dotnet).Source) ('sdk/' + (& dotnet --version))
$be = [Reflection.AssemblyName]::GetAssemblyName((Join-Path $runtime 'SPTarkov.Server.Core.dll')).Version.Major -eq 5
$target = if ($be) { 'BE/' } else { '' }
$serverDll = Join-Path $project "ServerMod/ObjectsPreview.Server/bin/$target$Configuration/net10.0/Volcano-ObjectsPreview.Server.dll"
$resolver = [ResolveEventHandler]{
    param($sender, $eventArgs)
    $name = ([Reflection.AssemblyName]::new($eventArgs.Name)).Name + '.dll'
    foreach ($directory in @($runtime, $wtt, $eternal, $dotnetSdk, (Split-Path $serverDll -Parent))) {
        $candidate = Join-Path $directory $name
        if (Test-Path -LiteralPath $candidate) { return [Reflection.Assembly]::LoadFrom($candidate) }
    }
    return $null
}.GetNewClosure()
[AppDomain]::CurrentDomain.add_AssemblyResolve($resolver)
$script:passed = 0
function Check($condition, [string]$message) {
    if (-not $condition) { throw "FAIL: $message" }
    $script:passed++
}

try {
    Check ($serverProjectSource.Contains('LegacyServerModOutput') -and
        $serverProjectSource.Contains('Volcano-ObjectsPreview')) 'deployment removes the exact legacy duplicate assembly'
    [void][Reflection.Assembly]::LoadFrom((Join-Path $runtime 'SPTarkov.DI.dll'))
    $core = [Reflection.Assembly]::LoadFrom((Join-Path $runtime 'SPTarkov.Server.Core.dll'))
    $wttAssembly = if (Test-Path (Join-Path $wtt 'WTT-ServerCommonLib.dll')) { [Reflection.Assembly]::LoadFrom((Join-Path $wtt 'WTT-ServerCommonLib.dll')) }
    $eternalAssembly = if (Test-Path (Join-Path $eternal 'EternalCycleServer.dll')) { [Reflection.Assembly]::LoadFrom((Join-Path $eternal 'EternalCycleServer.dll')) }
    $server = [Reflection.Assembly]::LoadFrom($serverDll)

    $modMetadataContract = $core.GetType('SPTarkov.Server.Core.Models.Spt.Mod.IModMetadata', $true)
    $modMetadataTypes = @($server.GetTypes() | Where-Object {
        $modMetadataContract.IsAssignableFrom($_) -and -not $_.IsInterface -and -not $_.IsAbstract
    })
    Check ($modMetadataTypes.Count -eq 1) 'server assembly contains exactly one IModMetadata implementation'
    Check ($modMetadataTypes[0].IsPublic) 'SPT can discover the public mod metadata type'
    $modMetadata = [Activator]::CreateInstance($modMetadataTypes[0])
    Check ($modMetadata.ModGuid -eq 'com.volcano.objectspreview' -and $modMetadata.Name -eq 'Volcano-ObjectsPreview') 'mod metadata has stable identity'
    Check ($modMetadata.Version.ToString() -eq '1.0.0') 'mod metadata reports the component version'
    if ($be) {
        Check ($modMetadata.SptVersion.IsSatisfied('5.0.0-BLEEDINGEDGEMODS')) 'metadata accepts the SPT 5.0 BE prerelease'
        Check (-not $modMetadata.SptVersion.IsSatisfied('4.1.0')) 'BE metadata excludes 4.1'
    } else {
        Check ($modMetadata.SptVersion.ToString() -eq '~4.1.0') 'mod metadata targets SPT 4.1'
    }
    Check (-not $modMetadata.HasPrepatcher -and $null -eq $modMetadata.ModDependencies) 'optional WTT integration is not declared as a hard dependency'
    $zoneSourceContract = $server.GetType('ObjectsPreview.Server.IZoneMetadataSource', $true)
    $zoneSourceRegistry = $server.GetType('ObjectsPreview.Server.ZoneMetadataSourceRegistry', $true)
    Check ($zoneSourceContract.IsPublic -and $zoneSourceContract.IsInterface) 'third-party frameworks have a public opt-in zone source contract'
    Check ($zoneSourceRegistry.IsPublic -and $null -ne $zoneSourceRegistry.GetMethod('Register')) 'third-party zone sources can register without client changes'
    $discoveryType = $server.GetType('ObjectsPreview.Server.ZoneMetadataSourceDiscovery', $true)
    $jsonZoneDocument = [Text.Json.JsonDocument]::Parse('{"zoneId":"generic_json_zone","zoneLocation":"bigmap","position":{"x":1.5,"y":2.5,"z":3.5},"rotation":{"y":20},"scale":{"x":4,"y":5,"z":6}}')
    $jsonZoneArgs = [object[]]@($jsonZoneDocument.RootElement, $null)
    $jsonZoneParsed = $discoveryType.GetMethod('TryNormalizeJsonZone', [Reflection.BindingFlags]'Static,NonPublic').Invoke($null, $jsonZoneArgs)
    Check ($jsonZoneParsed -and $jsonZoneArgs[1].Id -eq 'generic_json_zone' -and $jsonZoneArgs[1].Map -eq 'bigmap') 'strict JSON fallback recognizes a complete framework-neutral zone shape'
    Check ([Math]::Abs($jsonZoneArgs[1].Position.Z - 3.5) -lt 0.0001 -and [Math]::Abs($jsonZoneArgs[1].Scale.X - 4) -lt 0.0001) 'JSON fallback preserves transform geometry'
    $jsonZoneDocument.Dispose()

    $templateType = $core.GetType('SPTarkov.Server.Core.Models.Spt.Tables.TemplateTable', $true)
    $questType = $core.GetType('SPTarkov.Server.Core.Models.Eft.Common.Tables.Quest', $true)
    $conditionTypesType = $core.GetType('SPTarkov.Server.Core.Models.Eft.Common.Tables.QuestConditionTypes', $true)
    $questConditionType = $core.GetType('SPTarkov.Server.Core.Models.Eft.Common.Tables.QuestCondition', $true)
    $mongoType = $core.GetType('SPTarkov.Server.Core.Models.Common.MongoId', $true)

    $quest = [Runtime.CompilerServices.RuntimeHelpers]::GetUninitializedObject($questType)
    $questId = [Activator]::CreateInstance($mongoType, [object[]]@('668858720221bbe5f306b2f7'))
    $traderId = [Activator]::CreateInstance($mongoType, [object[]]@('6688d464bc40c867f60e7d7e'))
    $conditions = [Activator]::CreateInstance($conditionTypesType, $true)
    $conditionListType = [Collections.Generic.List``1].MakeGenericType($questConditionType)
    $finishConditions = [Activator]::CreateInstance($conditionListType)
    $objective = [Activator]::CreateInstance($questConditionType, $true)
    $objectiveId = [Activator]::CreateInstance($mongoType, [object[]]@('668858720221bbe5f306b2f8'))
    $questConditionType.GetProperty('Id').SetValue($objective, $objectiveId)
    $questConditionType.GetProperty('ConditionType').SetValue($objective, 'PlaceBeacon')
    $questConditionType.GetProperty('ZoneId').SetValue($objective, 'scorpion_gz_ambulance_0_marker')
    $finishConditions.Add($objective)
    # A built-in scene trigger may have no framework-provided geometry at all.
    $counterType = $questConditionType.GetProperty('Counter').PropertyType
    $nestedListType = $counterType.GetProperty('Conditions').PropertyType
    $nestedConditionType = $nestedListType.GenericTypeArguments[0]
    $visitObjective = [Activator]::CreateInstance($nestedConditionType, $true)
    $visitObjective.Id = [Activator]::CreateInstance($mongoType, [object[]]@('668858720221bbe5f306b2f9'))
    $visitObjective.ConditionType = 'VisitPlace'
    $targetType = $questConditionType.GetProperty('Target').PropertyType
    $visitObjective.Target = [Activator]::CreateInstance($targetType, [object[]]@($null, 'uncatalogued_visit_zone'))
    $counterObjective = [Activator]::CreateInstance($questConditionType, $true)
    $counterObjective.Id = [Activator]::CreateInstance($mongoType, [object[]]@('668858720221bbe5f306b2fa'))
    $counterObjective.ConditionType = 'CounterCreator'
    $counterObjective.Counter = [Activator]::CreateInstance($counterType, $true)
    $nestedList = [Activator]::CreateInstance($nestedListType)
    $nestedList.Add($visitObjective)
    $listVisit = [Activator]::CreateInstance($nestedConditionType, $true)
    $listVisit.Id = [Activator]::CreateInstance($mongoType, [object[]]@('668858720221bbe5f306b2fc'))
    $listVisit.ConditionType = 'VisitPlace'
    $targetList = [Collections.Generic.List[string]]::new([string[]]@('uncatalogued_visit_zone','story_test_universal_zone'))
    $listVisit.Target = [Activator]::CreateInstance($targetType, [object[]]@($targetList, $null))
    $nestedList.Add($listVisit)
    $counterObjective.Counter.Conditions = $nestedList
    $finishConditions.Add($counterObjective)
    $itemObjective = [Activator]::CreateInstance($questConditionType, $true)
    $itemObjective.Id = [Activator]::CreateInstance($mongoType, [object[]]@('668858720221bbe5f306b2fb'))
    $itemObjective.ConditionType = 'HandoverItem'
    $itemObjective.Target = [Activator]::CreateInstance($targetType, [object[]]@($null, 'item_template_not_zone'))
    $finishConditions.Add($itemObjective)
    foreach ($kind in @('LocationTrigger','SearchAndDestroy')) {
        $spatial = [Activator]::CreateInstance($questConditionType, $true)
        $spatial.ConditionType = $kind
        $spatial.Id = $objectiveId
        $spatial.Target = [Activator]::CreateInstance($targetType, [object[]]@($null, "zone_$kind"))
        $finishConditions.Add($spatial)
    }
    $conditionTypesType.GetProperty('AvailableForFinish').SetValue($conditions, $finishConditions)
    $questType.GetProperty('Id').SetValue($quest, $questId)
    $questType.GetProperty('TraderId').SetValue($quest, $traderId)
    $questType.GetProperty('Location').SetValue($quest, '653e6760052c01c1c805532f')
    $questType.GetProperty('Conditions').SetValue($quest, $conditions)

    $questDictionaryType = [Collections.Generic.Dictionary``2].MakeGenericType($mongoType, $questType)
    $quests = [Activator]::CreateInstance($questDictionaryType)
    $quests.Add($questId, $quest)
    $template = [Runtime.CompilerServices.RuntimeHelpers]::GetUninitializedObject($templateType)
    $templateType.GetProperty('Quests').SetValue($template, $quests)

    if ($wttAssembly) {
        $zoneType = $wttAssembly.GetType('WTTServerCommonLib.Models.CustomQuestZone', $true)
        $transformType = $wttAssembly.GetType('WTTServerCommonLib.Models.ZoneTransform', $true)
        $zoneTransformsType = $wttAssembly.GetType('WTTServerCommonLib.Models.ZoneTransforms', $true)
        $zone = [Activator]::CreateInstance($zoneType)
        $zone.ZoneId = 'scorpion_gz_ambulance_0_marker'
        $zone.ZoneName = $zone.ZoneId
        $zone.ZoneLocation = 'Sandbox'
        $zone.ZoneType = 'placeitem'
        $zone.Position = [Activator]::CreateInstance($transformType, [object[]]@('80.30547','24.07533','226.7141','0'))
        $zone.Rotation = [Activator]::CreateInstance($transformType, [object[]]@('0','20.5','0','0'))
        $zone.Scale = [Activator]::CreateInstance($transformType, [object[]]@('3.25','2','7.25','0'))
        $group = [Activator]::CreateInstance($zoneTransformsType)
        $group.Position = [Activator]::CreateInstance($transformType, [object[]]@('63.45448','24.07728','89.75129','0'))
        $group.Rotation = [Activator]::CreateInstance($transformType, [object[]]@('0','0','0','0'))
        $group.Scale = [Activator]::CreateInstance($transformType, [object[]]@('3.25','2','6','0'))
        $groupListType = [Collections.Generic.List``1].MakeGenericType($zoneTransformsType)
        $zone.GroupPosition = [Activator]::CreateInstance($groupListType)
        $zone.GroupPosition.Add($group)

        $zoneServiceType = $wttAssembly.GetType('WTTServerCommonLib.Services.WTTCustomQuestZoneService', $true)
        $zoneService = [Runtime.CompilerServices.RuntimeHelpers]::GetUninitializedObject($zoneServiceType)
        $zoneListType = [Collections.Generic.List``1].MakeGenericType($zoneType)
        $zoneList = [Activator]::CreateInstance($zoneListType)
        $zoneList.Add($zone)
        $zoneServiceType.GetField('_zones', [Reflection.BindingFlags]'Instance,NonPublic').SetValue($zoneService, $zoneList)

    }

    if ($eternalAssembly) {
        $eternalZoneType = $eternalAssembly.GetType('EternalCycleServer.QuestZone', $true)
        $eternalTransformType = $eternalAssembly.GetType('EternalCycleServer.ZoneTransform', $true)
        $eternalZone = [Activator]::CreateInstance($eternalZoneType)
        $eternalZone.ZoneId = 'story_test_universal_zone'
        $eternalZone.ZoneName = $eternalZone.ZoneId
        $eternalZone.ZoneLocation = 'Shoreline'
        $eternalZone.ZoneType = 'visit'
        $eternalPosition = [Activator]::CreateInstance($eternalTransformType)
        $eternalPosition.X = 101.25
        $eternalPosition.Y = 12.5
        $eternalPosition.Z = -44.75
        $eternalZone.Position = $eternalPosition
        $eternalZone.Rotation = [Activator]::CreateInstance($eternalTransformType)
        $eternalScale = [Activator]::CreateInstance($eternalTransformType)
        $eternalScale.X = 8
        $eternalScale.Y = 4
        $eternalScale.Z = 6
        $eternalZone.Scale = $eternalScale
        $eternalAssembly.GetType('EternalCycleServer.QuestZoneUtils', $true).GetMethod('AddZone').Invoke($null, @($eternalZone))
    }

    if (-not ('ObjectsPreviewServerTestProviderV2' -as [type])) {
        Add-Type -TypeDefinition @'
using System;
using System.Collections.Generic;
public sealed class ObjectsPreviewServerTestProviderV2 : IServiceProvider
{
    private readonly Dictionary<Type, object> values = new Dictionary<Type, object>();
    public void Add(Type type, object value) { values[type] = value; }
    public object GetService(Type serviceType) { object value; return values.TryGetValue(serviceType, out value) ? value : null; }
}
'@
    }
    $provider = [ObjectsPreviewServerTestProviderV2]::new()
    if ($wttAssembly) { $provider.Add($zoneServiceType, $zoneService) }
    $clonerContract = $core.GetType('SPTarkov.Server.Core.Utils.Cloners.ICloner', $true)
    $fastClonerType = $core.GetType('SPTarkov.Server.Core.Utils.Cloners.FastCloner', $true)
    $provider.Add($clonerContract, [Activator]::CreateInstance($fastClonerType))

    $registratorType = $core.GetType('SPTarkov.Server.Core.Utils.Json.IJsonConverterRegistrator', $true)
    $registrators = [Array]::CreateInstance($registratorType, 0)
    $jsonUtilType = $core.GetType('SPTarkov.Server.Core.Utils.JsonUtil', $true)
    $jsonUtil = [Activator]::CreateInstance($jsonUtilType, [object[]]@(,$registrators))

    $serviceType = $server.GetType('ObjectsPreview.Server.ObjectsPreviewMetadataService', $true)
    $canonicalMap = $serviceType.GetMethod('CanonicalMap', [Reflection.BindingFlags]'Static,NonPublic')
    Check ($canonicalMap.Invoke($null, @('55f2d3fd4bdc2d5f408b4567')) -eq 'factory4_day') 'server preserves day Factory location GUID'
    Check ($canonicalMap.Invoke($null, @('59fc81d786f774390775787e')) -eq 'factory4_night') 'server preserves night Factory location GUID'
    Check ($canonicalMap.Invoke($null, @('factory4_day')) -eq 'factory4_day') 'server preserves day Factory internal name'
    Check ($canonicalMap.Invoke($null, @('factory4_night')) -eq 'factory4_night') 'server preserves night Factory internal name'
    $service = [Activator]::CreateInstance($serviceType, [object[]]@($template, $provider, $jsonUtil))
    $json = $serviceType.GetMethod('BuildJson', [Reflection.BindingFlags]'Instance,NonPublic').Invoke($service, $null)
    $metadata = $json | ConvertFrom-Json

    Check ($metadata.schemaVersion -eq 1) 'server schema is versioned'
    Check ($metadata.componentVersion -eq '1.0.0') 'transport metadata reports the 1.0.0 component version'
    Check ($metadata.locationZoneIds -contains 'uncatalogued_visit_zone') 'nested VisitPlace target is exported without requiring a custom zone provider'
    Check ($metadata.locationZoneIds -contains 'zone_LocationTrigger' -and $metadata.locationZoneIds -contains 'zone_SearchAndDestroy') '5.0 trigger and destruction targets are exported'
    Check ($metadata.locationZoneIds.Count -eq 5 -and $metadata.locationZoneIds -notcontains 'item_template_not_zone') 'zone catalog includes scalar/list targets, deduplicates zones and excludes item templates'
    Check (@($metadata.zones | Where-Object id -eq 'uncatalogued_visit_zone').Count -eq 0) 'a known target ID does not fabricate map coordinates'
    Check ($metadata.quests.Count -eq 1 -and $metadata.quests[0].id -eq '668858720221bbe5f306b2f7') 'final server quest is exported'
    Check ($metadata.quests[0].map -eq 'Sandbox') 'legacy Ground Zero quest location is canonicalized'
    Check ($null -eq $metadata.quests[0].finishConditions) 'unused polymorphic finish conditions are not serialized into the transport payload'
    $wttMetadata = @($metadata.zones | Where-Object id -eq 'scorpion_gz_ambulance_0_marker')[0]
    $eternalMetadata = @($metadata.zones | Where-Object id -eq 'story_test_universal_zone')[0]
    if ($wttAssembly) {
        Check ($null -ne $wttMetadata) 'registered WTT zone is exported through its internal provider'
        Check ($wttMetadata.objectiveIds.Count -eq 1 -and $wttMetadata.objectiveIds[0] -eq '668858720221bbe5f306b2f8') 'server links final quest objective ID directly to its registered zone'
        Check ([Math]::Abs($wttMetadata.position.z - 226.7141) -lt 0.0001) 'WTT zone transform is numeric and lossless enough for map display'
        Check ($wttMetadata.groups.Count -eq 1 -and [Math]::Abs($wttMetadata.groups[0].position.x - 63.45448) -lt 0.0001) 'grouped WTT zone boxes are preserved'
    }
    if ($eternalAssembly) {
        Check ($null -ne $eternalMetadata -and $eternalMetadata.map -eq 'Shoreline') 'a foreign public GetZones provider is discovered by shape instead of framework name'
        Check ($eternalMetadata.objectiveIds.Count -eq 2 -and
            $eternalMetadata.objectiveIds -contains '668858720221bbe5f306b2fa' -and
            $eternalMetadata.objectiveIds -contains '668858720221bbe5f306b2fc') 'SPT wrapped list target links both counter root and VisitPlace child to provider geometry'
        Check ([Math]::Abs($eternalMetadata.position.x - 101.25) -lt 0.0001 -and $eternalMetadata.source -like 'provider:EternalCycleServer:*') 'convention provider geometry and provenance are preserved'
        Check (@($metadata.sources | Where-Object name -like 'provider:EternalCycleServer:*').Count -eq 1) 'metadata reports per-provider diagnostics'
    }
    $routerType = $server.GetType('ObjectsPreview.Server.ObjectsPreviewStaticRouter', $true)
    Check ($routerType.IsPublic) 'SPT can discover the public metadata router'
    Check ($routerType.BaseType.FullName -eq 'SPTarkov.Server.Core.DI.StaticRouter') 'metadata endpoint uses the SPT static router pipeline'
    $router = [Activator]::CreateInstance($routerType, [object[]]@($jsonUtil, $service))
    $handled = @($routerType.GetMethod('GetHandledRoutes', [Reflection.BindingFlags]'Instance,NonPublic').Invoke($router, $null))
    Check ($handled.Count -eq 1 -and $handled[0].route -eq '/objects-preview/metadata') 'SPT router exposes the stable metadata path'
    Write-Output "PASS: $script:passed server component assertions ($Configuration)."
} finally {
    [AppDomain]::CurrentDomain.remove_AssemblyResolve($resolver)
}