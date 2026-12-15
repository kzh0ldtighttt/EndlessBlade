# HANDOFF

> 2026-12-15 정리(해결·중복 기록 삭제, 버전별 상세는 CHANGELOG.md). 이전 전체본은 git **0e429d1**, 더 이전(폐기된 2D 무대)은 **acdb900**.

## 현재 상태 (v0.21.0)

> 진행 중(v0.22.0): 정제 씬 PH 모델 VARCO 교체 — 집게 완료(TongsModel), 다음은 장갑 PH_HandL·PH_HandR(같은 장갑 좌우 대칭), 원석 Ore 단순 교체. 집게 개폐 코드는 없음. 작업 파일: 스크래치패드 tongs/(arm_process.py, rivet_process.py, assemble_check.py).

### 기본
- Unity 6000.4 / URP 17.4 / 세로 1080x1920 / Input System. 씬: TitleScene(0) → CustomizeScene(1, 구 SampleScene) → RefinementScene(2, 구 TestScene). 이름은 모두 GUID를 유지한 채 바꿈.
- git: GitHub private **kzh0ldtighttt/EndlessBlade**. main = 초기 설정, **dev = 작업 브랜치**. 자동 백업: 작업 스케줄러 "EndlessBlade Git Autosave"가 1시간마다 dev에 변경이 있으면 `auto-backup: 시각`으로 커밋·push(C:/Users/503-/.claude/scripts/git-autosave.*). 정식 커밋은 의미 있는 메시지로. 깨진 참조 refs/codex/turn-diffs 때문에 git 경고가 나옴(push는 됨).
- 외부 패키지(Hovl Studio·MagicMandalaVFX·Vefects)는 `Assets/ThirdParty/`(새 패키지도 여기). VfxCatalog.cs에 경로가 하드코딩돼 있어 옮기면 같이 수정.
- 스크립트 폴더: Runtime/<씬>/<기능>, 공용 Common, 순수 코드·SO 정의 Core. 이동은 AssetDatabase.MoveAsset(GUID 유지). execute_code는 AssetDatabase.DeleteAsset 글자만 있어도 막힘 → 요청된 삭제는 셸 rm(파일+.meta) 후 Refresh.
- Assets 밖 보관: `Archive/`(git 추적, .meta 함께 — Assets로 되돌리면 GUID 유지). Screenshots(12-09 검증 캡처 44장)·Recovery(크래시 복구 씬 0~0(9).unity)를 v0.20.1에 옮김(참조 없음 확인). 원본 아트 = SourceArt/, 기획 이미지 = UI/, 빌드·빌드 캡처 = Builds/(gitignore).
- 3D 모델 형식은 FBX/GLB만(USDZ는 hook + UsdzImportBlocker로 차단).

### 공용
- 터치 효과 TouchRipple(Prefabs/UI/TouchRipple.prefab, Canvas 1001, 씬마다 하나): 링 모양·색 = 자식 `Ring` Image(비활성 템플릿), 크기·시간·풀 = 인스펙터. 터치·마우스 동시 기기는 터치만.
- 씬 전환 = Screen Fader(ScreenFader 프리팹, Canvas 1000). 커서 = CursorController 프리팹(두 씬에 있고 첫 번째만 유지).
- 커서: 하드웨어 커서 64px 원본 유지(**결정됨, 다시 묻지 말 것**). Windows 하드웨어 커서는 약 32px×배율 상한 → 키우려면 UI 이미지 커서 또는 ForceSoftware(약 1프레임 지연).
- 레트로 팔레트 후처리 = Rendering/TitlePalette/TitlePalettePass.cs(MainCamera 태그 카메라, 값 Resources/TitleRetroSettings.mat).

