# HANDOFF

> 2026-12-16 정리(버전별 상세는 CHANGELOG.md). 이전 전체본은 git **31fad71**, **279b3c6**, **0e429d1**, 폐기된 2D 무대는 **acdb900**.

## 현재 상태 (v0.32.0)

> v0.32.0: 단조 타격마다 길이가 고르게 늘어남(마지막 타격 몰림 수정), 모루 E 진입 시 넓은 면 앞으로 옮겨 서며 긴 축에 정렬, 집게로 광석을 든 왼손 = 오른손 좌우 반전 자세.
> v0.31.0: 재련 씬 바닥 타일 LOD(가까이 저폴리 홈, 3m(PC 6m)부터 구운 평면, Cross Fade 0.5초).
> v0.30.0: 재가열하려고 칼날을 다시 집을 때 손목 꺾임 수정, 화면 어디를 눌러도 타격 + 1초 표시 보너스(2회), 구석을 걷는 2D 조수(임시).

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

- **일시 정지(v0.20.0~1)**: PauseOverlay.prefab(Overlay 999)을 세 씬에 하나씩(**타이틀 포함 — 12-16 사용자 변경**, 타이틀은 PH_PauseButton만 꺼 Esc 전용, TitleStart는 BlocksInput 동안 시작 안 함). Esc 또는 PH_PauseButton → GamePause.Pause()(timeScale 0 + AudioListener.pause), 새 키·클릭·터치로 재개. 화면 = 25% 검정 Dim + pause 글자(흑백 방식 폐기). 재개 누름을 뗄 때까지 GamePause.BlocksInput → 게임 입력 무시, UI는 투명 CanvasGroup이 막음. 씬 언로드 시 시간·소리 복원.
- **씬 전환(v0.20.1)** = SceneTransition(static): TitleStart·CustomizeExit가 TryBegin()(정지 중이면 거절) → 실행 중 ScreenFader가 다음 씬을 다 밝힌 뒤 End(). Active 동안 GamePause는 정지에 안 들어감. 새 전환 코드는 반드시 TryBegin을 거칠 것.
- 도구: Editor/ForgeFlowProbe(플레이 중 가상 키보드·마우스 입력 + 손·광석 프레임 기록, 사용법은 파일 머리말. 끝나면 EndInput 필수), Tools/BlenderEdit(블렌더 보정 절차·스크립트, README 먼저), Tools/ModelInspect/inspect_glb.py(GLB 검수), Tools/GlbTextures/glb_textures.py(GLB 텍스처 list/downscale/compare), Tools/BuildSize/build_size.py(빌드·.data 크기), 메뉴 EndlessBlade/누락 참조 검사(Editor/MissingReferenceAudit — 빌드 씬·_Project 프리팹, 현재 기존 누락 7개 = RefinementScene VFX Lights·Sparkles 파티클 메시/재질).

### TitleScene
- 아무 곳이나 누르면 TitleStart: clang_1 → 0.3초 → 0.7초 페이드(화면·BGM) → **RefinementScene(임시, 12-14 사용자 요청 — 되돌리려면 TitleStart.nextScene = CustomizeScene)** → 0.5초 밝아짐. BGM = `Title BGM`.
- 로고 = `Endless Blade Logo` Image(Art/UI/EndlessBladeTitleLogo.png). 짙거나 화려한 테두리 금지("촌스럽다"며 취소).
- legacy Animation이 Transform을 덮어씀: 검 위치는 `Title Sword`, 메쉬 오프셋은 `TitleSword_Full`, 부유 = `Sword Hover`. Suspended Fragments는 TitleAtmosphereLoop 클립이 위치를 정함. Orbit Comet은 `Orbit Comet Root`를 옮기고 혜성 씬 위치 = 궤도 시작점 (1.17, 2.53, -0.06). Gold Contacts도 같음.
- 랜턴 깜빡임 = LightPulse. 타이틀 연출(Mandala·Fire·Trails)은 사용자 지시로 범위에서 제외.

