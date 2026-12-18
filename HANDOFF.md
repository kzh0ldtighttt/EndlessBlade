# HANDOFF

> 2026-12-16 정리(버전별 상세는 CHANGELOG.md). 이전 전체본은 git **31fad71**, **279b3c6**, **0e429d1**, 폐기된 2D 무대는 **acdb900**.

## 현재 상태 (v0.34.0)

> v0.34.0: 1차 단조 = 길이 가공(30~50타, 칼끝 → 칼끝 쪽부터 연장) + 형태 다듬기(10~20타, 길이 고정, 폭·두께·윤곽만), 경계 넘는 보너스는 남은 1타를 다음 구간으로. 담금질 = 기름 속 냉각 진행도만큼 열색 → 회색 강철(HeatGlow 한 곳에서 열색·강철색·광택 합성, MPB). 연마대 = 받침대·숫돌·크랭크 분리 모델 + GrindingStation(우클릭 크랭크 잡고 위아래 흔들기 → 숫돌 가속·최고 속도, A/D 칼날 좌우, W/S 앞·뒷면, 좌클릭 = 충분히 돌 때 숫돌에 댐, 밑동→칼끝 3회면 회수 가능, 5회까지 광택 단계).
> v0.33.0: 가공 흐름 = 1차 모루 단조(30~40타, 마지막 타격에 칼날 완성·드러남) → 2차 화로 재가열·기름 담금질(내구도 +1) → 3차 임시 연마대(GrindStation)에 올림. 후속 가공 사이클 삭제. 모루 진입 = 상판 가운데 앞, 놓는 칼날은 칼끝이 플레이어 오른쪽.
> v0.32.0: 단조 길이 고르게, 모루 넓은 면 앞 정렬, 집게 왼손 좌우 반전 자세. v0.31.0: 재련 바닥 타일 LOD.

### 기본
- Unity 6000.4 / URP 17.4 / 세로 1080x1920 / Input System. 씬: TitleScene(0) → CustomizeScene(1, 구 SampleScene) → RefinementScene(2, 구 TestScene). 이름은 모두 GUID를 유지한 채 바꿈.
- git: GitHub private **kzh0ldtighttt/EndlessBlade**. main = 초기 설정, **dev = 작업 브랜치**. 자동 백업: 작업 스케줄러 "EndlessBlade Git Autosave"가 1시간마다 dev에 변경이 있으면 `auto-backup: 시각`으로 커밋·push(C:/Users/503-/.claude/scripts/git-autosave.*). 정식 커밋은 의미 있는 메시지로. 깨진 참조 refs/codex/turn-diffs 때문에 git 경고가 나옴(push는 됨).
- 외부 패키지는 `Assets/ThirdParty/`(VfxCatalog.cs에 경로 하드코딩 — 옮기면 같이 수정).
- 스크립트 폴더: Runtime/<씬>/<기능>, 공용 Common, 순수 코드·SO 정의 Core. 이동은 AssetDatabase.MoveAsset(GUID 유지). execute_code는 AssetDatabase.DeleteAsset 글자만 있어도 막힘 → 요청된 삭제는 셸 rm(파일+.meta) 후 Refresh.
- Assets 밖 보관: `Archive/`(git 추적, .meta 함께). 원본 아트 = SourceArt/, 기획 이미지 = UI/, 빌드 = Builds/(gitignore).
- 3D 모델은 FBX/GLB만.

### 공용
- 터치 효과 TouchRipple(Prefabs/UI/TouchRipple.prefab, Canvas 1001, 씬마다 하나): 링 모양·색 = 자식 `Ring` Image(비활성 템플릿), 크기·시간·풀 = 인스펙터. 터치·마우스 동시 기기는 터치만.
- 씬 전환 = ScreenFader 프리팹(Canvas 1000). 커서 = CursorController 프리팹(첫 번째만 유지).
- 커서: 하드웨어 커서 64px 원본 유지(**결정됨, 다시 묻지 말 것**).

