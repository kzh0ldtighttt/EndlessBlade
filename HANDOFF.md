# HANDOFF

> 2026-12-14 정리본(해결·중복된 기록 삭제, 같은 주제는 최신 내용 하나로 합침). 정리 전 전체본은 git **0e429d1**의 HANDOFF.md, 더 이전 기록(폐기된 2D 무대·RenderTexture 방식)은 **acdb900**. 버전별 변경 요약은 CHANGELOG.md.

## 현재 상태 (v0.19.4)

### 기본
- Unity 6000.4 / URP 17.4 / 세로 1080x1920 / Input System. 씬: TitleScene(0) → CustomizeScene(1, 구 SampleScene) → RefinementScene(2, 구 TestScene). 이름은 모두 GUID를 유지한 채 바꿈.
- git: GitHub private **kzh0ldtighttt/EndlessBlade**. main = 초기 설정, **dev = 작업 브랜치**. 자동 백업: 작업 스케줄러 "EndlessBlade Git Autosave"가 1시간마다 dev에 변경이 있으면 `auto-backup: 시각`으로 커밋·push(C:/Users/503-/.claude/scripts/git-autosave.*). 정식 커밋은 의미 있는 메시지로. 깨진 참조 refs/codex/turn-diffs 때문에 git 경고가 나옴(push는 됨).
- 외부 패키지(Hovl Studio·MagicMandalaVFX·Vefects)는 `Assets/ThirdParty/`(새 패키지도 여기). VfxCatalog.cs에 경로가 하드코딩돼 있어 옮기면 같이 수정.
- 스크립트 폴더: Runtime/<씬>/<기능>, 공용은 Common, 순수 코드·SO 정의는 Core. 옮길 땐 AssetDatabase.MoveAsset(GUID 유지). execute_code는 코드에 AssetDatabase.DeleteAsset 글자만 있어도 막힘 → 사용자가 요청한 삭제는 셸 rm(파일+.meta) 후 Refresh. StartAssetEditing 안에서 방금 옮긴 폴더 속 파일을 또 옮기면 실패 → 따로 호출.
- 3D 모델 형식은 FBX/GLB만(USDZ는 hook + UsdzImportBlocker로 차단).

### 공용
- 터치 효과 TouchRipple(Prefabs/UI/TouchRipple.prefab, Overlay Canvas 정렬 1001, 씬마다 하나): 링 모양·색·투명도(0.275) = 자식 `Ring` Image(비활성 템플릿, 켜서 미리보기 가능), 크기 40→160·0.35초·풀 8개 = 인스펙터. 이미지 Art/UI/Sprites/touch_ripple.png(Hovl Circle2 흰색 사본, 원본은 그대로). 터치와 마우스가 함께 들어오는 기기는 터치만 사용.
- 씬 전환 = Screen Fader(ScreenFader 프리팹, Canvas 1000). 커서 = CursorController 프리팹(두 씬에 있고 첫 번째만 유지).
- 커서: 하드웨어 커서 64px 원본 유지(**결정됨, 다시 묻지 말 것**). Windows 하드웨어 커서는 약 32px×배율 상한 → 키우려면 UI 이미지 커서 또는 ForceSoftware(약 1프레임 지연).
- 레트로 팔레트 후처리 = Rendering/TitlePalette/TitlePalettePass.cs. 모든 씬의 MainCamera 태그 카메라에 AfterRenderingPostProcessing으로 걸림(Customize는 UI 포함). 값은 Resources/TitleRetroSettings.mat, 볼륨은 씬별.

