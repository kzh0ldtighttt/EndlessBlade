# 플레이 전용 사본

작업용(`EndlessBlade`)을 고치는 동안 플레이용(`EndlessBlade-Play`)에서 마지막으로 동기화한 버전을 테스트한다. 두 폴더는 파일을 공유하지 않는다.

## 최초 생성과 열기
```
powershell -ExecutionPolicy Bypass -File Tools\PlayCopy\play_copy.ps1 -Open
```
원본 옆에 `<원본 이름>-Play`를 만들고 Unity로 연다. 첫 실행은 자체 Library를 만드느라 몇 분 걸린다. 다음부터는 같은 명령이나 Unity Hub로 연다(명령은 열기 전에 동기화도 한다).

## 평소 동기화
- **작업이 끝났을 때:** 작업용 메뉴 **EndlessBlade/플레이용 전송 검사**가 "통과"인지 보고 `play_copy.ps1`을 옵션 없이 실행한다. 검사하지 않았거나, 걸렸거나, 검사 뒤에 파일이 바뀌었으면 보내지 않는다(`-Open`이면 동기화 없이 열기만 한다).
- 보내는 순간의 파일을 사본의 `.play-copy-staged`에 떠 두고 그것만 반영하므로, 그 뒤 원본을 고쳐도 섞이지 않는다. 플레이용 에디터가 열려 있으면 요청만 남기고, 에디터가 스스로 동기화한다. 플레이 중이면 Play를 끈 뒤 시작한다.
- **반영 확인:** `play_copy.ps1 -Status`가 대기 중·반영됨·다름을 알려 준다.
- **직접 할 때:** 플레이용의 Play를 끄고 메뉴 **EndlessBlade/원본에서 동기화**.
- Console에 "[PlayCopy] 동기화 완료"가 나오면 Play를 누른다. 끝나면 항상 재련 씬(RefinementScene)이 열리고, Play도 어떤 씬이 열려 있든 재련 씬에서 시작한다(다른 씬으로 바꾸려면 Menu/PlayCopyMenu.cs의 ScenePath).
- 직접 동기화해도 **마지막으로 보낸 완성본**이 반영된다. 사본에서 고친 것은 동기화 때 사라진다.

## 실패했을 때
창 제목이 "[플레이용 - 동기화 미완료]"가 된다. 원인을 해결하고 메뉴를 다시 실행한다. 컴파일 오류로 메뉴가 없으면 플레이용 에디터를 닫고 위 명령을 실행한다.

## 사본에만 다른 것 (동기화 때마다 다시 적용)
- `Assets/PlayCopy`: 메뉴와 창 제목. 원본 = `Tools/PlayCopy/Menu`
- 패키지 목록에서 Unity MCP 제외: 작업 명령은 작업용 에디터로만 간다.
- companyName = EndlessBladePlay: PlayerPrefs(환경설정·배치)와 저장 폴더가 작업용과 분리된다.
- 에디터 로그 = 사본의 `Logs/Editor.log`(명령으로 열었을 때)

점검: `Tools/PlayCopy/test_play_copy.ps1`(임시 폴더만 사용)
