# 기존 배포 폴더만 공유한다. 터널을 종료하면 전용 서버도 함께 종료한다.
$ErrorActionPreference = 'Stop'
Set-Location (Join-Path $PSScriptRoot '../..')
if (-not (Test-Path Builds/cloudflared.exe)) { throw 'Missing Builds/cloudflared.exe' }
$server = Start-Process node -ArgumentList 'Tools/WebDeploy/serve.mjs Builds/WebHost 8082 --latest' -WindowStyle Hidden -PassThru
try {
    Start-Sleep -Milliseconds 800
    if ($server.HasExited) { throw 'Could not start mobile server on 8082' }
    Invoke-WebRequest 'http://127.0.0.1:8082/test/' -UseBasicParsing | Out-Null
    & ./Builds/cloudflared.exe tunnel --url http://127.0.0.1:8082 --no-autoupdate --logfile Builds/mobile-tunnel.log
} finally {
    if (-not $server.HasExited) { $server.Kill() }
}