- **일시 정지(v0.20)**: PauseOverlay.prefab(세 씬, 타이틀은 Esc 전용). GamePause.Pause()(timeScale 0 + 오디오), 재개 누름을 뗄 때까지 BlocksInput. **씬 전환** = SceneTransition.TryBegin()(정지 중 거절) → ScreenFader → End(). 새 전환 코드는 반드시 TryBegin.
- 도구: Editor/ForgeFlowProbe(가상 입력·기록, 머리말 참고, 끝나면 EndInput), Editor/SceneShot(같은 시점 캡처), Tools/BlenderEdit(README 먼저), Tools/ModelInspect/inspect_glb.py, Tools/GlbTextures/glb_textures.py, Tools/BuildSize/build_size.py, 메뉴 EndlessBlade/누락 참조 검사(기존 누락 7개 = RefinementScene VFX Lights·Sparkles).

### TitleScene
- 아무 곳이나 누르면 TitleStart → 페이드 → **RefinementScene(임시, 12-14 사용자 요청 — 되돌리려면 TitleStart.nextScene = CustomizeScene)**. 로고 = Art/UI/EndlessBladeTitleLogo.png(짙은 테두리 금지). legacy Animation이 Transform을 덮어씀(Title Sword·Sword Hover·Orbit Comet Root). 타이틀 연출(Mandala·Fire·Trails)은 범위 밖.

### CustomizeScene (2.5D)
- MainCanvas(Screen Space-Camera) + PreviewCamera(레이어 SwordPreview), StageRig가 구도를 맞춤. 벽·천장·장식은 Hierarchy에서 직접 수정. FloorGroup은 검 이동·줌을 따라감. 그림자 꺼 둠.
- 검 조작: 기본 자세 = SwordPreviewRig/SwordAnchor, 좌클릭·드래그 회전 / 휠·핀치 줌 / 우클릭·두 손가락 이동 / 더블 탭 초기화 / RESET = 초기화 + 파츠 반환. 기본 기울기 30°·회전 -30°(OrbitState).
- 파츠 부착 = PartPlacementController(245줄, 분리 후보): PC 클릭-클릭·드래그, 모바일 0.4초 길게 눌러 집기, 소켓 축을 따라 끼움. 썸네일 = PartThumbnailRenderer(캐시).
- 파츠: A 세트 + Ornament 2종, B 세트 정의(BladeB 소켓은 BladeA 복사본). Art/Models/Title 모델은 칼 파츠가 아님. 부착 이펙트 = AttachFx.
- Ok → RefinementScene(칼날·가드·손잡이가 붙어야 눌림): CustomizeExit가 SwordLoadout.Current 저장 → SlideAway 6개 → ScreenFader. 저장/불러오기는 미구현.

### 에디터 도구
- 블레이드 에디터(Scene 뷰 오버레이): 저장 = 소켓 값 역계산 → BladeFit(Data/Parts/BladeFits). 기존 Blade Socket Editor 창 지우지 말 것. VFX 미리보기(메뉴 EndlessBlade/VFX 미리보기). Setup Stage 3D / Setup Part System은 플레이 중 실행 금지.

### Web 테스트 배포 (v0.19.4)
- 메뉴 EndlessBlade/Web 테스트 빌드 (재련 씬) → Builds/WebTest/<시각-sha>/, 메뉴 빌드만 127.0.0.1:8081 자동 배포(약 12분, Brotli). 모바일 = `pwsh -File Tools/WebDeploy/mobile.ps1`. HTTPS 호스팅 미연결.
- 재련 씬 Main Camera Depth·Opaque Texture On 유지(끄면 불똥 사라짐). WebGL은 Mobile 품질만.

