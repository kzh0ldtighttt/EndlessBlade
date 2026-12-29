# 플레이 전용 사본을 만들거나 원본의 저장된 내용으로 맞춘다. 사용법은 README.md.
# 플레이용 에디터가 열려 있으면 파일을 건드리지 않고 요청만 남긴다. 에디터가 Play Mode가 아닐 때 받아서 스스로 동기화한다.
param(
    [string]$Source = (Join-Path $PSScriptRoot '..\..'),
    [string]$Target,
    [switch]$Open,        # 맞춘 뒤 플레이용 에디터를 연다
    [switch]$FromEditor   # 사본의 메뉴가 부름(에디터가 임포트를 멈추고 기다리는 중)
)
$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = New-Object Text.UTF8Encoding $false
$folders = 'Assets', 'Packages', 'ProjectSettings'
$generated = 'Packages\manifest.json', 'Packages\packages-lock.json', 'ProjectSettings\ProjectSettings.asset'
$menu = 'Assets\PlayCopy'   # 사본에만 있는 메뉴 폴더
$mcp = 'com\.coplaydev\.unity-mcp'

function Full([string]$path) { [IO.Path]::GetFullPath($path).TrimEnd('\') }

# 링크를 따라가 원본이나 다른 폴더를 건드리지 않도록, 하나라도 있으면 시작하지 않는다.
function Entries([string]$root) {
    foreach ($folder in $folders) {
        $top = Join-Path $root $folder
        if (-not (Test-Path -LiteralPath $top)) { continue }
        foreach ($item in @(Get-Item -LiteralPath $top -Force) + @(Get-ChildItem -LiteralPath $top -Recurse -Force)) {
            if ($item.Attributes -band [IO.FileAttributes]::ReparsePoint) { throw "정션·심볼릭 링크가 있어 중단: $($item.FullName)" }
            $item.FullName.Substring($root.Length + 1)
        }
    }
}

# Unity가 줄바꿈을 바꿔 저장하므로 그 차이는 무시한다.
function Write-IfChanged([string]$path, [string]$text) {
    if ((Test-Path -LiteralPath $path) -and [IO.File]::ReadAllText($path).Replace("`r", '') -ceq $text.Replace("`r", '')) { return }
    [IO.File]::WriteAllText($path, $text, (New-Object Text.UTF8Encoding $false))
}

function Copy-Tree([string]$from, [string]$to, [string[]]$exclude) {
    $options = '/E', '/XJ', '/COPY:DAT', '/DCOPY:DAT', '/R:3', '/W:1', '/MT:8', '/NFL', '/NDL', '/NJH', '/NJS', '/NP'
    if ($exclude) { $options += @('/XF') + $exclude }
    $output = robocopy $from $to @options
    if ($LASTEXITCODE -ge 4) { throw "복사 실패(robocopy $LASTEXITCODE): $from`n$($output -join "`n")" }
}

try {
    $Source = Full $Source
    if (-not $Target) { $Target = "$Source-Play" }
    $Target = Full $Target
    $marker = Join-Path $Target '.play-copy'
    $incomplete = Join-Path $Target '.play-copy-incomplete'
    $identity = "$Source`n$Target"

    foreach ($folder in $folders) { if (-not (Test-Path -LiteralPath "$Source\$folder" -PathType Container)) { throw "원본 Unity 프로젝트가 아님: $Source" } }
    if (Test-Path -LiteralPath "$Source\.play-copy") { throw "원본이 플레이 사본임: $Source" }
    if ("$Target\".StartsWith("$Source\", 'OrdinalIgnoreCase') -or "$Source\".StartsWith("$Target\", 'OrdinalIgnoreCase')) { throw '원본과 사본 폴더가 겹침' }

    if (Test-Path -LiteralPath $Target) {
        if ((Get-Item -LiteralPath $Target -Force).Attributes -band [IO.FileAttributes]::ReparsePoint) { throw "사본 폴더가 링크임: $Target" }
        if (Test-Path -LiteralPath $marker) {
            if ([IO.File]::ReadAllText($marker).Trim() -ne $identity) { throw "사본 표식의 경로가 다름: $marker" }
        }
        elseif ($FromEditor -or (Get-ChildItem -LiteralPath $Target -Force | Select-Object -First 1)) { throw "사본 표식이 없는 폴더라 건드리지 않음: $Target" }
    }
    elseif ($FromEditor) { throw "사본이 없음: $Target" }

    $lock = Join-Path $Target 'Temp\UnityLockfile'
    if (-not $FromEditor -and (Test-Path -LiteralPath $lock)) {
        try { [IO.File]::Open($lock, 'Open', 'ReadWrite', 'None').Dispose() }
        catch {
            [IO.File]::WriteAllText((Join-Path $Target '.play-copy-request'), '')
            Write-Output '플레이용 에디터에 동기화를 요청함(플레이 중이면 Play를 끈 뒤 시작)'
            exit 0
        }
    }

    $wanted = New-Object 'Collections.Generic.HashSet[string]' ([StringComparer]::Ordinal)
    Entries $Source | ForEach-Object { [void]$wanted.Add($_) }
    $existing = @(Entries $Target)

    [void](New-Item -ItemType Directory -Force -Path $Target)
    [IO.File]::WriteAllText($marker, $identity)
    [IO.File]::WriteAllText($incomplete, '')

    # 대소문자까지 비교해 없는 것을 지운다(대소문자만 바꾼 이름은 지운 뒤 새 이름으로 복사됨).
    foreach ($path in $existing) {
        if ($wanted.Contains($path) -or $path -eq $menu -or $path -eq "$menu.meta" -or $path.StartsWith("$menu\", 'OrdinalIgnoreCase')) { continue }
        $full = Join-Path $Target $path
        if (Test-Path -LiteralPath $full) { Remove-Item -LiteralPath $full -Recurse -Force }
    }
    $exclude = $generated | ForEach-Object { Join-Path $Source $_ }
    foreach ($folder in $folders) { Copy-Tree "$Source\$folder" "$Target\$folder" $exclude }

    # 사본 전용 설정: MCP 패키지를 빼 작업 명령을 받지 못하게 하고, 회사 이름을 바꿔 PlayerPrefs 위치를 나눈다.
    $manifest = [IO.File]::ReadAllText("$Source\Packages\manifest.json") -replace ('\s*"' + $mcp + '"\s*:\s*"[^"]*",'), ''
    $packages = [IO.File]::ReadAllText("$Source\Packages\packages-lock.json") -replace ('(?s)\s*"' + $mcp + '"\s*:\s*\{.*?\n    \},'), ''
    if ("$manifest$packages" -match $mcp) { throw '사본의 패키지 목록에서 Unity MCP를 빼지 못함' }
    $settings = [IO.File]::ReadAllText("$Source\ProjectSettings\ProjectSettings.asset")
    if ([regex]::Matches($settings, '(?m)^  companyName: ').Count -ne 1) { throw 'ProjectSettings.asset에서 companyName을 찾지 못함' }
    $settings = $settings -replace '(?m)^  companyName: [^\r\n]*', '  companyName: EndlessBladePlay'
    Write-IfChanged "$Target\Packages\manifest.json" $manifest
    # 사본의 Unity가 MCP와 함께 필요 없어진 패키지도 정리해 다시 저장하므로, 원본이 더 새것일 때만 덮어쓴다(동기화마다 패키지를 다시 확인하지 않게).
    $lockCopy = "$Target\Packages\packages-lock.json"
    if (-not (Test-Path -LiteralPath $lockCopy) -or (Get-Item "$Source\Packages\packages-lock.json").LastWriteTimeUtc -gt (Get-Item $lockCopy).LastWriteTimeUtc) { Write-IfChanged $lockCopy $packages }
    Write-IfChanged "$Target\ProjectSettings\ProjectSettings.asset" $settings
    Copy-Tree "$PSScriptRoot\Menu" "$Target\$menu\Editor"

    Remove-Item -LiteralPath $incomplete -Force
    Write-Output "파일 반영 완료: $Target"

    if ($Open) {
        $version = ([IO.File]::ReadAllLines("$Target\ProjectSettings\ProjectVersion.txt")[0] -split ': ')[1]
        # 두 에디터가 같은 Editor.log를 쓰지 않도록 사본의 로그를 따로 둔다.
        Start-Process "$env:ProgramFiles\Unity\Hub\Editor\$version\Editor\Unity.exe" -ArgumentList ('-projectPath "{0}" -logFile "{0}\Logs\Editor.log"' -f $Target)
    }
}
catch {
    Write-Output "실패: $($_.Exception.Message)"
    exit 1
}
