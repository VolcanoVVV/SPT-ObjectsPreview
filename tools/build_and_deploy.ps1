#Requires -Version 7.0
param(
    [ValidateSet('Debug', 'Release')][string]$Configuration = 'Release',
    [string]$GamePath = 'V:\EFToffline\EFToffline - 4.1debug'
)
$ErrorActionPreference = 'Stop'
$project = Split-Path $PSScriptRoot -Parent
$game = (Resolve-Path -LiteralPath $GamePath).Path
$pluginsDirectory = Join-Path $game 'BepInEx/plugins'
$clientDirectory = Join-Path $pluginsDirectory 'Volcano-ObjectsPreview'
$legacyClientDirectory = Join-Path $pluginsDirectory 'ObjectsPreview'
$modsDirectory = Join-Path $game 'SPT_Runtime/user/mods'
$serverDirectory = Join-Path $modsDirectory 'Volcano-ObjectsPreview'
$legacyDirectory = Join-Path $modsDirectory 'ObjectsPreview.Server'
foreach ($required in @($pluginsDirectory, $modsDirectory)) {
    if (-not (Test-Path -LiteralPath $required -PathType Container)) { throw "Missing game directory: $required" }
}

function Run-Checked([string]$Command, [string[]]$Arguments) {
    & $Command @Arguments
    if ($LASTEXITCODE -ne 0) { throw "$Command failed with exit code $LASTEXITCODE" }
}
function Assert-SameFile([string]$Source, [string]$Installed) {
    $expected = (Get-FileHash -LiteralPath $Source -Algorithm SHA256).Hash
    $actual = (Get-FileHash -LiteralPath $Installed -Algorithm SHA256).Hash
    if ($expected -ne $actual) { throw "Deployment hash mismatch: $Installed" }
    return $actual
}

