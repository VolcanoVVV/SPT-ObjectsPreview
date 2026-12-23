#Requires -Version 7.0
param(
    [string]$GamePath = 'V:\EFToffline\EFToffline - 4.1debug'
)

$ErrorActionPreference = 'Stop'
$project = Split-Path $PSScriptRoot -Parent
$registryPath = Join-Path $project 'Conditions/ConditionTemplateRegistry.cs'
$baseQuestPath = Join-Path $GamePath 'SPT_Runtime/SPT_Data/database/templates/quests.json'
$mergedQuestPath = Join-Path $GamePath 'SPT_Runtime/user/mods/EternalCycleServer/exportquest.json'

foreach ($required in @($registryPath, $baseQuestPath)) {
    if (-not (Test-Path -LiteralPath $required)) {
        throw "Required condition audit input is missing: $required"
    }
}

$registered = [Collections.Generic.HashSet[string]]::new(
    [StringComparer]::OrdinalIgnoreCase)
$registrySource = Get-Content -LiteralPath $registryPath -Raw
foreach ($match in [regex]::Matches($registrySource, 'Register\("([^"]+)"')) {
    [void]$registered.Add($match.Groups[1].Value)
}

function Read-ConditionInventory([string]$Path) {
    $types = @{}
    $combinations = @{}
    $questCount = 0
    $root = Get-Content -LiteralPath $Path -Raw | ConvertFrom-Json -AsHashtable
    if ($root -is [Collections.IDictionary]) { $questCount = $root.Count }

    function Visit-Node($node) {
        if ($null -eq $node -or $node -is [string]) { return }
        if ($node -is [Collections.IDictionary]) {
            if ($node.Contains('conditionType')) {
                $typeName = [string]$node.conditionType
                if (-not [string]::IsNullOrWhiteSpace($typeName)) {
                    $types[$typeName] = 1 + [int]($types[$typeName] ?? 0)
                }
                if ($typeName -eq 'CounterCreator' -and $node.Contains('counter') -and
                    $node.counter -is [Collections.IDictionary] -and
                    $node.counter.Contains('conditions')) {
                    $children = @($node.counter.conditions | ForEach-Object {
                        if ($_ -is [Collections.IDictionary] -and $_.Contains('conditionType')) {
                            [string]$_.conditionType
                        }
                    } | Where-Object { $_ } | Sort-Object -Unique)
                    if ($children.Count -gt 0) {
                        $key = $children -join ' + '
                        $combinations[$key] = 1 + [int]($combinations[$key] ?? 0)
                    }
                }
            }
            foreach ($value in $node.Values) { Visit-Node $value }
            return
        }
        if ($node -is [Collections.IEnumerable]) {
            foreach ($value in $node) { Visit-Node $value }
        }
    }

    Visit-Node $root
    [pscustomobject]@{
        Path = $Path
        QuestCount = $questCount
        Types = $types
        Combinations = $combinations
    }
}

$base = Read-ConditionInventory $baseQuestPath
$merged = if (Test-Path -LiteralPath $mergedQuestPath) {
    Read-ConditionInventory $mergedQuestPath
} else {
    Write-Output 'No optional merged quest export. Auditing the base database only.'
    [pscustomobject]@{QuestCount=0; Types=@{}; Combinations=@{}}
}
$observed = [Collections.Generic.HashSet[string]]::new(
    [StringComparer]::OrdinalIgnoreCase)
foreach ($name in @($base.Types.Keys) + @($merged.Types.Keys)) { [void]$observed.Add($name) }
$missing = @($observed | Where-Object { -not $registered.Contains($_) } | Sort-Object)

Write-Output "Condition template coverage"
Write-Output "  Base quests:   $($base.QuestCount), types: $($base.Types.Count)"
Write-Output "  Merged quests: $($merged.QuestCount), types: $($merged.Types.Count)"
Write-Output "  Templates:     $($registered.Count)"
Write-Output "  Combinations:  $($merged.Combinations.Count) distinct direct CounterCreator shapes"
Write-Output ''
$observed | Sort-Object | ForEach-Object {
    [pscustomobject]@{
        ConditionType = $_
        BaseCount = [int]($base.Types[$_] ?? 0)
        MergedCount = [int]($merged.Types[$_] ?? 0)
        Template = if ($registered.Contains($_)) { 'OK' } else { 'MISSING' }
    }
} | Format-Table -AutoSize

if ($missing.Count -gt 0) {
    throw "Missing tooltip templates: $($missing -join ', ')"
}
Write-Output "PASS: every observed task condition type has a registered tooltip template."