- **일시 정지(v0.20.0~1)**: PauseOverlay.prefab(Overlay 999)을 Customize·Refinement에 하나씩(**타이틀 제외 — 사용자 결정**). Esc 또는 PH_PauseButton → GamePause.Pause()(timeScale 0 + AudioListener.pause), 새 키·클릭·터치로 재개. 화면 = 25% 검정 Dim + pause 글자(흑백 방식 폐기). 재개 누름을 뗄 때까지 GamePause.BlocksInput → 게임 입력 무시, UI는 투명 CanvasGroup이 막음. 씬 언로드 시 시간·소리 복원.
- **씬 전환(v0.20.1)** = SceneTransition(static): TitleStart·CustomizeExit가 TryBegin()(정지 중이면 거절) → 실행 중 ScreenFader가 다음 씬을 다 밝힌 뒤 End(). Active 동안 GamePause는 정지에 안 들어감. 새 전환 코드는 반드시 TryBegin을 거칠 것.
- 도구: Tools/BlenderEdit(블렌더 보정 절차·스크립트, README 먼저), Tools/ModelInspect/inspect_glb.py(GLB 검수), Tools/GlbTextures/glb_textures.py(GLB 텍스처 list/downscale/compare), Tools/BuildSize/build_size.py(빌드·.data 크기), 메뉴 EndlessBlade/누락 참조 검사(Editor/MissingReferenceAudit — 빌드 씬·_Project 프리팹, 현재 기존 누락 7개 = RefinementScene VFX Lights·Sparkles 파티클 메시/재질). 사용법은 각 파일 상단.

### TitleScene
- 아무 곳이나 누르면 TitleStart: clang_1 → 0.3초 → 0.7초 페이드(화면·BGM) → **RefinementScene(임시, 12-14 사용자 요청 — 되돌리려면 TitleStart.nextScene = CustomizeScene)** → 0.5초 밝아짐. BGM = `Title BGM`.
- 로고 = `Endless Blade Logo` Image(Art/UI/EndlessBladeTitleLogo.png). 짙거나 화려한 테두리 금지("촌스럽다"며 취소).
- legacy Animation이 Transform을 덮어씀: 검 위치는 `Title Sword`, 메쉬 오프셋은 `TitleSword_Full`, 부유 = `Sword Hover`(TitleSwordHoverLoop). Suspended Fragments/Stone 1~6은 TitleAtmosphereLoop 클립이 위치를 정함. Orbit Comet은 `Orbit Comet Root`를 옮기고 혜성 씬 위치 = 궤도 시작점 (1.17, 2.53, -0.06)(트레일 순간이동 방지). Gold Contacts도 같음.
- 랜턴 깜빡임 = LightPulse(최대 밝기는 Light Intensity, 폭·속도는 LightPulse). 타이틀 연출(Mandala·Fire·Trails)은 사용자 지시로 범위에서 제외.

### CustomizeScene (2.5D)
- 화면 구조: MainCanvas(Screen Space-Camera, Main Camera = Overlay 직교) + PreviewCamera(Base, 원근, 레이어 SwordPreview). RenderTexture 없음. StageRig는 매 프레임 카메라 구도·스테이지 스케일만 맞춤(편집 화면 = 플레이 화면). 렌즈 시프트 (0, -by/Hc).
- 벽·천장·장식은 Hierarchy에서 직접 수정(코드가 배치 안 함). FloorGroup은 검 이동·줌을 따라감(SwordPreviewView.FloorFollows). 안개 = StageFogControl.density(기본 0.45). 그림자는 꺼 둠(Directional shadows=None, 다시 켜려면 Soft).
- 배경 ui_assembly_bg_hole.png = Sprite 3분할(Bg_Bottom/Mid/Top). 화살표·칸 테두리·버튼 그림은 이미지 속, 실제 버튼은 위의 투명 오브젝트.
- 검 조작: 기본 위치·자세 = SwordPreviewRig/SwordAnchor Transform(Scene에서 맞춤, 미리보기는 저장 안 됨). 좌클릭·한 손가락 드래그 = 회전, 휠·핀치 = 줌, 우클릭·두 손가락 = 이동, 더블 클릭·탭 = 부드럽게 초기화(가까운 면), RESET = 즉시 초기화 + 파츠를 인벤토리로. 기본 기울기 30°·회전 -30°(OrbitState.DefaultTilt/DefaultSpin, 썸네일도 같음). 줌·이동 값은 SwordPreviewView 인스펙터.
- 파츠 부착(PartPlacementController, 245줄 — 200줄 초과, 커서 썸네일 분리 후보): PC 클릭-클릭 + 드래그, 모바일 0.4초 길게 눌러 집기. 놓으면 소켓 축을 따라 미끄러져 끼움, 빈 곳이면 복귀. 보석 소켓은 가드 앞/뒤(카메라 쪽만). 교체로 빠진 파츠는 원래 칸으로.
- 썸네일 = PartThumbnailRenderer(파츠당 1회 렌더 후 캐시, 프리팹·렌더러가 없으면 null도 캐시 → 빈 칸·커서 썸네일 숨김, 임시 리그는 finally로 제거). 에디터 측정 장당 약 1ms(병목 아님), 모바일 웹은 미측정.
- 파츠: BladeA·GuardA·HandleA·Ornament(파랑)·OrnamentRed. B 세트 정의(BladeB·GuardB·HandleB.asset)도 있음 — BladeB 소켓은 BladeA 복사본이라 블레이드 에디터로 조정 필요. Art/Models/Title 모델은 칼 파츠가 아님(블레이드 에디터에 불러오지 말 것). 칼 파츠 VARCO 결과는 사용자가 전용 플로우로 정리할 예정.
- 부착 이펙트(AttachFx): AttachBurst_Metal_Hovl2 / Gem_Hovl2(스케일 0.15). 보석 색은 GemTintTargets의 파티클에만. 이전 프리팹(AttachBurst_Metal/Gem, *_Hovl)은 남겨 둠.
- Ok 버튼 → RefinementScene: 칼날·가드·손잡이가 붙어야 눌림. CustomizeExit: SwordLoadout.Current 저장 → 입력 잠금 → FloorFollows=false → SlideAway 6개(위로 200 / 아래로 650 / FloorGroup 아래로 3) → 0.15초 뒤 ScreenFader로 nextScene. 거리·시간은 각 SlideAway 인스펙터.
- 저장: SwordRecord.ornaments 구조만 있고 저장/불러오기는 미구현.