Push-Location $project
try {
    # Validate before publishing files into either game's mod directory.
    $buildArguments = @('build', 'ObjectsPreview.sln', '-c', $Configuration,
        "-p:GamePath=$game", "-p:SPTRoot=$game")
    Run-Checked 'dotnet' ($buildArguments + '-p:DeployToGame=false')
    foreach ($test in @('test_regressions.ps1', 'test_server_component.ps1')) {
        Run-Checked 'pwsh' @('-NoProfile', '-File', (Join-Path $PSScriptRoot $test),
            '-Configuration', $Configuration, '-GamePath', $game)
    }

    $backup = Join-Path $project ('artifacts/deployment-backups/' + (Get-Date -Format 'yyyyMMdd-HHmmss-fff'))
    New-Item -ItemType Directory -Path $backup -Force | Out-Null
    foreach ($entry in @(
        @($clientDirectory, 'client'),
        @($legacyClientDirectory, 'legacy-client-directory'),
        @($serverDirectory, 'server'),
        @($legacyDirectory, 'legacy-server'),
        @((Join-Path $pluginsDirectory 'ObjectsPreview.dll'), 'legacy-client.dll')
    )) {
        if (Test-Path -LiteralPath $entry[0]) {
            Copy-Item -LiteralPath $entry[0] -Destination (Join-Path $backup $entry[1]) -Recurse
        }
    }
    $guide = Join-Path $clientDirectory 'data/objective_guides.jsonc'
    $legacyGuide = Join-Path $legacyClientDirectory 'data/objective_guides.jsonc'
    $customGuideSource = if (Test-Path -LiteralPath $guide) { $guide } elseif (Test-Path -LiteralPath $legacyGuide) { $legacyGuide } else { $null }
    $guideBefore = if ($customGuideSource) { (Get-FileHash -LiteralPath $customGuideSource).Hash } else { $null }
    if ($customGuideSource -and -not [IO.Path]::GetFullPath($customGuideSource).Equals(
        [IO.Path]::GetFullPath($guide), [StringComparison]::OrdinalIgnoreCase)) {
        New-Item -ItemType Directory -Path (Split-Path $guide -Parent) -Force | Out-Null
        Copy-Item -LiteralPath $customGuideSource -Destination $guide
    }

    # Both projects deploy; exact known legacy DLLs are removed by the server target.
    Run-Checked 'dotnet' ($buildArguments + @('-p:DeployToGame=true', '--no-restore'))

    $clientSource = Join-Path $project "bin/$Configuration/Volcano-ObjectsPreview/Volcano-ObjectsPreview.dll"
    $serverSource = Join-Path $project "ServerMod/ObjectsPreview.Server/bin/$Configuration/net10.0/Volcano-ObjectsPreview.Server.dll"
    $clientInstalled = Join-Path $clientDirectory 'Volcano-ObjectsPreview.dll'
    $serverInstalled = Join-Path $serverDirectory 'Volcano-ObjectsPreview.Server.dll'
    $clientHash = Assert-SameFile $clientSource $clientInstalled
    $serverHash = Assert-SameFile $serverSource $serverInstalled
    $sourceData = Join-Path $project "bin/$Configuration/Volcano-ObjectsPreview/data"
    foreach ($file in Get-ChildItem -LiteralPath $sourceData -File -Recurse) {
        $relative = [IO.Path]::GetRelativePath($sourceData, $file.FullName)
        if ($relative -eq 'objective_guides.jsonc' -and $guideBefore) { continue }
        [void](Assert-SameFile $file.FullName (Join-Path $clientDirectory "data/$relative"))
    }
    if ($guideBefore -and (Get-FileHash -LiteralPath $guide).Hash -ne $guideBefore) {
        throw 'Custom objective guide changed during deployment.'
    }
    # The requested folder rename is complete only after the backed-up former
    # client directory is gone. Resolve and compare the exact absolute path first.
    if (Test-Path -LiteralPath $legacyClientDirectory) {
        $resolvedLegacyClient = (Resolve-Path -LiteralPath $legacyClientDirectory).Path
        $expectedLegacyClient = [IO.Path]::GetFullPath((Join-Path $pluginsDirectory 'ObjectsPreview'))
        if (-not $resolvedLegacyClient.Equals($expectedLegacyClient, [StringComparison]::OrdinalIgnoreCase)) {
            throw "Refusing to remove unexpected legacy client directory: $resolvedLegacyClient"
        }
        Remove-Item -LiteralPath $resolvedLegacyClient -Recurse
    }
    $clientAssemblies = @(Get-ChildItem -LiteralPath $pluginsDirectory -Filter '*ObjectsPreview*.dll' -File -Recurse)
    if ($clientAssemblies.Count -ne 1 -or $clientAssemblies[0].FullName -ne $clientInstalled) {
        throw "Unexpected ObjectsPreview client assemblies remain: $($clientAssemblies.FullName -join ', ')"
    }
    $assemblies = @(Get-ChildItem -LiteralPath $modsDirectory -Filter '*ObjectsPreview*.dll' -File -Recurse)
    if ($assemblies.Count -ne 1 -or $assemblies[0].FullName -ne $serverInstalled) {
        throw "Unexpected ObjectsPreview server assemblies remain: $($assemblies.FullName -join ', ')"
    }

    # Only remove the exact former install directory if it is empty, never recursively.
    if ((Test-Path -LiteralPath $legacyDirectory) -and
        [IO.Path]::GetFullPath($legacyDirectory) -eq [IO.Path]::GetFullPath((Join-Path $modsDirectory 'ObjectsPreview.Server')) -and
        @(Get-ChildItem -LiteralPath $legacyDirectory -Force).Count -eq 0) {
        Remove-Item -LiteralPath $legacyDirectory
    }
    $report = [ordered]@{
        Timestamp = (Get-Date).ToString('o')
        Configuration = $Configuration
        Client = $clientInstalled
        ClientSHA256 = $clientHash
        Server = $serverInstalled
        ServerSHA256 = $serverHash
        CustomGuidePreserved = [bool]$guideBefore
        Backup = $backup
    }
    $report | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $backup 'deployment.json') -Encoding utf8
    Write-Output "PASS: both mods deployed; DLL/data hashes verified; backup: $backup"
    Write-Output "Client: $clientInstalled"
    Write-Output "Server: $serverInstalled"
}
finally {
    Pop-Location
}