### TitleScene
- 아무 곳이나 누르면 TitleStart: clang_1 → 0.3초 → 0.7초 페이드(화면·BGM 함께) → **RefinementScene(임시, 2026-12-14 사용자 요청 — 되돌리려면 TitleScene의 TitleStart.nextScene = CustomizeScene)** → 0.5초 밝아짐. BGM = `Title BGM`(Title.wav 반복).- 로고 = `Endless Blade Logo` Image(Art/UI/EndlessBladeTitleLogo.png). 짙거나 화려한 테두리 금지(금빛 테두리는 사용자가 "촌스럽다"며 취소).
- legacy Animation이 Transform을 덮어씀: 검 부유는 `Sword Hover`(TitleSwordHoverLoop, y 0~+0.08) → 검 위치는 `Title Sword`, 메쉬 오프셋은 `TitleSword_Full`에서 수정. `Title Motion`(TitleAtmosphereLoop)의 Suspended Fragments/Stone 1~6은 클립이 위치를 정함(옮기려면 클립 수정). Orbit Comet은 `Orbit Comet Root`를 옮기고, 혜성의 씬 위치는 궤도 시작점 (1.17, 2.53, -0.06)과 같아야 트레일에 순간이동 자국이 안 남음. Gold Contacts도 같은 방식.
- 랜턴 깜빡임 = LightPulse(최대 밝기는 Light Intensity, 폭·속도는 LightPulse). 타이틀 연출(Mandala·Fire·Trails)은 사용자 지시로 범위에서 제외.

### CustomizeScene (2.5D)
- 화면 구조: MainCanvas(Screen Space-Camera, Main Camera = Overlay 직교) + PreviewCamera(Base, 원근, 레이어 SwordPreview). RenderTexture 없음. StageRig는 매 프레임 카메라 구도·스테이지 스케일만 맞춤(편집 화면 = 플레이 화면). 렌즈 시프트 (0, -by/Hc).
- 벽·천장·장식은 Hierarchy에서 직접 수정(코드가 배치 안 함). FloorGroup은 검 이동·줌을 따라감(SwordPreviewView.FloorFollows). 안개 = StageFogControl.density(기본 0.45). 그림자는 꺼 둠(Directional shadows=None, 다시 켜려면 Soft).
- 배경 ui_assembly_bg_hole.png = Sprite Multiple 3분할(Bg_Bottom 0~30% / Bg_Mid / Bg_Top 94~100%). 뒤로 화살표·칸 테두리·RESET/보라 버튼 그림은 이미지 속 그림, 실제 버튼은 그 위 투명 오브젝트.
- 검 조작: 기본 위치·자세 = SwordPreviewRig/SwordAnchor Transform(Scene에서 맞춤, 미리보기는 저장 안 됨). 좌클릭·한 손가락 드래그 = 회전, 휠·핀치 = 줌, 우클릭·두 손가락 = 이동, 더블 클릭·탭 = 부드럽게 초기화(가까운 면), RESET = 즉시 초기화 + 파츠를 인벤토리로. 기본 기울기 30°·회전 -30°(OrbitState.DefaultTilt/DefaultSpin, 썸네일도 같음). 줌·이동 값은 SwordPreviewView 인스펙터.
- 파츠 부착(PartPlacementController, 244줄 — 200줄 규칙 초과, 커서 썸네일 분리 후보): PC 클릭-클릭 + 드래그, 모바일 0.4초 길게 눌러 집기. 집으면 가까운 면으로 회전, 집은 손가락만 따라감. 놓으면 소켓 축 시작점에서 검 로컬 -y로 미끄러져 끼움(그동안 입력 무시), 빈 곳에 놓으면 즉시 복귀. 보석 소켓은 가드 앞/뒤 2개(카메라를 향한 쪽에만 붙음). 교체로 빠진 파츠는 원래 칸으로.
- 파츠: BladeA·GuardA·HandleA·Ornament(파랑)·OrnamentRed. B 세트 정의(BladeB·GuardB·HandleB.asset)도 있음 — BladeB 소켓은 BladeA 복사본이라 블레이드 에디터로 조정 필요. Art/Models/Title 모델은 칼 파츠가 아님(블레이드 에디터에 불러오지 말 것). 칼 파츠 VARCO 결과는 사용자가 전용 플로우로 정리할 예정.
- 부착 이펙트(AttachFx): AttachBurst_Metal_Hovl2 / Gem_Hovl2(Hovl Holy hit 복제, 원형 충격파 제거, 스케일 0.15). 보석 색은 GemTintTargets에 지정한 파티클에만 곱함. 이전 프리팹(AttachBurst_Metal/Gem, *_Hovl)은 남겨 둠 — 슬롯만 바꾸면 복귀. 보라 링(부착 가능 표시)은 사용자 요청으로 삭제.
- Ok 버튼 → RefinementScene: 칼날·가드·손잡이가 붙어야 눌림. CustomizeExit: SwordLoadout.Current 저장 → 입력 잠금 → FloorFollows=false → SlideAway 6개(위로 200 / 아래로 650 / FloorGroup 아래로 3) → 0.15초 뒤 ScreenFader로 nextScene. 거리·시간은 각 SlideAway 인스펙터.
- 저장: SwordRecord.ornaments 구조만 있고 저장/불러오기는 미구현.

