$ErrorActionPreference = 'Stop'
$taskProject = Split-Path $PSScriptRoot -Parent
$taskGame = 'V:\EFToffline\EFToffline - 4.1debug'
$taskPlugin = Join-Path $taskGame 'BepInEx/plugins/ObjectsPreview'
$taskSource = Join-Path $taskProject 'bin/Debug/ObjectsPreview'
if (@(Get-Process -Name EscapeFromTarkov -ErrorAction SilentlyContinue).Count -gt 0) {
    throw 'Client is running; exit it before deployment.'
}
$taskExpected = '19565C4A8DB7AF63F2E98F5BCAF1D85EA16CC52F99FD67097793A76815E64C43'
if ((Get-FileHash -LiteralPath (Join-Path $taskSource 'ObjectsPreview.dll')).Hash -ne $taskExpected) {
    throw 'Build differs from tested 0.20.0 DLL.'
}
$taskBackup = Join-Path $taskProject ('artifacts/backups/pre-0.20.0-' + (Get-Date -Format 'yyyyMMdd-HHmmss'))
New-Item -ItemType Directory -Path $taskBackup | Out-Null
$taskData = @(Get-ChildItem -LiteralPath (Join-Path $taskPlugin 'data') -Recurse -File)
$taskCache = Join-Path $taskGame 'BepInEx/config/ObjectsPreview/area_geometry.learned.json'
if (Test-Path -LiteralPath $taskCache) { $taskData += Get-Item -LiteralPath $taskCache }
$taskHashes = @{}
foreach ($taskFile in $taskData) { $taskHashes[$taskFile.FullName] = (Get-FileHash -LiteralPath $taskFile.FullName).Hash }
foreach ($taskName in @('ObjectsPreview.dll', 'ObjectsPreview.pdb')) {
    $taskTarget = Join-Path $taskPlugin $taskName
    if (Test-Path -LiteralPath $taskTarget) { Copy-Item -LiteralPath $taskTarget -Destination (Join-Path $taskBackup $taskName) }
    Copy-Item -LiteralPath (Join-Path $taskSource $taskName) -Destination $taskTarget -Force
}
foreach ($taskFile in $taskData) {
    if ((Get-FileHash -LiteralPath $taskFile.FullName).Hash -ne $taskHashes[$taskFile.FullName]) { throw 'User data changed unexpectedly.' }
}
if ((Get-FileHash -LiteralPath (Join-Path $taskPlugin 'ObjectsPreview.dll')).Hash -ne $taskExpected) { throw 'Deployment hash mismatch.' }
$taskManifest = [ordered]@{
    Version = '0.20.0.0'
    Configuration = 'Debug'
    Target = $taskPlugin
    Backup = $taskBackup
    Sha256 = $taskExpected
    PreservedFiles = $taskData.Count
    AssertionsPerConfiguration = 115
    DeployedAt = (Get-Date -Format o)
}
$taskManifest | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $taskBackup 'deployment.json') -Encoding utf8
$taskManifest | ConvertTo-Json