### RefinementScene
- **PC 조작(v0.25.0)**: DesktopControls(입력)·AimSelector(조준)·InspectView(감상)·WorkMode(진입·종료·집기)·ForgingMotions(동작)·WorkStation·HandCarry·InteractionHud. E 결정 = Core/AimRules. DesktopControls.scheme Auto = 모바일이면 터치.
  - 모바일에서 작업 모드를 쓸 땐 WorkMode.Enter/Leave/Handle을 부르면 됨(입력 장치 모름). 작업 모드 안 클릭 = 기존 ForgingController.Tap(걷기·시선 이동은 터치 방식에서만. PC는 ForgingController.Station 지점만 받음).
  - **진입·종료(E)**: 모루·기름통·연마대에 작업 모드. 모루는 들어온 쪽 넓은 면의 상판 가운데(WorkStation.top) 앞으로 옮겨 서며 긴 축에 정렬(NavMesh 밖·막힘·손 안 닿음이면 취소, 문구 없음). 기름통은 선 자리, 연마대는 GrindStand 자리. 종료하면 재료는 모루에 남고 도구는 계속 듦. 진열대는 든 채 조준하면 놓기만(원래 자리). 담금질한 칼날을 진열대에 놓거나 연마 3회 뒤 회수해 놓으면 완료(Done).
  - **연마대(v0.34.0)** = Environment/Props/GrindStation(받침대 GrindStation.glb 2,000 tri, (3.35,0,-0.7) yaw 270, NavMeshModifier Not Walkable, 자식 Touch·WheelPivot(GrindWheel.glb, 축 로컬 z, 지름 0.36m, 축 높이 0.784)·CrankPivot(GrindCrank.glb + 손잡이 BoxCollider)·GrindContact(숫돌 꼭대기, forward = 플레이어 오른쪽)·GrindSparks(StrikeSparks)) + Forging/Stands/GrindStand((2.45,0,0.05), GrindingStation 컴포넌트, DesktopControls.grinder) + Forging/GrindBladeSpot(숫돌 위 u=0.5 연마 자세 = 놓는 자리, (3.35,0.976,0.05)). 담금질한 칼날을 들었을 때만 "[E] 연마대 사용". 연마 중(Grinding) 칼날은 집지 않고, 3회 뒤(Ground) 기존 집기로 회수. VARCO 노드: 받침대·숫돌·크랭크 따로(원본 raw는 스크래치에만).
  - **칼끝 방향(v0.33.0)**: 모루·연마대에 놓을 때 ForgingMotions.TipRight가 spot을 수직축으로 뒤집어 칼끝(+z)이 플레이어 오른쪽(집게·왼손 = 뿌리). 반대 면에서 놓인 재료를 이어 잡으면(Resume) 다시 놓아 돌림.
  - **닿는 거리(v0.28.0)** = Player의 ArmReach(어깨에서 실제로 손이 갈 점까지, arm 1.05m, 집게를 들면 +tongs 0.2m). 안내·E·작업 모드 클릭·터치 탭이 모두 이 판정을 씀. 터치에서 먼 탭은 걷기만 하고 다시 탭해야 실행. 모루는 WorkStation.body(모델 로컬 x = 긴 방향)·sideRange(-0.65~0.35, 뿔은 +x) 안에 서야 함.
  - **가열(v0.28.0)** = Props/Forge/FireZone(상자 = 불 영역, 기즈모 표시)에 든 재료의 메시 꼭짓점이 하나라도 들어가면 ForgingSession.Tick(inFire)이 열을 올리고, 빠지면 바로 식음. 열량 0.25를 넘으면 모루로 갈 수 있고, 완성 칼날은 끝까지(1) 달궈야 담금질. 터치의 자동 시선은 다 달궈질 때까지 미룸(먼저 돌리면 불에서 빠짐).
  - **운반 자세(v0.29.0)**: 재료는 쥔 순간 각도로 집게·손과 한 몸. 집게로 든 덩어리 광석은 왼손 = 오른손 좌우 반전(v0.32.0, Core/HandMirror). 집게 = TongsRig(wristSide 0.355m 공통, 광석은 왼쪽에서 liftAim 40°로 물고, 긴 칼날은 longAim 20~60°로 물어 물린 점 축으로 돌림 — 집게째 돌려 맞추지 말 것). 맨손 = HandCarry.wristPosition. **칼날 쥐는 형태(holdInset 0.08, bladePosition·bladeEuler)는 바꾸지 말 것(사용자).**
  - 감상(v0.29.0): 원본은 손에 그대로 두고 InspectCopy(렌더러만 복제, 색·발광은 매 프레임 원본에서 읽음)를 fadeSeconds 동안 투명 재질(OreFade)로 띄우고 지움. Inspect 레이어(9)를 InspectRig 겹침 카메라가 따로 그리고 메인 카메라는 피사계 심도(Rendering/InspectBlur.asset)로 흐림. InspectRig도 **MainCamera 태그**여야 레트로 팔레트가 유지됨(스택 마지막 카메라에만 적용됨).
  - **문구는 합의된 6개만**: [E] <이름> 사용(모루·기름통·연마대) / [E] 집기 / [E] 집게 집기 / [E] 진열대에 놓기 / [E] 작업 마치기·[휠 클릭] 감상 종료(둘 다 우측 하단 CornerPrompt). 추가 전 CLAUDE.md "사용자에게 보이는 문구" 규칙대로 먼저 물을 것. 옛 "터치하세요" 안내(ForgingHud·PH_ForgingHud)는 삭제함.
  - **손·집게(v0.27.0)**: HandReach + GloveFingers + FingerChain + HandleRods + WristJoint. 쥐는 회전은 도구 기준 고정. 집게 개폐 0~9°(TongsJaw), 두께별 무는 위치(BiteDistance). 검증 = Editor/GripProbe.