### 에디터 도구
- 블레이드 에디터(Scene 뷰 오버레이, Scripts/Editor/BladeEditor): [칼날 칸][불러오기][저장][가드 칸][가드 저장][핸들 칸]. 저장 = 파츠 포즈를 소켓 값으로 역계산해 BladeFit(Data/Parts/BladeFits/<칼날>_Fit.asset)에 기록. BladeFit = 칼날 소켓(가드·핸들 자리)만, 보석 자리 = 가드 PartDefinition.sockets(공용). 가드·핸들 칸은 미리보기만(저장 안 됨). 기존 Blade Socket Editor 창은 지우지 말 것(fit이 있는 칼날엔 반영 안 됨). 보석을 핸들에 종속할지 미정.
- VFX 미리보기(메뉴 EndlessBlade/VFX 미리보기 또는 Scene 뷰 "VFX" 버튼): 별도 공간, 원본 수정 없음. TrailRenderer가 미리보기에서 안 그려져 띠 메쉬를 직접 그림(실제와 다를 수 있음). 최소화 버튼은 VfxWindowChrome이 Win32로 켬(창 제목 "VFX 미리보기"로 찾음 — 제목을 바꾸면 같이). GetWindow는 최소화를 풀어 버리니 상태 확인은 Resources.FindObjectsOfTypeAll로.
- Setup Stage 3D / Setup Part System: **플레이 중 실행 금지**. 기존 Stage가 있으면 참조만 다시 연결.

### Web 테스트 배포 (v0.19.4)
- Unity 메뉴로 빌드하면 127.0.0.1 포트 8081 서버를 필요시 시작하고 자동 배포한다. 직접 Build() 호출과 배치 빌드는 배포하지 않는다.
- 모바일 테스트는 프로젝트 루트에서 `pwsh -File Tools/WebDeploy/mobile.ps1` 실행. Builds/cloudflared.exe 필요. 8082 전용 서버로 최신 빌드만 공유하며 Builds/mobile-tunnel.log의 새 주소에 /test/를 붙인다. 터널 재시작 시 새 주소로 QR을 다시 만들어야 한다. 링크 소지자는 인증 없이 접근할 수 있다.
- 재련 씬 Main Camera에서 Depth Texture와 Opaque Texture를 On으로 유지한다. Mobile 기본값으로 돌리면 타격 불똥이 사라진다. 20261214-170138-ebfd437 빌드에서 Edge로 두 차례 타격 시 불똥 확인.
- 빌드 = 메뉴 EndlessBlade/Web 테스트 빌드 (재련 씬)(Editor/WebTestBuild.cs, 배치 모드 -executeMethod WebTestBuild.BuildFromCommandLine) → Builds/WebTest/<yyyyMMdd-HHmmss-sha>/ + build-id.txt. 씬 목록·Android 설정 안 건드림, 끝나면 원래 플랫폼 복귀. 첫 빌드 25분, 이후 12분(data 148MB Brotli 압축만 8분).
- 배포 = `node Tools/WebDeploy/deploy.mjs [빌드] --root <문서 루트> --base-url <URL>`: builds/<rev>/ 업로드(있으면 거부) → HTTP 검증(바이트·br·wasm) → test/index.html 원자 교체(<base>로 리비전 참조 + 빌드 ID 라벨). 로컬 호스트 serve.mjs(8080), 자체 검사 selftest.mjs. 실제 HTTPS 호스팅은 미연결.
- WebGL 빌드는 Mobile 품질만 포함한다. PC 품질까지 포함하면 추가 조명의 그림자 텍스처와 샘플러가 맞지 않아 브라우저가 메시 그리기를 거부했다. 20261214-164813-ebfd437 빌드에서 Edge로 화로·모루·작업대 표시 확인. 로컬 주소는 http://127.0.0.1:8081/test/ 이며 모바일 실기기 터치는 미검증.

