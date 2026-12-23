#Requires -Version 7.0
param(
    [ValidateSet('Debug','Release')][string]$Configuration = 'Release',
    [Parameter(Mandatory)][string]$GamePath,
    [string]$MetadataPath
)
$ErrorActionPreference = 'Stop'
$project = Split-Path $PSScriptRoot -Parent
$bep = Join-Path $GamePath 'BepInEx'
$dirs = @('core','interop','plugins','plugins/sptushonka') | ForEach-Object { Join-Path $bep $_ }
$resolver = [ResolveEventHandler]{
    param($sender,$argsInfo)
    $file = ([Reflection.AssemblyName]::new($argsInfo.Name)).Name + '.dll'
    foreach ($dir in $dirs) {
        $path = Join-Path $dir $file
        if (Test-Path -LiteralPath $path) { return [Reflection.Assembly]::LoadFrom($path) }
    }
    return $null
}.GetNewClosure()
$script:passed = 0
function Assert-Contract($value, $description) {
    if (!$value) { throw "FAIL: $description" }
    $script:passed++
}
[AppDomain]::CurrentDomain.add_AssemblyResolve($resolver)
try {
    # Inspect generated wrappers without executing Unity native methods outside the game.
    $eft = [Reflection.Assembly]::LoadFrom((Join-Path $bep 'interop/Assembly-CSharp.dll'))
    $client = [Reflection.Assembly]::LoadFrom((Join-Path $project "IL2CPP/bin/$Configuration/net10.0/Volcano-ObjectsPreview.dll"))
    $flags = [Reflection.BindingFlags]'Public,NonPublic,Static,Instance'
    $plugin = $client.GetType('ObjectsPreview.ObjectsPreviewPlugin',$true)
    Assert-Contract ($plugin.BaseType.FullName -eq 'BepInEx.Unity.IL2CPP.BasePlugin') 'BasePlugin entry'
    Assert-Contract ($plugin.GetField('PluginGuid',$flags).GetRawConstantValue() -eq 'com.volcano.objects-preview') 'plugin identity'
    $view = $eft.GetType('EFT.UI.QuestObjectiveView',$true)
    $show = $view.GetMethod('Show',$flags)
    $patch = $client.GetType('ObjectsPreview.Patches.QuestObjectiveViewShowPatch',$true).GetMethod('Postfix',$flags)
    foreach ($arg in $patch.GetParameters() | Select-Object -Skip 1) {
        $native = $show.GetParameters() | Where-Object Name -eq $arg.Name
        Assert-Contract ($native.ParameterType -eq $arg.ParameterType) "Show parameter $($arg.Name)"
    }
    Assert-Contract ($view.GetMethod('Close',$flags).DeclaringType -eq $view) 'Close patch'
    $hidden = $client.GetType('ObjectsPreview.Patches.HiddenObjectiveVisibilityPatch',$true)
    $method = $hidden.GetMethod('TargetMethod',$flags).Invoke($null,$null)
    Assert-Contract ($method.ReturnType -eq [bool] -and $method.GetParameters()[0].ParameterType.Name -eq 'Condition') 'visibility predicate'
    Assert-Contract ($null -ne $hidden.GetField('ConditionsField',$flags).GetValue($null)) 'condition refresh member'
    $components = @($client.GetTypes() | Where-Object { $_.IsSubclassOf([UnityEngine.MonoBehaviour]) })
    Assert-Contract ($components.Count -ge 16) 'injected UI types'
    foreach ($t in $components) {
        Assert-Contract ($null -ne $t.GetConstructor([type[]]@([IntPtr]))) "native pointer constructor for $t"
    }
    $registry = $client.GetType('ObjectsPreview.Conditions.ConditionTemplateRegistry',$true)
    foreach ($kind in 'CompletableItem','HasItem','LocationTrigger','SearchAndDestroy') {
        Assert-Contract ($registry.GetMethod('IsKnownType',$flags).Invoke($null,@($kind))) "template $kind"
        Assert-Contract ($null -ne $eft.GetType("EFT.Quests.Condition$kind")) "game type $kind"
    }
    Assert-Contract ('Newtonsoft.Json' -notin $client.GetReferencedAssemblies().Name) 'no IL2CPP JSON wrapper dependency'
    foreach ($case in @(
        @('CombatPortraitProvider','EnsureLoaded','AllEntries'),
        @('WeaponBuildRecommendationProvider','EnsureLoaded','ByQuest'),
        @('AreaGeometryProvider','EnsureKnownZonesLoaded','KnownZoneIds')
    )) {
        $type = $client.GetType("ObjectsPreview.Integrations.$($case[0])",$true)
        $type.GetMethod($case[1],$flags).Invoke($null,$null)
        $count = $type.GetField($case[2],$flags).GetValue($null).Count
        Assert-Contract ($count -gt 0) "read bundled data for $($case[0])"
        Write-Output "$($case[0]) loaded $count entries"
    }
    $guide = $client.GetType('ObjectsPreview.Integrations.ObjectiveGuideProvider',$true)
    $jsonReader = $client.GetType('ObjectsPreview.Integrations.PreviewJson',$true).GetMethod('Read',$flags)
    # Creating Unity Vector3 instances requires a live IL2CPP domain. Read the exact data contract here.
    $locationType = $client.GetType('ObjectsPreview.Integrations.StaticObjectiveLocationProvider+LocationDataFile',$true)
    $path = Join-Path (Split-Path $client.Location) 'data/objective_locations.jsonc'
    $locations = $jsonReader.MakeGenericMethod($locationType).Invoke($null,@([IO.File]::ReadAllText($path)))
    Assert-Contract ($locations.Locations.Count -gt 0 -and $locations.Locations[0].ObjectiveId -and $locations.Locations[0].Map) 'location JSONC and short property names'
    $readObject = $jsonReader.MakeGenericMethod([Text.Json.Nodes.JsonObject])
    $sample = $readObject.Invoke($null,@('{/* guide */"questId":"test","steps":["first",],"replaceOriginal":true,}'))
    $guide.GetMethod('ReadEntry',$flags).Invoke($null,(,$sample))
    $entry = $guide.GetField('ByQuest',$flags).GetValue($null)['test'][0]
    Assert-Contract ($entry.GetType().GetField('ReplaceOriginal',$flags).GetValue($entry)) 'JSONC comments, trailing commas and guide replacement'
    $provider = $client.GetType('ObjectsPreview.Integrations.ServerMetadataProvider',$true)
    $apply = $provider.GetMethod('ApplyJson',$flags)
    Assert-Contract (-not $apply.Invoke($null,@('{"schemaVersion":2}'))) 'reject unknown protocol'
    $grouped = '{"schemaVersion":1,"zones":[{"id":"site","map":"bigmap","groups":[{"position":{"x":2.5,"y":1,"z":3}}]}]}'
    Assert-Contract ($apply.Invoke($null,@($grouped))) 'read grouped zone response'
    $zones = [object[]]@(-1,0,$null)
    Assert-Contract ($provider.GetMethod('TryGetZonesAfter',$flags).Invoke($null,$zones)) 'new zone snapshot'
    Assert-Contract ($zones[2][0].Groups[0].Position.X -eq 2.5) 'nested zone transforms survive transport'
    $payload = if ($MetadataPath) { Get-Content -Raw -LiteralPath $MetadataPath } else {
        '{"schemaVersion":1,"quests":[{"id":"test","map":"Sandbox"}],"locationZoneIds":["test-zone"]}'
    }
    Assert-Contract ($apply.Invoke($null,@([string]$payload))) 'accept server response'
    $decoded = $payload | ConvertFrom-Json
    $first = $decoded.quests | Where-Object map | Select-Object -First 1
    Assert-Contract ($null -ne $first) 'at least one quest has a map'
    $actual = $provider.GetField('_mapsByQuest',$flags).GetValue($null)
    foreach ($quest in $decoded.quests) {
        if ($quest.id -and $quest.map -and !$actual[$quest.id].Contains($quest.map)) {
            throw "Missing map for $($quest.id)"
        }
    }
    $geometry = $client.GetType('ObjectsPreview.Integrations.AreaGeometryProvider',$true)
    $zoneIds = $geometry.GetField('KnownZoneIds',$flags).GetValue($null)
    foreach ($zoneId in $decoded.locationZoneIds) {
        if ($zoneId -and !$zoneIds.Contains($zoneId)) { throw "Missing zone $zoneId" }
    }
    Write-Output "Checked $($decoded.quests.Count) quest records and $($decoded.locationZoneIds.Count) zone IDs."
    $maps = [Collections.Generic.List[string]]::new()
    $provider.GetMethod('AddQuestMaps',$flags).Invoke($null,@([string]$first.id,$maps))
    Assert-Contract ($maps.Contains($first.map)) 'read map for quest ID'
    $refresh = $provider.GetMethod('ConsumeRefreshRequest',$flags)
    Assert-Contract ($refresh.Invoke($null,$null) -and !$refresh.Invoke($null,$null)) 'refresh exactly once'
    Write-Output "PASS: $script:passed IL2CPP client assertions ($Configuration)."
} finally {
    [AppDomain]::CurrentDomain.remove_AssemblyResolve($resolver)
}