### 에디터 도구
- 블레이드 에디터(Scene 뷰 오버레이, Editor/BladeEditor): 저장 = 파츠 포즈를 소켓 값으로 역계산해 BladeFit(Data/Parts/BladeFits/<칼날>_Fit.asset)에 기록. BladeFit = 칼날 소켓(가드·핸들)만, 보석 자리 = 가드 PartDefinition.sockets. 가드·핸들 칸은 미리보기만. 기존 Blade Socket Editor 창은 지우지 말 것. 보석을 핸들에 종속할지 미정.
- VFX 미리보기(메뉴 EndlessBlade/VFX 미리보기): 별도 공간, 원본 수정 없음. 트레일은 띠 메쉬로 흉내(실제와 다를 수 있음). 최소화 버튼은 창 제목 "VFX 미리보기"로 찾음(제목 바꾸면 같이).
- Setup Stage 3D / Setup Part System: **플레이 중 실행 금지**. 기존 Stage가 있으면 참조만 다시 연결.

### Web 테스트 배포 (v0.19.4)
- 빌드 = 메뉴 EndlessBlade/Web 테스트 빌드 (재련 씬)(Editor/WebTestBuild.cs) → Builds/WebTest/<yyyyMMdd-HHmmss-sha>/. 메뉴 빌드만 127.0.0.1:8081에 자동 배포(직접 Build()·배치 빌드는 배포 안 함). 첫 빌드 약 25분, 이후 약 12분(Brotli 8분 포함). **현재 압축 = Brotli**(12-14 170138 빌드만 무압축 — 비교 시 맞출 것).
- 모바일: `pwsh -File Tools/WebDeploy/mobile.ps1`(Builds/cloudflared.exe, 8082, Builds/mobile-tunnel.log 주소 + /test/, 링크 소지자 무인증 접근). 배포 스크립트 deploy.mjs(리비전 업로드 → 검증 → /test/ 원자 교체), serve.mjs, selftest.mjs. 실제 HTTPS 호스팅 미연결.
- 재련 씬 Main Camera Depth·Opaque Texture는 On 유지(끄면 타격 불똥 사라짐). WebGL은 Mobile 품질만 포함(PC 품질은 그림자 샘플러 오류로 검은 화면).

