# Refreshes and reloads the work editor without MCP or window focus (Editor/ReloadRequest.cs watches the file).
# powershell -NoProfile -ExecutionPolicy Bypass -File Tools/UnityDialog/reload.ps1
$root = Split-Path (Split-Path $PSScriptRoot)
$request = Join-Path $root 'Library\ReloadRequest'
$log = Join-Path $env:LOCALAPPDATA 'Unity\Editor\Editor.log'
$before = @(Select-String -Path $log -Pattern 'Domain Reload Profiling' -SimpleMatch).Count
New-Item $request -ItemType File -Force | Out-Null
for ($i = 1; $i -le 40; $i++) {
    Start-Sleep 1
    if (@(Select-String -Path $log -Pattern 'Domain Reload Profiling' -SimpleMatch).Count -gt $before) { "reloaded in $i s"; exit 0 }
}
if (Test-Path $request) { 'not picked up: check dialogs with unity_dialog.ps1'; exit 1 }
'picked up, no reload seen: check Editor.log'; exit 1