### CustomizeScene (2.5D)
- 화면 구조: MainCanvas(Screen Space-Camera) + PreviewCamera(원근, 레이어 SwordPreview). StageRig가 매 프레임 구도·스케일을 맞춤.
- 벽·천장·장식은 Hierarchy에서 직접 수정(코드가 배치 안 함). FloorGroup은 검 이동·줌을 따라감(SwordPreviewView.FloorFollows). 안개 = StageFogControl.density(기본 0.45). 그림자는 꺼 둠(Directional shadows=None, 다시 켜려면 Soft).
- 배경 ui_assembly_bg_hole.png = Sprite 3분할(Bg_Bottom/Mid/Top). 화살표·칸 테두리·버튼 그림은 이미지 속, 실제 버튼은 위의 투명 오브젝트.
- 검 조작: 기본 위치·자세 = SwordPreviewRig/SwordAnchor Transform(Scene에서 맞춤, 미리보기는 저장 안 됨). 좌클릭·한 손가락 드래그 = 회전, 휠·핀치 = 줌, 우클릭·두 손가락 = 이동, 더블 클릭·탭 = 부드럽게 초기화(가까운 면), RESET = 즉시 초기화 + 파츠를 인벤토리로. 기본 기울기 30°·회전 -30°(OrbitState.DefaultTilt/DefaultSpin, 썸네일도 같음). 줌·이동 값은 SwordPreviewView 인스펙터.
- 파츠 부착(PartPlacementController, 245줄 — 분리 후보): PC 클릭-클릭 + 드래그, 모바일 0.4초 길게 눌러 집기. 소켓 축을 따라 끼움, 빈 곳이면 복귀. 보석 소켓은 가드 앞/뒤(카메라 쪽만). 교체로 빠진 파츠는 원래 칸으로.
- 썸네일 = PartThumbnailRenderer(파츠당 1회 렌더 후 캐시, 프리팹·렌더러가 없으면 null도 캐시 → 빈 칸). 모바일 웹 속도는 미측정.
- 파츠: BladeA·GuardA·HandleA·Ornament(파랑)·OrnamentRed. B 세트 정의(BladeB·GuardB·HandleB.asset)도 있음 — BladeB 소켓은 BladeA 복사본이라 블레이드 에디터로 조정 필요. Art/Models/Title 모델은 칼 파츠가 아님(블레이드 에디터에 불러오지 말 것). 칼 파츠 VARCO 결과는 사용자가 전용 플로우로 정리할 예정.
- 부착 이펙트(AttachFx): AttachBurst_Metal_Hovl2 / Gem_Hovl2(스케일 0.15). 보석 색은 GemTintTargets 파티클에만.
- Ok 버튼 → RefinementScene: 칼날·가드·손잡이가 붙어야 눌림. CustomizeExit: SwordLoadout.Current 저장 → 입력 잠금 → FloorFollows=false → SlideAway 6개(위로 200 / 아래로 650 / FloorGroup 아래로 3) → 0.15초 뒤 ScreenFader로 nextScene. 거리·시간은 각 SlideAway 인스펙터.
- 저장: SwordRecord.ornaments 구조만 있고 저장/불러오기는 미구현.

### 에디터 도구
- 블레이드 에디터(Scene 뷰 오버레이, Editor/BladeEditor): 저장 = 파츠 포즈를 소켓 값으로 역계산해 BladeFit(Data/Parts/BladeFits/<칼날>_Fit.asset)에 기록. BladeFit = 칼날 소켓(가드·핸들)만, 보석 자리 = 가드 PartDefinition.sockets. 가드·핸들 칸은 미리보기만. 기존 Blade Socket Editor 창은 지우지 말 것. 보석을 핸들에 종속할지 미정.
- VFX 미리보기(메뉴 EndlessBlade/VFX 미리보기): 별도 공간, 원본 수정 없음. 최소화 버튼은 창 제목으로 찾음.
- Setup Stage 3D / Setup Part System: **플레이 중 실행 금지**. 기존 Stage가 있으면 참조만 다시 연결.

