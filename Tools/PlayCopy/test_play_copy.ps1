# play_copy.ps1 자체 점검. 임시 폴더에 가짜 프로젝트를 만들어 확인하고 지운다.
$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = New-Object Text.UTF8Encoding $false
$root = Join-Path ([IO.Path]::GetTempPath()) "play_copy_test_$([guid]::NewGuid())"
$src = "$root\Game"; $dst = "$root\Game-Play"
function Put($path, $text) { [void](New-Item -ItemType Directory -Force (Split-Path $path)); [IO.File]::WriteAllText($path, $text) }
function Run([string[]]$more) { $script:out = powershell -NoProfile -ExecutionPolicy Bypass -File "$PSScriptRoot\play_copy.ps1" -Source $src -Target $dst @more; $LASTEXITCODE }
function Pass { Put "$src\Library\SendCheck.txt" '통과'; (Get-Item "$src\Library\SendCheck.txt").LastWriteTimeUtc = [DateTime]::UtcNow.AddSeconds(1) }
# 플레이용 에디터가 열린 것처럼 잠그고 보낸다(완성본과 요청만 남음).
function Send {
    Put "$dst\Temp\UnityLockfile" ''; $held = [IO.File]::Open("$dst\Temp\UnityLockfile", 'Open', 'ReadWrite', 'ReadWrite')
    try { Run } finally { $held.Dispose() }
}
function Check($ok, $what) { if (-not $ok) { throw "실패: $what`n$script:out" }; "통과: $what" }
try {
    Put "$src\Assets\a.txt" 'one'; Put "$src\Assets\a.txt.meta" 'guid'; Put "$src\Assets\Old\b.txt" 'b'; Put "$src\Assets\case.txt" 'c'
    Put "$src\Library\x" 'x'; Put "$src\.git\x" 'x'
    $real = Join-Path $PSScriptRoot '..\..'
    foreach ($f in 'Packages\manifest.json', 'Packages\packages-lock.json', 'ProjectSettings\ProjectSettings.asset') { Put "$src\$f" ([IO.File]::ReadAllText("$real\$f")) }

    Check ((Run) -eq 0) '최초 생성'
    Check ((Test-Path "$dst\Assets\a.txt.meta") -and -not (Test-Path "$dst\Library") -and -not (Test-Path "$dst\.git")) '대상 폴더만 복사'
    $null = Get-Content "$dst\Packages\manifest.json" -Raw | ConvertFrom-Json
    $null = Get-Content "$dst\Packages\packages-lock.json" -Raw | ConvertFrom-Json
    Check (-not (Select-String 'unity-mcp' "$dst\Packages\*.json") -and (Select-String 'unity-mcp' "$src\Packages\*.json")) 'MCP는 사본에서만 제외'

    Put "$dst\Assets\PlayCopy.meta" 'local'; Put "$dst\Assets\a.txt" 'edited in copy'; Put "$dst\Library\keep" 'k'
    Put "$src\Assets\new.txt" 'n'; Move-Item "$src\Assets\Old" "$src\Assets\New"; Rename-Item "$src\Assets\case.txt" 'Case.txt'
    Check ((Run) -ne 0 -and [IO.File]::ReadAllText("$dst\Assets\a.txt") -eq 'edited in copy') '검사하지 않으면 보내지 않음'
    Put "$src\Library\SendCheck.txt" '컴파일 오류'
    Check ((Run) -ne 0) '검사에서 걸리면 보내지 않음'
    Pass; (Get-Item "$src\Assets\new.txt").LastWriteTimeUtc = [DateTime]::UtcNow.AddSeconds(5)
    Check ((Run) -ne 0) '검사 뒤에 바뀌면 보내지 않음'
    (Get-Item "$src\Assets\new.txt").LastWriteTimeUtc = [DateTime]::UtcNow; Pass
    Check ((Send) -eq 0 -and (Test-Path "$dst\.play-copy-request") -and [IO.File]::ReadAllText("$dst\Assets\a.txt") -eq 'edited in copy') '에디터가 열려 있으면 요청만 남김'
    Check ((Run '-Status') -eq 0 -and "$out" -match '대기 중') '대기 상태'
    Put "$src\Assets\a.txt" 'unfinished'; Remove-Item "$dst\.play-copy-request"
    Check ((Run '-FromEditor') -eq 0) '재동기화'
    Check ([IO.File]::ReadAllText("$dst\Assets\a.txt") -eq 'one' -and (Test-Path "$dst\Assets\new.txt")) '보낸 뒤의 변경은 섞이지 않고, 변경·새 파일 반영'
    Check ((Run '-Status') -eq 0 -and "$out" -match '반영됨') '반영 확인'
    Check (-not (Test-Path "$dst\Assets\Old") -and (Test-Path "$dst\Assets\New\b.txt")) '이름 변경·삭제 반영'
    Check ((Get-ChildItem "$dst\Assets").Name -ccontains 'Case.txt') '대소문자 이름 변경'
    Check ((Test-Path "$dst\Library\keep") -and (Test-Path "$dst\Assets\PlayCopy.meta") -and (Select-String 'companyName: EndlessBladePlay' "$dst\ProjectSettings\ProjectSettings.asset")) '사본 전용 설정·캐시 유지'

    Put "$dst\Assets\a.txt" 'broken'
    Check ((Run '-Status') -eq 0 -and "$out" -match '다름') '다른 파일을 찾음'
    Put "$src\Assets\a.txt" 'two!'; Pass; $null = Send
    $held = [IO.File]::Open("$dst\Assets\a.txt", 'Open', 'Read', 'None')
    try { Check ((Run '-FromEditor') -ne 0 -and (Test-Path "$dst\.play-copy-incomplete")) '잠긴 파일이면 실패 표시' } finally { $held.Dispose() }
    Check ((Run '-FromEditor') -eq 0 -and [IO.File]::ReadAllText("$dst\Assets\a.txt") -eq 'two!' -and -not (Test-Path "$dst\.play-copy-incomplete")) '다시 실행해 복구'

    cmd /c mklink /J "$dst\Assets\link" "$src\Assets\New" | Out-Null
    Check ((Run '-FromEditor') -ne 0 -and (Test-Path "$src\Assets\New\b.txt")) '정션이 있으면 거부하고 원본 유지'
    cmd /c rmdir "$dst\Assets\link"

    Remove-Item "$dst\.play-copy"; Pass
    Check ((Run) -ne 0 -and (Test-Path "$dst\Assets\a.txt")) '표식 없는 폴더는 거부'
}
finally { if (Test-Path $root) { Remove-Item -LiteralPath $root -Recurse -Force } }