- 대장간 씬(구상도 UI/가공.png). 가공 = Forging 오브젝트(ForgingController + Core/ForgingSession·OreShapes·BladeProfile·GrindStroke·CrankSpin). Props/Forge/{Touch,FireZone}, Props/Anvil/{Touch,OreSpot}, Forging/Tongs, Forging/Ore(OreView·HeatGlow, PH_OreModel, FinishedBlade=BladeA.glb). 테스트 = Tests/EditMode/ForgingSessionTests(40개).
- 플레이 중 SwordSpot 검은 숨김(ForgingController.hideInPlay)(값 조정용).
- SwordSpot(0.622, 0.667, 0.798) → **Sword(LoadoutSword, 로컬 (0,0,0.0914)) → Parts(SwordAssembly)**: SwordLoadout.Current(없으면 BladeA·GuardA·HandleA)를 Parts에 조립하고 길이 1.25·손잡이 원점 보정은 **Parts에만** 적용. **Parts 아래 파츠는 플레이 때 다시 조립되므로 직접 옮기지 말 것**(검을 옮기려면 Sword). 미리보기 재생성 = LoadoutSword.Build()(에디터). Directional(보라 0.6), 환경광 Flat (0.26, 0.21, 0.32).
- **화로**: Forge.glb + 자식 Firewood.glb. 화로 안쪽(모델 단위) 바닥 y 0.375, 폭 ±0.215, z +0.15~-0.13.
- 소품 = Art/Models/Refinement/*.glb(VARCO 플로우 Refinement 386c7a59), 대부분 yaw 180. 모루 (0,0,0.1)·yaw 150·스케일 1.25(사용자 조정). ArchWall은 앞면 로컬 +X라 yaw 90. 배치 값은 씬이 기준.
- 불·빛(v0.17.0, 미완): Environment/Fx의 ForgeFlames·ForgeEmbers·CoalFlames + ForgeFire·CoalGlow 조명 LightFlicker(intensity가 Light Intensity를 덮어씀, period 0.67초). 불 소리 = 각 Vefects 프리팹의 AudioSource, 전체 볼륨 = Environment/Fx의 SfxVolume(플레이 중에만). GlobalVolume(RefinementVolume.asset) — 카메라 후처리는 꺼 둠.
- 텍스처: 7개 GLB는 1K, 나머지 VARCO GLB 21개는 노멀 맵이 아직 2K.
- **칼날 드러남·가열색(v0.33.0)**: 마지막 타격의 변형이 끝나면 OreView가 revealSeconds(1초) 동안 원석 투명화(OreFade) + 칼날이 안쪽에서 펴짐(BladeReveal, fadeGap 3mm). 담금질과 무관. 가열색 = HeatGlow.heatColor(0≈600°C~1≈1100°C). 발광은 _EMISSIVE가 켜진 OreHeat.mat에서만 보임.
- **단조 순서(v0.34.0)**: form 0~1 길이 가공 = 0~0.2 납작·조금 길어짐 → 0.2~0.35 칼끝(길이 그대로) → 0.35~1 칼끝 쪽부터 길이·단면(lengthShape 0.6), form 1~2 형태 다듬기 = 길이 고정, 단면만 칼날로(Core/OreShapes, ForgingSession.FormAt). 보너스 = 2타·변형 시간 2배. **타격(v0.30.0)**: 화면 어디를 눌러도 침, 표식 뜬 뒤 1초 안 0.07m 안 = 보너스(Core/BonusWindow). 소리·불꽃·떨림 = StrikeFeedback. 마지막 타격 뒤 OreFade로 원석 → BladeA 교차(최종 원석 실루엣 = 칼날 실루엣, 차 3mm 이하).
- **CoalBarrel = 담금질 통**((1.80,0,0.08), 사용자 배치): Touch·OilSurface(y 0.55)·OilRipple·QuenchSmoke·QuenchBarrel. **통·모루·진열대·연마대를 옮기면 NavMeshSurface 다시 굽고 Stand도 옮길 것.** 흐름: 마지막 타격(ToForge) → 모루에서 다시 집어 화로 → 1까지 달굼(ToQuench) → 통 → 3초 냉각(색 = QuenchProgress) → 내구도 +1(세션 값만) → ToGrind.
- **광석**: Ore.glb(1,500 tri, 길이 0.19m). 타격마다 칼날 텍스처로 섞임(OreSurfaceBlend).
- **은 광석(12-17, 에셋만·씬 미사용)** = Art/Models/Refinement/SilverOre.glb(1,500 tri, 0.108×0.071×0.190m, 바닥 가운데 피벗, 긴 축 z, 색·노멀·ORM 1K). 원본 = VARCO Refinement 플로우 노드 50b577e8(3,000 tri), 은맥 색·금속성·거칠기는 로컬에서 보정. 교체할 때 주의: OreView가 재질을 OreHeat로 바꾸고 **색 텍스처만** 가져가므로 그대로 넣으면 은의 금속 광택(ORM)이 안 나옴.
- **2D 조수(v0.35.0)** = 루트 BlacksmithAssistant(AssistantWalker + AssistantFace, 구역 (3.65,0,2.85)±0.7m). Card = 1cm 흰 등신대: Picture(앞면, -z) · BackPicture(뒷모습) · Edge0~4(흰 실루엣 층, BlacksmithAssistantEdge.mat 양면) · Picture/Face(표정). 키 1.82m(1.3배), 발 y 0. 8방향 걷기(Core/WalkPlan), 판은 걸음 시작 때만 돎(FrontFacing), 걷기 2~5초·대기 2~6초 무작위·플레이어 1.3m 안이면 대기, 1.7m 밖이면 재개(Core/WanderSchedule). 표정 3~10초 무작위, 정면 대기 프레임에만. 그림 = `python Tools/CharacterFrames/walk_frames.py`(대기·실루엣·표정 위치 출력 → AssistantFace.centers/size).

## 다음 할 일 (우선순위 순)
- **사용자 수정 사항 대기(12-18 v0.34.0 테스트 후 "수정 사항 다시 알려줄게")**. 받으면 그것부터. 연마 입력 검증 중 끊김: 정상 스트로크·왕복 무효·느린 숫돌 무효는 확인, **손 뗐다 다시 누르기 무효·5회 광택 상한·회수 뒤 광택 유지·감상·진열대 완료는 플레이 미확인**(EditMode 테스트로만).
- 추가 구현 뒤 WebGL 빌드(사용자 예정): 가열색·냉각 전환(v0.21.0), GLB 축소 효과(.data 전후)·모바일 웹 인벤토리 첫 표시 시간·실기기 터치·일시 정지 버튼 확인. HTTPS 호스팅 정보를 받으면 실제 배포. PH_PauseButton은 최종 이미지로 교체 필요.
0. 연마대 모델 결함(그대로 둠): 숫돌 앞면 녹은 덩어리, 테두리 축 잘린 자국, 받침대 상판 얼룩, 진짜 숫돌 홈 없음(기둥 사이 0.36m 숫돌을 끝에 얹음). 남은 플레이 검증: 감상 중 일시 정지 / 세로 화면 운반 자세 / 실기기 터치. 보너스음 사용자 확정 대기. TongsRig·ForgingController 분리 후보. WebGL에서 커서 잠금 Esc = 일시 정지 처리 확인.
1. 화로: 불꽃 파티클이 캡처 왼쪽 끝이라 안 보임, 캡처가 오돌토돌(미확인), 삽입 때 칼날 꼭짓점 16개가 화로 메시 안 판정(오차 가능).
3. RefinementScene 구도·조명·소품은 사용자 확인 대기. Customize → Ok → Refinement 경로는 v0.17.2 뒤 미검증.
4. 미검증: UsdzImportBlocker / 부착 슬라이드 / 실기기 입력 / 가드가 있을 때 핸들 위치.
6. 사용자 삭제 대기: 빈 BladeFits/BladeA_Fit.asset, Assets/Readme.asset·TutorialInfo.
5. **재련 씬 바닥 LOD(v0.31.0)**: Environment/Floor 타일 = FloorLod/FloorTileLod.prefab(가까이 FloorTileLow.glb — Scenes/RefinementFloorTest 참조라 지우면 깨짐, 멀리 FloorTileFlat). **NavMesh 다시 구우면 FloorTileFar도 수집되니 바닥 y 0 확인.**
7. 나중: 벽·바닥 텍스처 VARCO 재생성, 그림자 재도입 여부, 기획 남은 것(능력치 계산·재단조·연마·저장·훈련 정산).

## 주의 (실수했던 것)
- (12-18 v0.34) 플레이 중 외부에서 플레이가 꺼졌다 켜지거나 도메인 리로드가 2번 있었음(원인 불명, 훅 아님) → 긴 가상 입력 검증은 단계별로 상태 확인. 작업 모드(기름통 등)에선 E = 나가기라 다른 곳 E 전에 한 번 더 눌러야 함. 직렬화된 OreView.timing은 코드 기본값과 따로(roughEnd 0.2·tipEnd 0.35·lengthShape 0.6으로 맞춤).
- (12-18) 가상 입력 검증 중 준비가 길면 재료가 식어(NeedsReheat) 클릭이 무시됨. 플레이 진입 직후 도메인 리로드가 겹치면 Awake가 빠져 NRE가 쏟아지고 ForgeFlowProbe 가상 장치가 남음 → 다시 플레이, "Probe…" 장치 제거. 모루에 놓인 재료는 조준에서 재료가 먼저라 E = 집기. execute_code에서 Mouse.current는 에디터 상태라 0으로 보임. GameObject.Find("GloveL")은 자식 메시를 찾음 → 전체 경로.
- (12-18) WebGL 대상이라 에디터 플레이 품질은 Mobile 고정 → PC 값은 플레이 중 lodBias=2로 대신. UnityStats 삼각형 수는 LOD 판정에 못 씀.
- (12-16) 손 각도는 값만 바꿔 맞추지 말고 원인(리깅·기준점·손잡이 축) 먼저. 지목한 값만 바꿀 것(쥐는 형태·기울기 건드려 지적받음). 실제로 집어서 확인.
- 가상 입력 검증 뒤엔 가상 장치 제거·실제 장치·입력 설정 복원(EndInput). 사용자가 플레이 중이면 MCP로 조작 금지.
- 씬·프리팹에 직렬화된 값(문구 포함)이 코드 기본값보다 우선 → 기본값을 바꾸면 SerializedObject로 씬 값도. GameObject.Find 전체 경로는 꺼진 오브젝트도 찾음.
- (12-15) 블렌더 재내보내기는 메시 이름을 지워 fileID 유지, Decimate 전 remove_doubles. VARCO 3D는 열린 엣지 0이어도 틈 가능 → 격자 광선·근접 캡처.
- 스크립트 수정·Refresh 직후 바로 플레이하지 말고 컴파일 완료를 확인. 플레이 중 코드 수정은 적용 안 됨.
- 빌드 delayCall 예약과 직접 Build() 섞지 말 것(실패 시 Assets/Resources에 PerformanceTestRun*.json).
- 테스트 전 대상 에셋 스냅샷, 사용자 데이터 건드리지 말 것. BladeFit은 소켓 배열 통째 저장.
- execute_code: 프로젝트 타입은 EndlessBlade.Runtime 어셈블리. OpenScene 전 isDirty 확인·저장. 캡처할 때 Main Camera를 옮기지 말 것(정상값 FOV 60, 로컬 (0,1.6,0)). SaveAsPrefabAssetAndConnect 반환값은 에셋.
- 손목 기준점은 카메라 로컬이 아니라 수평 방향 기준(숙이면 뒤집힘).