### Web 테스트 배포 (v0.19.4)
- 빌드 = 메뉴 EndlessBlade/Web 테스트 빌드 (재련 씬)(Editor/WebTestBuild.cs) → Builds/WebTest/<yyyyMMdd-HHmmss-sha>/. 메뉴 빌드만 127.0.0.1:8081에 자동 배포(직접 Build()·배치 빌드는 배포 안 함). 첫 빌드 약 25분, 이후 약 12분(Brotli 8분 포함). **현재 압축 = Brotli**(12-14 170138 빌드만 무압축 — 비교 시 맞출 것).
- 모바일: `pwsh -File Tools/WebDeploy/mobile.ps1`(주소 Builds/mobile-tunnel.log + /test/). 배포 = deploy.mjs·serve.mjs·selftest.mjs. HTTPS 호스팅 미연결.
- 재련 씬 Main Camera Depth·Opaque Texture는 On 유지(끄면 타격 불똥 사라짐). WebGL은 Mobile 품질만 포함(PC 품질은 그림자 샘플러 오류로 검은 화면).

### RefinementScene
- **PC 조작(v0.25.0)**: Player의 DesktopControls(입력)·AimSelector(조준)·InspectView(감상), Forging의 WorkMode(진입·종료·집기)·ForgingMotions(동작 코루틴), Forging/Stands/*의 WorkStation(이름·콜라이더), Forging/Hands의 HandCarry(손으로 든 재료), Forging/InteractionHud(프리팹). E 결정 = Core/AimRules 하나(표시와 실행 공용). DesktopControls.scheme: Auto = 모바일이면 터치, 아니면 PC(에디터에서 터치 흐름을 볼 땐 Touch로).
  - 모바일에서 작업 모드를 쓸 땐 WorkMode.Enter/Leave/Handle을 부르면 됨(입력 장치 모름). 작업 모드 안 클릭 = 기존 ForgingController.Tap(걷기·시선 이동은 터치 방식에서만. PC는 ForgingController.Station 지점만 받음).
  - **진입·종료(E)**: 모루·기름통만 작업 모드가 있음. 모루는 들어온 쪽 넓은 면 앞(AnvilStand의 긴 축 위치·면 거리를 반대 면에도 그대로, Core/WorkSpot)으로 0.45초 옮겨 서며 좌우축을 모루 긴 축(본체 로컬 x)에 맞춤 — 그 자리가 NavMesh 밖이거나(spotTolerance 0.1m) 지금 자리에서 NavMesh.Raycast가 막히거나 거기서 손이 안 닿으면 진입 취소(문구 없음). 기름통은 선 자리 그대로. WorkFraming이 시선·화각(+자리)을 바꾸고 종료 때 시선·화각만 복원. 종료하면 재료는 모루에 남고 도구는 계속 듦. 진열대(도구 작업대)는 든 채 조준하면 놓기만(재료 먼저, 다음에 도구를 **원래 자리**에 — 새 자리 만들지 말 것). 3회 이상 마친 칼날을 진열대에 놓으면 완료.
  - **닿는 거리(v0.28.0)** = Player의 ArmReach(어깨에서 실제로 손이 갈 점까지, arm 1.05m, 집게를 들면 +tongs 0.2m). 안내·E·작업 모드 클릭·터치 탭이 모두 이 판정을 씀. 터치에서 먼 탭은 걷기만 하고 다시 탭해야 실행. 모루는 WorkStation.body(모델 로컬 x = 긴 방향)·sideRange(-0.65~0.35, 뿔은 +x) 안에 서야 함.
  - **가열(v0.28.0)** = Props/Forge/FireZone(상자 = 불 영역, 기즈모 표시)에 든 재료의 메시 꼭짓점이 하나라도 들어가면 ForgingSession.Tick(inFire)이 열을 올리고, 빠지면 바로 식음. 열량 0.25를 넘으면 모루로 갈 수 있고, 후속 사이클은 끝까지 달궈야 담금질. 터치의 자동 시선은 다 달궈질 때까지 미룸(먼저 돌리면 불에서 빠짐).
  - **운반 자세(v0.29.0)**: 재료는 문(쥔) 순간의 각도 그대로 집게·손과 한 몸. **집게로 든 덩어리 광석은 왼손을 오른손(GloveR, TongsRig.mirrorHand)의 몸 기준 좌우 반전 자세에 맞춤(v0.32.0, Core/HandMirror)** — 예전엔 무는 점을 oreHoldPosition(숙임 20°에서 멈춤)에 둬서 고개를 숙이면 왼손이 높게 남았음. 긴 소재·칼날은 기존 운반 자세(wristSide). 집게 = TongsRig: 왼손목 좌우 자리 wristSide(가로 0.355m)가 빈 집게·광석·칼날 모두 같음(양손 폭 0.709m). 집을 때 왼쪽에서 다가가(liftAim 40°) 집게 쪽 가장자리를 물어 광석이 오른쪽 안에 옴(OreView.BiteLocal). 긴 소재·칼날은 시선에서 20~60°(longAim) 안으로만 다가가 물고, 드는 동안 **물린 점을 축으로 칼날이 돌아** 집게 방향(longYaw 15°)에 맞음(v0.30.0). 집게째 돌려 맞추면 왼손목이 꺾이니 되돌리지 말 것. 맨손 = HandCarry.wristPosition(카메라 기준, 광석·칼날 공통). **칼날을 쥐는 형태(holdInset 0.08, bladePosition·bladeEuler)는 사용자가 그대로 두라고 함 — 바꾸지 말 것.**
  - 감상(v0.29.0): 원본은 손에 그대로 두고 InspectCopy(렌더러만 복제, 색·발광은 매 프레임 원본에서 읽음)를 fadeSeconds 동안 투명 재질(OreFade)로 띄우고 지움. Inspect 레이어(9)를 InspectRig 겹침 카메라가 따로 그리고 메인 카메라는 피사계 심도(Rendering/InspectBlur.asset)로 흐림. InspectRig도 **MainCamera 태그**여야 레트로 팔레트가 유지됨(스택 마지막 카메라에만 적용됨).
  - **문구는 합의된 6개만**: [E] <이름> 사용 / [E] 집기 / [E] 집게 집기 / [E] 진열대에 놓기 / [E] 작업 마치기·[휠 클릭] 감상 종료(둘 다 우측 하단 CornerPrompt). 추가 전 CLAUDE.md "사용자에게 보이는 문구" 규칙대로 먼저 물을 것. 옛 "터치하세요" 안내(ForgingHud·PH_ForgingHud)는 삭제함.
  - **손·집게(v0.27.0)**: HandReach(뻗기·파지 자세·소매) + GloveFingers(펴기→Ready→Grip) + FingerChain(손가락 하나, 닿을 때까지 굽힘) + HandleRods(손잡이 막대 1~2개) + WristJoint(`cuff` 뼈를 팔꿈치 쪽으로 꺾음). 빈손 = 씬의 장갑 Transform(PC), idlePosition/Euler(세로).
    - 쥐는 회전은 **도구 기준으로 고정**: 집게는 모델 로컬 x가 손목 쪽(PH_HandL은 TongsModel의 자식), 망치는 놓인 자세 → 든 자세만 HammerRig.Lift로 이어짐. 든 뒤에 손이 자루에서 돌면 안 됨.
    - 광석을 쥐는 위치 = Hands의 HandCarry.oreGripShift(0 = 중앙). HandReach.slide는 도구 전용.
    - 조정 값(씬): fingerShift·palmGap·slide·handleRadius·gripTilt(12)·elbow(±0.45,-0.6,0.1), 엄지 thumbOppose/thumbCurl/thumbRadius(오른손은 굵은 자루라 왼손과 다름).
    - 집게: 모든 개폐가 TongsJaw.Aim을 지나 0~9°(손잡이 중심 간격 24~44mm)로 제한 — 60mm부터 검지가 펴져 44mm로 정함. 손잡이 대는 TongsReins가 휘게 하고, 두께마다 무는 위치가 다름(BiteDistance).
    - 검증 도구 = Editor/GripProbe(Begin/End 연속 사진 + 관통 mm, Still 클로즈업). 장갑 재출력 = Tools/BlenderEdit/rig_glove.py.
    - 한계: 팔뚝 모델이 없어 멀리 뻗으면 소매 속이 보임.
- 대장간 씬. 구상도 = 프로젝트 루트 UI/가공.png. **원석 가열·타격(v0.18.0)** = Forging 오브젝트(ForgingController + 순수 로직 Core/ForgingSession·OreShapes·BladeProfile). 터치 지점·콜라이더: Props/Forge/{Touch,FireZone}, Props/Anvil/{Touch,OreSpot}, Props/Hammer/{Touch,StrikeFace}+HammerRig, Forging/Tongs(TongsRig, Grip, PH_TongsModel), Forging/Ore(OreView·HeatGlow, PH_OreModel = Ore.glb 메시·재질, Touch, FinishedBlade=BladeA.glb). 테스트 = Scripts/Tests/EditMode(ForgingSessionTests).
- 플레이 중 SwordSpot 검은 숨김(ForgingController.hideInPlay)(값 조정용).
- SwordSpot(0.622, 0.667, 0.798) → **Sword(LoadoutSword, 로컬 (0,0,0.0914)) → Parts(SwordAssembly)**: SwordLoadout.Current(없으면 BladeA·GuardA·HandleA)를 Parts에 조립하고 길이 1.25·손잡이 원점 보정은 **Parts에만** 적용. **Parts 아래 파츠는 플레이 때 다시 조립되므로 직접 옮기지 말 것**(검을 옮기려면 Sword). 미리보기 재생성 = LoadoutSword.Build()(에디터). Directional(보라 0.6), 환경광 Flat (0.26, 0.21, 0.32).
- **화로**: Forge.glb + 자식 Firewood.glb. 화로 안쪽(모델 단위) 바닥 y 0.375, 폭 ±0.215, z +0.15~-0.13.
- 소품 = Art/Models/Refinement/*.glb(VARCO 플로우 Refinement 386c7a59), 대부분 yaw 180. 모루 (0,0,0.1)·yaw 150·스케일 1.25(사용자 조정). ArchWall은 앞면 로컬 +X라 yaw 90. 배치 값은 씬이 기준.
- 불·빛(v0.17.0, 미완): Environment/Fx의 ForgeFlames·ForgeEmbers·CoalFlames + ForgeFire·CoalGlow 조명 LightFlicker(intensity가 Light Intensity를 덮어씀, period 0.67초). 불 소리 = 각 Vefects 프리팹의 AudioSource, 전체 볼륨 = Environment/Fx의 SfxVolume(플레이 중에만). GlobalVolume(RefinementVolume.asset) — 카메라 후처리는 꺼 둠.
- 텍스처: 7개 GLB는 1K, 나머지 VARCO GLB 21개는 노멀 맵이 아직 2K.
- **냉각 전환·가열색**: FinalCoolProgress로 원석 투명화(OreFade) + 칼날이 안쪽에서 펴짐(BladeReveal, fadeGap 3mm). 가열색 = HeatGlow.heatColor(0≈600°C~1≈1100°C). 발광은 _EMISSIVE가 켜진 OreHeat.mat에서만 보임.
- **단조 순서(v0.32.0)**: 길이는 단계와 따로 타격마다 늘어남(원석 → 칼날 실제 길이를 timing.lengthCurve 0.4로 후반에 조금 빠르게, 키 사이 선형). 단면은 0~0.6 동안 계속 얇아지고(초반 빠르게), 0.35~0.6 끝 30%를 좁힘, 0.6~1 칼끝 쪽부터 날 단면. 실측 30타: 일반 16.6→37.5mm/타, 보너스(2타분) 35~68mm를 변형 시간 2배로. 예전엔 0.35~0.6 길이 정지 + 마지막 타격에 최대 231mm 몰림. **타격(v0.30.0)**: 칠 수 있으면 화면 어디를 눌러도 한 번 침(소재를 누르면 그 표면 점, 아니면 소재 가운데). 표식이 새로 뜬 뒤 1초(StrikeGuide.bonusSeconds) 안에 0.07m 안을 누르면 남은 타격을 2회 줄임(ForgingController.bonusHits, 판정 = Core/BonusWindow, 누른 순간 기준). 닿는 순간의 소리·불꽃·떨림 = StrikeFeedback(보너스음 forge_bonus.wav = Tools/StrikeSfx/bonus_ring.py로 합성). 변형은 망치 접촉 프레임에서 0.06초.
- **CoalBarrel = 담금질 통**: 안쪽 반지름 약 0.21m, 바닥 y 0.042. 자식 Touch·OilSurface(y 0.55)·OilRipple·QuenchSmoke + QuenchBarrel(quench_sizzle.wav). 위치 (1.80, 0, 0.08)(사용자 배치), 터치로 서는 자리 Forging/Stands/BarrelStand. **통·모루·진열대를 옮기면 Environment의 NavMeshSurface를 다시 굽고 Stand도 옮길 것**(안 하면 옛 자리가 보이지 않는 벽이 되고 새 통은 통과됨). 흐름: 마지막 타격 → ToQuench(열 유지) → 통 → 칼끝부터 담금 → 3초 냉각 → 꺼내 듦.
- **광석**: Ore.glb(1,500 tri, 길이 0.19m). 타격마다 칼날 텍스처로 섞임(OreSurfaceBlend).
- **은 광석(12-17, 에셋만·씬 미사용)** = Art/Models/Refinement/SilverOre.glb(1,500 tri, 0.108×0.071×0.190m, 바닥 가운데 피벗, 긴 축 z, 색·노멀·ORM 1K). 원본 = VARCO Refinement 플로우 노드 50b577e8(3,000 tri), 은맥 색·금속성·거칠기는 로컬에서 보정. 교체할 때 주의: OreView가 재질을 OreHeat로 바꾸고 **색 텍스처만** 가져가므로 그대로 넣으면 은의 금속 광택(ORM)이 안 나옴.
- **2D 조수(v0.30.0, 임시)** = 루트 BlacksmithAssistant(AssistantWalker, 구역 가운데 (3.65,0,2.85)·±0.7m, +z = 방 안쪽) / Card / Picture(Quad, URP Lit 컷아웃). 네 방향 무작위 걷기 = Core/WalkPlan, 길은 NavMesh.Raycast로 확인. 판은 카메라 쪽으로 돌고, 프레임은 보는 쪽 기준으로 고름. 그림은 SourceArt 원본을 고친 뒤 `python Tools/CharacterFrames/walk_frames.py`로 다시 뽑음(키·발 위치 맞춤). 플레이어와 충돌 없음.

## 다음 할 일 (우선순위 순)
- 추가 구현 뒤 WebGL 빌드(사용자 예정): 가열색·냉각 전환(v0.21.0), GLB 축소 효과(.data 전후)·모바일 웹 인벤토리 첫 표시 시간·실기기 터치·일시 정지 버튼 확인. HTTPS 호스팅 정보를 받으면 실제 배포. PH_PauseButton은 최종 이미지로 교체 필요.
0. 재련 PC 조작 남은 플레이 검증: 3회 이상 칼날을 진열대에 놓아 완료 / 감상 중 일시 정지 / 세로 화면의 운반 자세(wristSide.x는 계산값) / 실기기 터치. 보너스음은 사용자가 들어 보고 확정. TongsRig(226줄)·ForgingController(298줄)는 분리 후보. WebGL 미검증 — 브라우저는 커서 잠금 중 Esc를 잠금 해제에 쓰므로 풀리면 일시 정지로 처리(DesktopControls.UpdateCursor), 빌드에서 확인할 것.
1. 화로 화면: ① 화로 불꽃 파티클이 캡처 화면 왼쪽 끝이라 안 보임 → 화로 앞쪽으로 당기기 ② 캡처 화면 전체가 오돌토돌(원인 미확인) → Game 뷰에서 확인.
2. 화로 삽입 때 칼날 꼭짓점 16개가 화로 메시 안으로 판정됨(입구·바닥 실측 접촉 없음 → 열린 메시 판정 오차 가능, 미확정).
3. RefinementScene 구도·조명·소품 위치는 사용자 확인 대기, 가공 기능은 기획 대기. Customize → Ok → Refinement 경로는 v0.17.2 Sword 구조 변경 후 미검증(타이틀 → 재련 기본 검 경로만 플레이로 확인).
4. 미검증: UsdzImportBlocker / 부착 슬라이드(사용자 눈) / v0.2.0 Codex 변경 / 실기기 입력 / 가드가 있을 때 핸들 위치.
6. 사용자 삭제 대기(MCP 삭제 차단): 빈 Data/Parts/BladeFits/BladeA_Fit.asset, Assets/Readme.asset·TutorialInfo. BladeB_Fit의 옛 GuardA 보석 항목은 무시됨.
5. **재련 씬 바닥 LOD(v0.31.0, 본 씬 적용 완료)**: `Environment/Floor`의 타일 20개 = `Scenes/RefinementScene/FloorLod/FloorTileLod.prefab` 인스턴스(이름·위치·회전·스케일 원래대로). 가까운 단계 = 루트 렌더러(FloorTileLow.glb 메시 + FloorTileLowLit.mat, URP Lit), 먼 단계 = 자식 FloorTileFar(FloorTileFlat.asset + FloorTileFlat.mat, FloorTileTop_Base/Normal.png 1K). 에셋은 git e37fd51에서 GUID 그대로 복원(시험 씬은 복원 안 함). 저폴리 메시는 아직 `Scenes/RefinementFloorTest/FloorTileLow.glb`를 참조 — 그 폴더를 지우면 깨짐.
   - 전환: 프리팹 LOD0 screenRelativeHeight 0.5774(12-18 3m 값, 사용자 지시) + Cross Fade(애니메이션, 전역 LODGroup.crossFadeAnimationDuration 0.5초). **전환 거리 조절은 프리팹 한 곳.** 실측(카메라-타일 기준점 3D 거리, FOV 60): Mobile(lodBias 1) 3.00m, PC 값(lodBias 2) 6.00m, 페이드 0.5초. 작업 모드 화각 45일 때는 더 멀어짐(계산 약 8.4m, 미측정).
   - 콜라이더 없음·NavMesh 다시 굽지 않음(바닥 y 0 유지). **NavMesh를 다시 구우면 FloorTileFar도 수집되니 주의.**
   - 조사 기록: 루트 `재련씬_바닥벽_평면화_조사요약.docx`, 비교 이미지 `Archive/FloorCompare-20261217/`, 재생성 `Tools/LowPolyTile/bake_tile_top.py`(먼 단계)·`low_poly_tile.py`(가까운 단계). LOD 비교 씬 FloorLodtest는 git e37fd51. WalkControls.cs·Assets/_Recovery/0.unity는 그 씬용 잔여물.
   - 2차 후보(벽): 뒷면 제거 + 아치·기둥 저폴리. GLB에 TANGENT를 직접 쓰면 glTFast가 뒤집어 읽음.
7. 나중: 벽·바닥 텍스처 VARCO 재생성, 그림자 재도입 여부, 기획 남은 것(능력치 계산·재단조·연마·저장·훈련 정산).

## 주의 (실수했던 것)
- (12-18) execute_code에서 Mouse.current.position을 읽으면 에디터 상태라 0으로 보임(가상 입력은 게임 쪽엔 들어감) → 입력 확인은 InputSystem.onAfterUpdate의 Dynamic 갱신에서. GameObject.Find("GloveL")은 자식 메시(같은 이름)를 찾음 → "Player/Main Camera/Hands/GloveL" 전체 경로로. 모루 작업을 마치면 칼날은 모루에 남으니 담금질 전에 다시 집을 것.
- (12-18) 빌드 대상이 WebGL이라 에디터 플레이 중엔 품질이 Mobile로 고정되고 PC 품질을 고를 수 없음(SetQualityLevel 무시). PC 값 확인은 플레이 중 QualitySettings.lodBias=2로 대신함. 플레이 중 전체 삼각형 수(UnityStats)는 파티클로 출렁여 LOD 판정에 못 씀 → 타일 하나를 임시 카메라·단색 재질로 렌더해 판정.
- (12-16) 손 각도를 값만 바꿔 가며 맞추지 말 것 — 먼저 원인(리깅 가중치, 손 기준점, 손잡이 축·굵기 실측)을 확인. 망치는 손잡이 축이 자루 중심에서 5mm 어긋나 손가락이 파고들었음. 진열대를 조준해 확인할 땐 도구가 없는 빈 자리를 볼 것(도구를 가리키면 안내가 안 뜨는 것이 정상).
- (12-16) "손목 위치를 맞춰" 같은 요청에서 쥐는 형태·칼날 기울기까지 바꿔 지적받음 → 지목한 값만 바꿀 것. 상태를 바꿔치기한 화면(광석 쥔 손에 칼날)은 실제 파지와 다르니 실제로 집어서 확인할 것.
- (12-16) 가상 입력으로 검증한 뒤 멈출 때도 가상 장치 제거·실제 장치 복원을 할 것(남겨 두면 사용자가 플레이할 때 키가 안 먹힘).
- (12-16) 프리팹·씬에 저장된 문자열이 코드 기본값보다 우선 → 문구를 바꾸면 프리팹 값도 고칠 것. GameObject.Find에 전체 경로를 주면 꺼진 오브젝트도 찾음(표시 여부는 activeSelf로 확인).
- (12-15) 블렌더로 GLB를 다시 내보내면 메시 이름이 Mesh_0이 되어 Unity 하위 에셋 fileID가 바뀜 → 씬 MeshFilter 참조가 끊김. 원본처럼 meshes[].name을 지울 것. 감면(Decimate) 전엔 remove_doubles로 UV 이음매 꼭짓점을 합칠 것(안 하면 열린 엣지 1천여 개). VARCO 3D는 열린 엣지 0이어도 관통 틈이 있을 수 있음 → 위에서 격자 광선으로 확인.
- (12-15) 빌드 delayCall 예약과 직접 Build() 호출을 섞지 말 것. 실패한 빌드는 Assets/Resources에 PerformanceTestRun*.json을 남김.
- 스크립트 수정·Refresh 직후 바로 플레이하면 플레이 중 도메인 리로드가 한 번 더 일어나 비직렬화 필드(ForgingController._session)가 null → NRE 반복. 컴파일이 끝난 걸 확인하고 플레이할 것.
- 플레이 중 코드 수정은 적용 안 됨. 리프레시 중 끊기면 기다렸다 재시도.
- 씬에 직렬화된 값이 코드 기본값보다 우선 → 기본값을 바꿀 땐 SerializedObject로 씬 값도 갱신.
- 테스트 전 대상 에셋 스냅샷, 사용자 데이터는 건드리지 말 것(BladeB_Fit을 비운 적 있음).
- (12-15) 손목 기준점을 카메라 로컬로 잡으면 고개를 숙일 때 손목이 뒤집힘 → 수평 방향 기준.
- Unity 비활성이면 delayCall·ExecuteAlways가 안 돎. 입력 시뮬레이션: InputSystem.settings를 AllDeviceInputAlwaysGoesToGameView·IgnoreFocus로, 실제 장치 DisableDevice + AddDevice<Keyboard/Mouse/Touchscreen>("Test…") 후 모두 제거·설정 복원(장치는 플레이를 멈춰도 남음). 프레임 검증은 EditorApplication.update 프로브. asm.AutoAttach 전엔 Inventory.Take.
- SaveAsPrefabAssetAndConnect 반환값은 에셋 → 씬 참조는 씬 오브젝트로.
- BladeFit은 소켓 배열을 통째로 저장 → 공용 PartDefinition 소켓을 바꾸면 그 칼날은 다시 저장해야 반영. 파츠 크기(localScale)는 저장 안 함.
- execute_code에서 프로젝트 타입은 Assembly-CSharp가 아니라 **EndlessBlade.Runtime** 어셈블리에 있음 → System.Type.GetType("X, Assembly-CSharp")는 null. AppDomain 어셈블리를 돌며 GetType으로 찾을 것.
- 코드로 EditorSceneManager.OpenScene을 부르면 저장 확인 없이 현재 씬이 닫힘 → 먼저 isDirty 확인·저장. 사용자가 에디터에서 동시에 수정 중일 수 있음.
- (12-15) 캡처 코드에서 Main Camera를 옮기지 말 것(임시 카메라만) — 구도가 망가진 채 저장된 적 있음. 정상값 FOV 60, 로컬 (0,1.6,0), 회전 (0.1736482,0,0,0.9848078). 사용자가 플레이 중이면 MCP로 게임을 조작하지 말 것.