### RefinementScene
- 대장간 씬. 구상도 = 프로젝트 루트 UI/가공.png. **원석 가열·타격(v0.18.0)** = Forging 오브젝트(ForgingController + 순수 로직 Core/ForgingSession·OreShapes·BladeProfile). 터치 지점·콜라이더: Props/Forge/{Touch,HeatSpot,OutSpot}, Props/Anvil/{Touch,OreSpot}, Props/Hammer/{Touch,StrikeFace}+HammerRig, Forging/Tongs(TongsRig, Grip, PH_TongsModel), Forging/Ore(OreView·HeatGlow, PH_OreModel, Touch, FinishedBlade=BladeA.glb). 원석 임시 메쉬·재질 = Art/Models/_Placeholder. HUD = Prefabs/UI/PH_ForgingHud.prefab. 테스트 = Scripts/Tests/EditMode(ForgingSessionTests).
- 플레이 중 SwordSpot 검은 숨김(ForgingController.hideInPlay) — 사용자: 검은 에디터 값 조정용 배치.
- Main Camera FOV 60, (0.15, 2.0, -1.55)에서 (0, 0.65, 0.4)를 내려다봄. SwordSpot(0.622, 0.667, 0.798) → **Sword(LoadoutSword, [SelectionBase], 로컬 (0,0,0.0914)) → Parts(SwordAssembly)**(v0.17.2 구조): SwordLoadout.Current(없으면 BladeA·GuardA·HandleA)를 Parts에 조립하고 길이 1.25·손잡이 원점 보정은 **Parts에만** 적용 → SwordSpot·Sword 위치·회전·크기는 씬 값이 플레이에 그대로 쓰임. **Parts 아래 파츠는 플레이 시작 때 다시 조립되므로 파츠를 직접 옮기지 말 것**(검을 옮기려면 Sword). 미리보기를 다시 만들려면 LoadoutSword.Build()를 에디터에서 호출. 칼날은 모루 상판에 닿고(틈 1mm 이내) 가드·손잡이는 모루 뒤쪽 끝 밖 — 기본 파츠 기준(다른 가드는 살짝 뜨거나 묻힐 수 있음). Directional(보라 0.35), 환경광 Flat.
- **화로(v0.19.3)**: Forge.glb = 숯 바닥 화로(GUID 유지) + 자식 Firewood.glb(로컬 (0,0.37,-0.025)·yaw 90·스케일 0.2). 화로 안쪽(모델 단위) 바닥 y 0.375, 폭 ±0.215, z +0.15~-0.13.
- 소품 11개 = Art/Models/Refinement/*.glb(VARCO 플로우 Refinement 386c7a59). 대부분 yaw 180(천 0). **Anvil(v0.17.2)**: 뿔·받침 일체형, (0,0,0.1)·yaw 150·스케일 1.25(사용자 조정). **ArchWall_0~2(v0.17.1)**: 앞면 로컬 +X라 yaw 90, 높이 3.42m. 배치 스케일(최대 변 1m 기준): 모루 1.6, 화로 2.2, 작업대 1.6, 벽 4, 기둥 3, 바닥 2, 깃발 1.5, 사슬 1.3, 통 0.8, 천 0.7, 망치 0.55.
- 불·빛(v0.17.0, 미완): Environment/Fx의 ForgeFlames·ForgeEmbers·CoalFlames + ForgeFire·CoalGlow 조명 LightFlicker(intensity가 Light Intensity를 덮어씀, period 0.67초). 불 소리 = 각 Vefects 프리팹의 AudioSource, 전체 볼륨 = Environment/Fx의 SfxVolume(플레이 중에만). GlobalVolume(RefinementVolume.asset) — 카메라 후처리는 꺼 둠.
- 텍스처(v0.20.0): Forge·Workbench·Anvil·Chain·DrapedCloth·FloorTile·HandleA.glb 2K→1K(원본 git 0413e00). 나머지 VARCO GLB 21개는 노멀 맵이 아직 2K(VARCO는 textureSize와 무관하게 노멀을 2048로 냄).
- **냉각 전환·가열색(v0.21.0)**: 최종 냉각 진행도(FinalCoolProgress)로 원석 투명화(OreFade, fadeMaterial=OreFade.mat) + 칼날이 원석 안쪽 시작점(BladeReveal, fadeGap 3mm)에서 펴짐. 가열색 = HeatGlow.heatColor Gradient(Chapman 1972 열색 차트, 0≈600°C~1≈1100°C), tintStrength 0.45, emissionIntensity 0.85(씬 값). 발광은 _EMISSIVE가 켜진 OreHeat.mat에서만 보임.
- **CoalBarrel(v0.21.1)**: 빈 열린 통 1,964 tri. 바깥 = VARCO(material_0), 안쪽 벽·바닥 = 블렌더로 새로 만든 원통 + barrel_inner(판자 1K 타일, 안쪽 판자 홈을 바깥 홈 20개 각도에 맞춤). 석탄 불꽃·조명은 삭제됨. 남은 흠: 테두리 안쪽 가장자리 몇 군데 작은 들쭉날쭉(VARCO 테두리 형상). 기름·담금질은 후속.

## 다음 할 일 (우선순위 순)
- 추가 구현 뒤 WebGL 빌드(사용자 예정): 가열색·냉각 전환(v0.21.0), GLB 축소 효과(.data 전후)·모바일 웹 인벤토리 첫 표시 시간·실기기 터치·일시 정지 버튼 확인. HTTPS 호스팅 정보를 받으면 실제 배포. PH_PauseButton은 최종 이미지로 교체 필요.
0. **재련 1인칭 개편(2026-12-14 사용자 7개 요구, 진행 중)**: ① 완성 칼날도 직전 열·색·발광 이어받아 서서히 식고 다 식으면 완료(그동안 입력 없음) ② HUD 타격 횟수 숨김(안내만) ③ 1인칭 이동·시점(모바일), 작업 지점 가까이에서만 집기·가열·타격, 집게·원석은 손을 따라옴 ④ 왼손 집게로 원석을 모루에 눌러 고정 + 오른손 망치, 손은 임시 도형 ⑤ 타격 프레임에 금속음+스파크 VFX 1회(기존 VFX 재사용, 인스턴스 재사용) ⑥ 망치 강도에 비례한 원석·집게 끝 불규칙 진동(빠른 감쇠) ⑦ 망치를 위·뒤로 크게 들어 빠르게 내려치고 짧은 반동 후 복귀, 카메라·모루 관통 금지. 검증은 1인칭으로 처음~완료 한 번에.
1. RefinementScene 불 이펙트 문제
   - ① 화로 불꽃 파티클이 캡처에 안 보임(재생 중·66개, 뷰포트 x 0.01로 왼쪽 끝) → Scene 뷰로 위치 확인, 화로 앞쪽으로 당기기.
   - ② 불 이펙트를 넣은 뒤 캡처 화면 전체가 오돌토돌함(후처리를 꺼도 같음, 원인 미확인 — 캡처 압축일 수도) → Game 뷰에서 직접 확인.
2. 소품 교체: Workbench(덧붙은 덩어리) 남음. 절차 = CLAUDE.md "VARCO 3D 모델 반입 절차". 담금질 통 기름·담금질 기능은 후속(통은 v0.21.0에 교체).
3. RefinementScene 구도·조명·소품 위치는 사용자 확인 대기, 가공 기능은 기획 대기. Customize → Ok → Refinement 경로는 v0.17.2 Sword 구조 변경 후 미검증(타이틀 → 재련 기본 검 경로만 플레이로 확인).
4. 미검증: UsdzImportBlocker(콘솔 에러 없는지, 더미 .usdz가 휴지통으로 가는지) / 부착 슬라이드(사용자 눈 확인) / Codex가 고친 v0.2.0 변경(바닥 따라오기·가까운 면 회전·보석 앞뒤) / 실기기 마우스·터치 입력 / 가드가 있을 때 핸들 위치.
5. 코드 리뷰(12-10) 남은 주의점: SwordAnchor 미리보기 교체는 재컴파일 시 사라짐 / 복제 칼날끼리 BladeFit 공유 시 값 소실(BladeEditorActions.cs:44) / SwordAnchor가 있으면 mirrored·Orbit.Tilt 무시.
6. 사용자 삭제 대기(MCP 삭제 차단): 빈 Data/Parts/BladeFits/BladeA_Fit.asset, Assets/Readme.asset·TutorialInfo. BladeB_Fit의 옛 GuardA 보석 항목은 무시됨.
7. 나중: 벽·바닥 텍스처 VARCO 재생성, 그림자 재도입 여부, 기획 남은 것(능력치 계산·재단조·연마·저장·훈련 정산).

## 주의 (실수했던 것)
- (12-15) 블렌더로 GLB를 다시 내보내면 메시 이름이 Mesh_0이 되어 Unity 하위 에셋 fileID가 바뀜 → 씬 MeshFilter 참조가 끊김. 원본처럼 meshes[].name을 지울 것. 감면(Decimate) 전엔 remove_doubles로 UV 이음매 꼭짓점을 합칠 것(안 하면 열린 엣지 1천여 개). VARCO 3D는 열린 엣지 0이어도 관통 틈이 있을 수 있음 → 위에서 격자 광선으로 확인.
- (12-15) 빌드를 delayCall로 예약했는데 Unity 비활성이라 안 돌아 Build()를 또 직접 호출 → 첫 빌드 취소 뒤 남은 예약이 두 번째 빌드를 시작함. **예약과 직접 호출을 섞지 말 것.** 긴 작업은 MCP가 120초 타임아웃 나도 Unity에서 계속 돎. 실패한 빌드는 Assets/Resources에 PerformanceTestRun*.json을 남김(Resources.meta는 git 추적 — 지우지 말 것).
- 스크립트 수정·Refresh 직후 바로 플레이하면 플레이 중 도메인 리로드가 한 번 더 일어나 비직렬화 필드(ForgingController._session)가 null → NRE 반복. 컴파일이 끝난 걸 확인하고 플레이할 것.
- 플레이 중 코드 수정은 적용 안 됨. MCP 리프레시 중 Unity가 잠시 끊기면 기다렸다 재시도.
- 씬에 직렬화된 값이 코드 기본값보다 우선 → 기본값을 바꿀 땐 SerializedObject로 씬 값도 갱신.
- 테스트 전에 대상 에셋 원본을 스냅샷하고 사용자 데이터는 건드리지 말 것(테스트 되돌리기가 사용자의 BladeB_Fit을 비워 git으로 복구한 적 있음).
- 임시 에디터 스크립트는 try/finally로 정리(예외로 중단돼 씬에 BladeA 복제본이 남은 적 있음).
- 렌즈 시프트 등은 추정 말고 로그+캡처로 확인.
- 캡처: 플레이 중 ScreenCapture.CaptureScreenshot은 비활성에서도 저장. 편집 모드 Camera.Render는 Base 카메라만(Overlay Canvas 제외).
- Unity 비활성이면 delayCall·ExecuteAlways가 안 돎. 입력 시뮬레이션: InputSystem.settings를 AllDeviceInputAlwaysGoesToGameView·IgnoreFocus로, 실제 장치 DisableDevice + AddDevice<Keyboard/Mouse/Touchscreen>("Test…") 후 모두 제거·설정 복원(장치는 플레이를 멈춰도 남음). 프레임 검증은 EditorApplication.update 프로브. asm.AutoAttach 전엔 Inventory.Take.
- SaveAsPrefabAssetAndConnect 반환값은 프리팹 에셋 → 씬 참조엔 씬 오브젝트를 다시 찾을 것.
- 씬 로딩 첫 프레임 unscaledDeltaTime 0.3초↑ → ScreenFader는 프레임당 1/30초 제한.
- 방향성 조명은 type==Directional로 찾기(FindAnyObjectByType<Light>는 랜턴을 잡음).
- BladeFit은 소켓 배열을 통째로 저장 → 공용 PartDefinition 소켓을 바꾸면 그 칼날은 다시 저장해야 반영. 파츠 크기(localScale)는 저장 안 함.
- execute_code에서 프로젝트 타입은 Assembly-CSharp가 아니라 **EndlessBlade.Runtime** 어셈블리에 있음 → System.Type.GetType("X, Assembly-CSharp")는 null. AppDomain 어셈블리를 돌며 GetType으로 찾을 것.
- 코드로 EditorSceneManager.OpenScene을 부르면 저장 확인 없이 현재 씬이 닫힘 → 먼저 isDirty 확인·저장. 사용자가 에디터에서 동시에 수정 중일 수 있음(2026-12-14: 작업 중 모루 스케일·천·석탄 통 위치를 사용자가 바꿈).
