# 플레이 전용 사본을 만들거나 원본의 저장된 내용으로 맞춘다. 사용법은 README.md.
# 원본의 검사(메뉴 EndlessBlade/플레이용 전송 검사)를 통과한 순간의 파일을 사본의 .play-copy-staged에 떠 두고, 사본은 그 완성본만 받는다.
# 플레이용 에디터가 열려 있으면 요청만 남긴다. 에디터가 Play Mode가 아닐 때 받아서 스스로 동기화한다.
param(
    [string]$Source = (Join-Path $PSScriptRoot '..\..'),
    [string]$Target,
    [switch]$Open,        # 맞춘 뒤 플레이용 에디터를 연다
    [switch]$FromEditor,  # 사본의 메뉴가 부름(에디터가 임포트를 멈추고 기다리는 중)
    [switch]$Status       # 보낸 완성본이 사본에 반영됐는지 대조만 한다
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

# 대소문자까지 비교해 없는 것을 지운다(대소문자만 바꾼 이름은 지운 뒤 새 이름으로 복사됨).
function Mirror([string]$from, [string]$to, [string[]]$skip) {
    $wanted = New-Object 'Collections.Generic.HashSet[string]' ([StringComparer]::Ordinal)
    Entries $from | ForEach-Object { [void]$wanted.Add($_) }
    foreach ($path in @(Entries $to)) {
        if ($wanted.Contains($path) -or $path -eq $menu -or $path -eq "$menu.meta" -or $path.StartsWith("$menu\", 'OrdinalIgnoreCase')) { continue }
        $full = Join-Path $to $path
        if (Test-Path -LiteralPath $full) { Remove-Item -LiteralPath $full -Recurse -Force }
    }
    $exclude = @(foreach ($path in $skip) { Join-Path $from $path })
    foreach ($folder in $folders) { Copy-Tree "$from\$folder" "$to\$folder" $exclude }
}

# 보내면 안 되는 이유. 보내도 되면 아무것도 돌려주지 않는다.
function Problem {
    $check = "$Source\Library\SendCheck.txt"
    if (-not (Test-Path -LiteralPath $check)) { return '전송 검사를 하지 않음' }
    $text = [IO.File]::ReadAllText($check)
    if (-not $text.StartsWith('통과')) { return "전송 검사에서 걸림`n$text" }
    $time = (Get-Item -LiteralPath $check).LastWriteTimeUtc
    $newer = $folders | ForEach-Object { Get-Item -LiteralPath "$Source\$_"; Get-ChildItem -LiteralPath "$Source\$_" -Recurse -Force } |
        Where-Object { $_.LastWriteTimeUtc -gt $time } | Select-Object -First 1
    if ($newer) { "검사한 뒤에 바뀐 파일이 있음: $($newer.FullName)" }
}

# 완성본을 뜨는 일과 사본에 반영하는 일이 겹치지 않게 한다. 스크립트가 끝나면 풀린다.
function Enter-Gate([int]$seconds) {
    for ($i = 0; ; $i++) {
        try { return [IO.File]::Open((Join-Path $Target '.play-copy-lock'), 'OpenOrCreate', 'ReadWrite', 'None') }
        catch [IO.IOException] { if ($i -ge $seconds) { return }; Start-Sleep 1 }
    }
}

function Editor-Open {
    $lock = Join-Path $Target 'Temp\UnityLockfile'
    if (-not (Test-Path -LiteralPath $lock)) { return $false }
    try { [IO.File]::Open($lock, 'Open', 'ReadWrite', 'None').Dispose(); $false } catch { $true }
}

function Show-Status {
    if (-not (Test-Path -LiteralPath $ready)) { return '보낸 완성본이 없음' }
    if (Test-Path -LiteralPath $request) { return '대기 중: Play를 끄면 반영됨' }
    $free = Enter-Gate 0
    if (-not $free) { return '반영하는 중' }
    $free.Dispose()
    if (Test-Path -LiteralPath $incomplete) { return '실패: 반영이 도중에 멈춤' }
    if (-not (Test-Path -LiteralPath $applied) -or [IO.File]::ReadAllText($applied) -ne [IO.File]::ReadAllText($ready)) { return '미반영: 받은 완성본이 보낸 것과 다름' }
    $count = 0; $different = @()
    foreach ($path in Entries $staged) {
        $from = Get-Item -LiteralPath "$staged\$path" -Force
        if ($from.PSIsContainer -or $generated -contains $path) { continue }
        $count++
        $to = Get-Item -LiteralPath "$Target\$path" -Force -ErrorAction Ignore
        if (-not $to -or $to.Length -ne $from.Length -or $to.LastWriteTimeUtc -ne $from.LastWriteTimeUtc) { $different += $path }
    }
    if ($different) { "다름: $($count)개 중 $($different.Count)개"; $different | Select-Object -First 10 } else { "반영됨: $($count)개 파일이 보낸 완성본과 같음" }
    $log = "$Target\Logs\Editor.log"
    if (Test-Path -LiteralPath $log) { Select-String -LiteralPath $log -Pattern '^\[PlayCopy\]' -Encoding UTF8 | Select-Object -Last 1 | ForEach-Object { "사본의 마지막 기록: $($_.Line)" } }
}

try {
    $Source = Full $Source
    if (-not $Target) { $Target = "$Source-Play" }
    $Target = Full $Target
    $marker = Join-Path $Target '.play-copy'
    $incomplete = Join-Path $Target '.play-copy-incomplete'
    $request = Join-Path $Target '.play-copy-request'
    $applied = Join-Path $Target '.play-copy-applied'
    $staged = Join-Path $Target '.play-copy-staged'
    $ready = Join-Path $staged '.ready'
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

    if ($Status) { Show-Status; exit 0 }

    $problem = if (-not $FromEditor -and (Test-Path -LiteralPath $marker)) { Problem }   # 처음 만들 때는 검사 없이 뜬다
    if ($problem -and -not $Open) { throw $problem }
    if ($problem) { Write-Output "동기화하지 않고 엶: $problem" }
    else {
        [void](New-Item -ItemType Directory -Force -Path $Target)
        [IO.File]::WriteAllText($marker, $identity)
        $gate = Enter-Gate 300
        if (-not $gate) { throw '다른 동기화가 끝나지 않음' }

        if (-not $FromEditor) {
            $first = -not (Test-Path -LiteralPath "$Target\Assets")
            $request, $ready | Where-Object { Test-Path -LiteralPath $_ } | ForEach-Object { Remove-Item -LiteralPath $_ -Force }
            [void](New-Item -ItemType Directory -Force -Path $staged)
            Mirror $Source $staged
            if (-not $first -and ($problem = Problem)) { throw $problem }   # 뜨는 동안 바뀌었으면 섞였을 수 있음
            [IO.File]::WriteAllText($ready, [DateTime]::UtcNow.ToString('o'))
            if (Editor-Open) {
                [IO.File]::WriteAllText($request, '')
                Write-Output '플레이용 에디터에 동기화를 요청함(플레이 중이면 Play를 끈 뒤 시작)'
                exit 0
            }
        }
        elseif (-not (Test-Path -LiteralPath $ready)) { throw '원본에서 보낸 완성본이 없음' }

        [IO.File]::WriteAllText($incomplete, '')
        Mirror $staged $Target $generated

        # 사본 전용 설정: MCP 패키지를 빼 작업 명령을 받지 못하게 하고, 회사 이름을 바꿔 PlayerPrefs 위치를 나눈다.
        $manifest = [IO.File]::ReadAllText("$staged\Packages\manifest.json") -replace ('\s*"' + $mcp + '"\s*:\s*"[^"]*",'), ''
        $packages = [IO.File]::ReadAllText("$staged\Packages\packages-lock.json") -replace ('(?s)\s*"' + $mcp + '"\s*:\s*\{.*?\n    \},'), ''
        if ("$manifest$packages" -match $mcp) { throw '사본의 패키지 목록에서 Unity MCP를 빼지 못함' }
        $settings = [IO.File]::ReadAllText("$staged\ProjectSettings\ProjectSettings.asset")
        if ([regex]::Matches($settings, '(?m)^  companyName: ').Count -ne 1) { throw 'ProjectSettings.asset에서 companyName을 찾지 못함' }
        $settings = $settings -replace '(?m)^  companyName: [^\r\n]*', '  companyName: EndlessBladePlay'
        Write-IfChanged "$Target\Packages\manifest.json" $manifest
        # 사본의 Unity가 MCP와 함께 필요 없어진 패키지도 정리해 다시 저장하므로, 원본이 더 새것일 때만 덮어쓴다(동기화마다 패키지를 다시 확인하지 않게).
        $lockCopy = "$Target\Packages\packages-lock.json"
        if (-not (Test-Path -LiteralPath $lockCopy) -or (Get-Item "$staged\Packages\packages-lock.json").LastWriteTimeUtc -gt (Get-Item $lockCopy).LastWriteTimeUtc) { Write-IfChanged $lockCopy $packages }
        Write-IfChanged "$Target\ProjectSettings\ProjectSettings.asset" $settings
        Copy-Tree "$PSScriptRoot\Menu" "$Target\$menu\Editor"

        [IO.File]::WriteAllText($applied, [IO.File]::ReadAllText($ready))
        Remove-Item -LiteralPath $incomplete -Force
        Write-Output "파일 반영 완료: $Target"
    }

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