### RefinementScene
- v0.18.1~2: 가열 3초, 작업 중 완전 냉각 30초(열량 25% 하한), 완성 후 3초 냉각, 원석→칼날 같은 메시 보간(칼날 UV 기준 표면). 화로 깊이 0.35m, 모루 상판 접근 0.17m. 주 조명 소프트 그림자.

- 대장간 씬. 구상도 = 프로젝트 루트 UI/가공.png. **원석 가열·타격(v0.18.0)** = Forging 오브젝트(ForgingController + 순수 로직 Core/ForgingSession·OreShapes·BladeProfile). 터치 지점·콜라이더: Props/Forge/{Touch,HeatSpot,OutSpot}, Props/Anvil/{Touch,OreSpot}, Props/Hammer/{Touch,StrikeFace}+HammerRig, Forging/Tongs(TongsRig, Grip, PH_TongsModel), Forging/Ore(OreView·HeatGlow, PH_OreModel, Touch, FinishedBlade=BladeA.glb). 원석 임시 메쉬·재질 = Art/Models/_Placeholder. HUD = Prefabs/UI/PH_ForgingHud.prefab. 테스트 = Scripts/Tests/EditMode(ForgingSessionTests).
- 플레이 중 SwordSpot 검은 숨김(ForgingController.hideInPlay) — 사용자: 검은 에디터 값 조정용 배치.
- Main Camera FOV 60, (0.15, 2.0, -1.55)에서 (0, 0.65, 0.4)를 내려다봄. SwordSpot(0.622, 0.667, 0.798) → **Sword(LoadoutSword, [SelectionBase], 로컬 (0,0,0.0914)) → Parts(SwordAssembly)**(v0.17.2 구조): SwordLoadout.Current(없으면 BladeA·GuardA·HandleA)를 Parts에 조립하고 길이 1.25·손잡이 원점 보정은 **Parts에만** 적용 → SwordSpot·Sword 위치·회전·크기는 씬 값이 플레이에 그대로 쓰임. **Parts 아래 파츠는 플레이 시작 때 다시 조립되므로 파츠를 직접 옮기지 말 것**(검을 옮기려면 Sword). 미리보기를 다시 만들려면 LoadoutSword.Build()를 에디터에서 호출. 칼날은 모루 상판에 닿고(틈 1mm 이내) 가드·손잡이는 모루 뒤쪽 끝 밖 — 기본 파츠 기준(다른 가드는 살짝 뜨거나 묻힐 수 있음). Directional(보라 0.35), 환경광 Flat.
- **화로(v0.19.3)**: Forge.glb = 장작·불꽃 없는 숯 바닥 화로(GUID 유지). 장작 = Firewood.glb(Forge 자식, 로컬 (0,0.37,-0.025)·yaw 90·스케일 0.2, 숯 바닥 뒤편이라 원석 경로와 안 겹침). 화로 안쪽(모델 단위): 바닥 y 0.375, 폭 ±0.215, z +0.15~-0.13. Firewood 3,548 tris(+18%, 감소 시 구멍).
- 소품 11개 = Art/Models/Refinement/*.glb(VARCO 플로우 Refinement 386c7a59). 대부분 yaw 180(천 0). **Anvil(v0.17.2)**: 뿔·받침 일체형, (0,0,0.1)·yaw 150·스케일 1.25(사용자 조정). **ArchWall_0~2(v0.17.1)**: 앞면 로컬 +X라 yaw 90, 높이 3.42m. 배치 스케일(최대 변 1m 기준): 모루 1.6, 화로 2.2, 작업대 1.6, 벽 4, 기둥 3, 바닥 2, 깃발 1.5, 사슬 1.3, 통 0.8, 천 0.7, 망치 0.55.
- 불·빛(v0.17.0, 미완): Environment/Fx의 ForgeFlames·ForgeEmbers·CoalFlames, ForgeFire·CoalGlow 조명에 LightFlicker(v0.17.3: 밝기 intensity가 Light Intensity를 덮어씀, minScale, 주기 period 0.67초 — 이전 속도의 1/4). 불 소리 = ForgeFlames(SFX_FireMedium_L)·CoalFlames(SFX_FireSmall_L) 안의 AudioSource(Vefects 프리팹, 3D, 반복), 전체 볼륨 = Environment/Fx의 SfxVolume(플레이 중에만 적용, 소리별 비율은 각 AudioSource Volume). GlobalVolume(Art/Materials/RefinementVolume.asset, Bloom·Vignette) — 카메라 후처리는 꺼 둠.

## 다음 할 일 (우선순위 순)
- (2026-12-14) Web 빌드 검은 화면 원인 → 모바일 터치 검증. HTTPS 호스팅 정보를 받으면 실제 배포.
0. **재련 1인칭 개편(2026-12-14 사용자 7개 요구, 진행 중)**: ① 완성 칼날도 직전 열·색·발광 이어받아 서서히 식고 다 식으면 완료(그동안 입력 없음) ② HUD 타격 횟수 숨김(안내만) ③ 1인칭 이동·시점(모바일), 작업 지점 가까이에서만 집기·가열·타격, 집게·원석은 손을 따라옴 ④ 왼손 집게로 원석을 모루에 눌러 고정 + 오른손 망치, 손은 임시 도형 ⑤ 타격 프레임에 금속음+스파크 VFX 1회(기존 VFX 재사용, 인스턴스 재사용) ⑥ 망치 강도에 비례한 원석·집게 끝 불규칙 진동(빠른 감쇠) ⑦ 망치를 위·뒤로 크게 들어 빠르게 내려치고 짧은 반동 후 복귀, 카메라·모루 관통 금지. 검증은 1인칭으로 처음~완료 한 번에.
1. RefinementScene 불 이펙트 문제
   - ① 화로 불꽃 파티클이 캡처에 안 보임(재생 중·66개, 뷰포트 x 0.01로 왼쪽 끝) → Scene 뷰로 위치 확인, 화로 앞쪽으로 당기기.
   - ② 불 이펙트를 넣은 뒤 캡처 화면 전체가 오돌토돌함(후처리를 꺼도 같음, 원인 미확인 — 캡처 압축일 수도) → Game 뷰에서 직접 확인.
2. 소품 2개 교체(ArchWall v0.17.1, Forge v0.19.3 완료): CoalBarrel(회색 번짐·테두리)·Workbench(덧붙은 덩어리). 절차: 이미지 검수 → 3D → get_output_downloads(glb, pivotToBottom) → 블렌더 검수(6방향 + 열린 경계 엣지) → 같은 이름 .glb 덮어쓰기(GUID 유지) → bounds로 축·yaw 확인(ArchWall은 90° 달랐음) → 캡처.
3. RefinementScene 구도·조명·소품 위치는 사용자 확인 대기, 가공 기능은 기획 대기. Customize → Ok → Refinement 경로는 v0.17.2 Sword 구조 변경 후 미검증(타이틀 → 재련 기본 검 경로만 플레이로 확인).
   - VARCO Refinement 플로우의 Anvil 프롬프트는 받침 포함 버전으로 바뀌어 있음(이전 프롬프트: 직사각형 돌 작업대). 다시 만들 땐 한 프롬프트에 한 오브젝트만.
4. 미검증: UsdzImportBlocker(콘솔 에러 없는지, 더미 .usdz가 휴지통으로 가는지) / 부착 슬라이드(사용자 눈 확인) / Codex가 고친 v0.2.0 변경(바닥 따라오기·가까운 면 회전·보석 앞뒤) / 실기기 마우스·터치 입력 / 가드가 있을 때 핸들 위치.
5. 코드 리뷰(2026-12-10)에서 남은 주의점: SwordAnchor 미리보기 교체는 재컴파일 시 사라짐 / BladeFit을 복제된 칼날끼리 공유하면 저장 시 한쪽 값 소실(BladeEditorActions.cs:44) / SwordAnchor가 있으면 SwordPreviewView.mirrored·Orbit.Tilt 무시.
6. 사용자 삭제 대기(MCP 삭제 차단): Assets/_Recovery(크래시 복구 씬), 빈 Data/Parts/BladeFits/BladeA_Fit.asset, Assets/Readme.asset·TutorialInfo·Screenshots. BladeB_Fit에 남은 옛 GuardA 보석 항목은 무시됨.
7. 나중: 벽·바닥 텍스처 VARCO 재생성, 그림자 재도입 여부, 기획 남은 것(능력치 계산·재단조·연마·저장·훈련 정산).

## 주의 (실수했던 것)
- 스크립트 수정·Refresh 직후 바로 플레이하면 플레이 중 도메인 리로드가 한 번 더 일어나 비직렬화 필드(ForgingController._session)가 null → NRE 반복. 컴파일이 끝난 걸 확인하고 플레이할 것.
- MCP execute_code 왕복이 약 4초라 프레임 단위 검증(연타·타격마다 변형)은 EditorApplication.update 콜백 드라이버로 Unity 안에서 돌리고 결과를 파일로 남겨 읽을 것(플레이 종료 시 콜백 스스로 해제).
- 플레이 중 코드 수정은 적용 안 됨. MCP 리프레시 중 Unity가 잠시 끊기면 기다렸다 재시도.
- 씬에 직렬화된 값이 코드 기본값보다 우선 → 기본값을 바꿀 땐 SerializedObject로 씬 값도 갱신.
- 테스트 전에 대상 에셋 원본을 스냅샷하고 사용자 데이터는 건드리지 말 것(테스트 되돌리기가 사용자의 BladeB_Fit을 비워 git으로 복구한 적 있음).
- 임시 에디터 스크립트는 try/finally로 정리(예외로 중단돼 씬에 BladeA 복제본이 남은 적 있음).
- Claude가 못 풀어 Codex가 푼 문제(v0.2.0: 바닥 안 따라옴, StageRig가 벽을 매 프레임 덮어씀) → 비슷한 문제는 "코드가 매 프레임 배치" 대신 데이터/Hierarchy 쪽 해결을 먼저 고려.
- 렌즈 시프트 같은 값은 추정으로 바꾸지 말고 로그 + 캡처로 확인(여러 번 되돌린 적 있음).
- 캡처: manage_camera는 카메라 스택을 못 잡음 → 플레이 중 코루틴(WaitForEndOfFrame → ScreenCapture.CaptureScreenshotAsTexture). 편집 모드 Camera.Render는 Base 카메라만 그림. Overlay Canvas는 Camera.Render에 안 잡힘(임시로 ScreenSpaceCamera로 바꾸고 finally로 원복). Unity 창이 앞에 있어야 저장됨. 사용자가 Game 창을 조작 중이면 입력이 섞임(모르는 터치 링이 보이면 그 캡처는 판정 제외).
- Unity가 비활성(포커스 없음)이면 에디터 틱이 멈추고(ExecuteAlways Update·delayCall 안 돎) 입력 시뮬레이션의 버튼 누름도 안 먹힘 → 내부 메서드를 직접 부르거나 사용자 확인.
- 입력 시뮬레이션: InputSystem.QueueStateEvent(Mouse.current, new MouseState{buttons=1}) 후 잠시 뒤 0. 프레임별 기록은 Application.onBeforeRender(끝나면 해제). asm.AutoAttach는 인벤토리에서 빼지 않으므로 테스트에선 Inventory.Take 후 붙일 것.
- PrefabUtility.SaveAsPrefabAssetAndConnect의 반환값은 프리팹 에셋(씬 인스턴스 아님) → 씬 참조엔 씬 오브젝트를 다시 찾아 연결.
- 씬 로딩 직후 첫 프레임 unscaledDeltaTime이 0.3초 이상 → ScreenFader는 프레임당 최대 1/30초로 제한.
- 방향성 조명은 type==Directional로 찾기(FindAnyObjectByType<Light>는 랜턴을 잡음).
- BladeFit은 소켓 배열을 통째로 저장 → 공용 PartDefinition 소켓을 바꾸면 그 칼날은 다시 저장해야 반영. 파츠 크기(localScale)는 저장 안 함.
- execute_code에서 프로젝트 타입은 Assembly-CSharp가 아니라 **EndlessBlade.Runtime** 어셈블리에 있음 → System.Type.GetType("X, Assembly-CSharp")는 null. AppDomain 어셈블리를 돌며 GetType으로 찾을 것.
- 코드로 EditorSceneManager.OpenScene을 부르면 저장 확인 없이 현재 씬이 닫힘 → 먼저 isDirty 확인·저장. 사용자가 에디터에서 동시에 수정 중일 수 있음(2026-12-14: 작업 중 모루 스케일·천·석탄 통 위치를 사용자가 바꿈).
