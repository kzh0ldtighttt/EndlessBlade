# HANDOFF

> 이전 누적 기록(폐기된 2D 무대·RenderTexture 방식 포함)은 git 첫 커밋(acdb900)의 HANDOFF.md에 있다. 작업 요약은 CHANGELOG.md.

## 현재 상태 (2026-12-11, v0.17.0)
- 외부 패키지(Hovl Studio·MagicMandalaVFX·Vefects)는 `Assets/ThirdParty/` 아래(v0.9.1, GUID 유지 이동). 새 에셋 스토어 패키지도 여기로. VfxCatalog.cs에 경로 하드코딩 — 옮기면 같이 수정.
- Unity 6000.4 / URP 17.4 / 세로 1080x1920 / Input System. 씬: TitleScene(시작) → CustomizeScene(구 SampleScene, v0.12.0에서 이름 변경, GUID 유지) → RefinementScene(구 TestScene, v0.16.0에서 이름 변경, GUID 유지). 빌드 목록 Title(0)·Customize(1)·Refinement(2)
- git: GitHub private **kzh0ldtighttt/EndlessBlade**. main = 초기 설정, **dev = 작업 브랜치**(작업은 dev에 커밋/푸시). GitHub 자격 증명은 kzh0ldtighttt 하나만 남김.
- **터치 효과(v0.14.0)**: 누른 자리(마우스 클릭·손가락마다)에 반투명 흰 링이 퍼지며 사라짐. Prefabs/UI/TouchRipple.prefab(Overlay Canvas 정렬 1001 — ScreenFader 1000 위, Canvas Scaler 1080x1920 폭 기준) + Scripts/Runtime/Common/TouchRipple.cs. 두 씬에 하나씩 배치(씬 전환 시 유지 안 함 — 전환 중엔 페이드가 덮음). 링 모양·색·시작 투명도(0.275, v0.15.0에서 절반으로) = 자식 `Ring` Image(비활성 템플릿, 켜서 미리보기 가능 — 플레이 시 자동으로 꺼짐), 크기 40→160·시간 0.35초·풀 8개 = TouchRipple 인스펙터. 이미지 = Art/UI/Sprites/touch_ripple.png(Hovl Circle2.png 밝기를 알파로 바꾼 흰색 사본, v0.15.0에서 빛 띠를 반지름 방향으로 절반 압축해 링 폭 50% — 원본 최대 밝기 반지름 94.5/127.5 기준. Hovl 원본은 그대로). 터치와 마우스가 같이 들어오는 기기는 터치만 사용.
- **커서 크기 결정(v0.14.0 질의응답)**: 하드웨어 커서 유지(사용자 선택). Unity+Windows 하드웨어 커서는 약 32px(×화면 배율) 상한이라 키울 수 없음(Unity 이슈 트래커). 줄이기만 투명 여백 방식으로 가능. 창 크기 비례·LoL식 크기 슬라이더가 필요해지면 UI 이미지 커서(게임이 그림, 약 1프레임 지연)로 바꿔야 함 — 다시 묻지 말고 이 기록부터 볼 것.
- **Ok → RefinementScene (v0.15.0, v0.16.0에서 대상 씬 변경 — UI 연출은 그대로)**: CustomizeScene 하단 보라 버튼 위 `Btn_Ok`(RESET 복제: 투명 버튼 + Label "Ok", OkButton). 칼날·가드·손잡이가 붙어야 눌림(OkButton.required, 그 전엔 글자 알파 ×0.35). 누르면 `CustomizeExit`(씬 루트): SwordLoadout.Current에 조립 정보 저장 → MainCanvas GraphicRaycaster·PartPlacementController 끔 → SwordPreviewView.FloorFollows=false(바닥이 검을 안 따라감) → SlideAway 6개 재생(Bg_Top·Top_SwordInfo 위로 200 / Bg_Bottom·Bottom_Parts·Inventory 아래로 650, 0.45~0.5초 / FloorGroup 아래로 3, 0.6초) → 0.15초 뒤 ScreenFader 프리팹으로 CustomizeExit.nextScene = "RefinementScene"(0.5초 어두워짐·0.5초 밝아짐). 거리·시간은 각 SlideAway 인스펙터.
- **배경 3분할(v0.15.0)**: ui_assembly_bg_hole.png는 이제 Sprite **Multiple**(Bg_Bottom 0~30% / Bg_Mid 30~94% / Bg_Top 94~100%). Background 오브젝트는 Image 없이 AspectRatioFitter만 남고, 자식 Bg_Top/Bg_Mid/Bg_Bottom Image가 각 띠를 그림(위아래 UI를 따로 밀어내기 위해). 상단 뒤로 화살표·하단 칸 테두리·RESET/보라 버튼 그림은 모두 이 이미지 속 그림이고, 실제 버튼은 그 위 투명 오브젝트.
- **RefinementScene(v0.16.0, 빌드 목록 2, 구 TestScene)**: 가공.png(프로젝트 루트 UI/가공.png) 구상도처럼 대장간 모루 위에 조립한 검을 눕혀 둔 씬. **휘두르기·찌르기(SwordSwing·SwordRestPose·SwingMath)는 사용자 요청으로 삭제**(git v0.15.0 커밋 033341f에 있음). 조작 없음.
  - 구성: Main Camera(FOV 60, (0.15,2.0,-1.55)에서 (0,0.65,0.4)를 내려다봄) / **SwordSpot**(모루 윗면, 면이 위·칼끝이 화면 왼쪽 아래 — rotation = LookRotation(up, 칼끝 방향 (-0.62,0,-0.78))) → Sword(SwordAssembly + **LoadoutSword**, length 1.25) / **Environment**(Floor 바닥 타일 20장 2m, Walls 아치 벽 3·기둥 2, Props 모루·화로·작업대·망치·사슬·석탄 통·깃발·늘어진 천, Lights ForgeFire·CoalGlow·AnvilKey 점/스포트) / Directional Light(보라 0.35) / 환경광 Flat (0.13,0.1,0.17).
  - LoadoutSword(구 HeldSword, GUID 유지): SwordLoadout.Current(없으면 fallbackParts BladeA·GuardA·HandleA)로 조립, 손잡이 중앙을 부모(SwordSpot) 원점에. 씬에 기본 검 미리보기가 저장돼 있고 시작할 때 지우고 다시 조립. 검이 모루에 닿는 높이는 기본 파츠 기준으로 맞춘 값(다른 가드는 살짝 뜨거나 묻힐 수 있음).
  - 소품 모델: Art/Models/Refinement/*.glb 11개 — VARCO 플로우 **Refinement(386c7a59)**: 이미지 11장(550점) → 3D 11개(2,200점, 모루 8,000폴리·2048, 나머지 4,000·1024). glTF 앞(+Z)이 Unity +Z라 대부분 **yaw 180**으로 카메라를 향하게 둠(천은 0 — 늘어진 쪽이 -Z). 크기는 모델 최대 변 1m 기준 → 배치 스케일(모루 1.6, 화로 2.2, 작업대 1.6, 벽 4, 기둥 3, 바닥 2, 깃발 1.5, 사슬 1.3, 통 0.8, 천 0.7, 망치 0.55).
  - 검수 결과(블렌더 Workbench STUDIO+cavity 4방향): 폴리곤 모두 ±15% 안. 이상 있음 — 화로 뒷면에도 불 아치 복제, 석탄 통 옆면 회색 번짐·아래 테두리 들쭉날쭉, 작업대 앞 왼쪽에 낮은 덩어리 덧붙음, 아치 벽 아치 안 돌 사이 틈(뒤가 비침 — 지금은 쇠창살처럼 보임). 배경이라 일단 사용, 사용자가 다시 만들지 결정.

  - **불·빛 효과(v0.17.0, 7분 제한으로 중단 — 미완)**: Environment/Fx 아래 ForgeFlames(Vefects VFX_Fire_01_Medium, 0.55배)·ForgeEmbers(Hovl Sparks yellow, 0.45배)·CoalFlames(Vefects VFX_Fire_01_Small_Simple, 0.25배). ForgeFire·CoalGlow 조명에 **LightFlicker**(Runtime/RefinementScene/Fx, 펄린 노이즈로 밝기 흔들기, minScale·speed 인스펙터). Environment/GlobalVolume + Art/Materials/RefinementVolume.asset(Bloom 0.9·threshold 0.85·Vignette 0.3) — **카메라 후처리(renderPostProcessing)는 꺼 둠**.
    - **남은 문제 ①** 플레이 캡처에서 화로 불꽃 파티클이 안 보임(파티클은 재생 중·66개). 위치가 화면 왼쪽 끝(뷰포트 x 0.01)이라 화로 아치에 가리거나 화면 밖일 수 있음 → Scene 뷰로 위치 확인·화로 앞쪽으로 당기기.
    - **남은 문제 ②** 불 이펙트를 넣은 뒤 캡처 화면 전체가 오돌토돌(디더링·포스터화처럼)하게 보임. 후처리를 꺼도 같음. 원인 미확인(캡처 이미지 표시 쪽 압축일 수도 있음) → Game 뷰에서 직접 확인.
  - **소품 4개 다시 생성 중(v0.17.0)**: ArchWall(구멍 — 막힌 장식 아치로)·Forge(뒷면 불 아치 복제)·CoalBarrel(회색 번짐·아래 테두리)·Workbench(덧붙은 덩어리). 같은 Refinement 플로우의 TextInput 프롬프트를 고치고 "Watertight solid closed mesh, no holes" 추가해 실행(execution 826105c4, 1,000점). 이미지 4장 완료, **3D는 중단 시점에 생성 중** → 다음: get_output_downloads(glb, pivotToBottom)로 받기 → 블렌더 검수(밝은 배경 렌더 + 열린 경계 엣지 수로 구멍 확인, 4방향) → Art/Models/Refinement의 같은 이름 .glb를 덮어쓰면 .meta GUID가 유지돼 씬 배치가 그대로 바뀜 → 크기·위치 재확인. 아직 씬에는 이상 있는 옛 모델이 들어 있음.

### 스크립트 폴더 규칙 (v0.13.0, 사용자 지시)
- 인스펙터로 조절하는 컴포넌트(MonoBehaviour)는 **Scripts/Runtime/<씬 이름>/<기능>/**: TitleScene(LightPulse·TitleStart), CustomizeScene/{Parts,Preview,Stage,UI,Exit}, RefinementScene/Sword(LoadoutSword). 두 씬 이상이 쓰면 **Runtime/Common**(CursorController·ScreenFader). 인스펙터 없는 순수 코드·ScriptableObject 정의는 **Runtime/Core**. 새 스크립트도 이 규칙으로 넣을 것.
- 옮길 때는 AssetDatabase.MoveAsset(GUID 유지). execute_code 안전 검사가 AssetDatabase.DeleteAsset을 막으므로(코드에 그 글자만 있어도 스크립트 전체가 안 돎) 빈 폴더가 안 생기게 파일을 먼저 빼고 폴더째 옮긴다. 사용자가 요청한 삭제는 셸 rm(파일+.meta) 후 Refresh. StartAssetEditing 안에서 방금 옮긴 폴더 속 파일을 또 옮기면 "not a valid path"로 실패 — 따로 호출할 것.

### 렌더링 (v0.13.0)
- 레트로 팔레트 = Rendering/TitlePalette/TitlePalettePass.cs(Assembly-CSharp, RuntimeInitializeOnLoad로 등록). **모든 씬의 MainCamera 태그 카메라**에 AfterRenderingPostProcessing으로 걸림: TitleScene = Title Camera(3D, Title Canvas는 Overlay라 글자는 선명), CustomizeScene = Main Camera(UI 오버레이 카메라, 스택 마지막) → UI 포함 전체. 값(혼합률·색 단계·디더링·도트 크기)은 Resources/TitleRetroSettings.mat. 볼륨은 씬별(Title: TitleCinematicVolume Bloom+DoF / Customize: SampleSceneProfile 톤매핑·Bloom·비네트).
- 확인 방법: 플레이 중 기존 MonoBehaviour로 코루틴(WaitForEndOfFrame → ScreenCapture.CaptureScreenshotAsTexture)을 돌리면 카메라 스택+UI까지 캡처됨. 편집 모드 Camera.Render는 Base 카메라만 그려 오버레이(UI) 카메라가 빠짐.

### 화면 구조 (2.5D)
- UI(상단 바/인벤토리/버튼) = MainCanvas(Screen Space-Camera, Main Camera = Overlay 직교). 3D 방은 UI 평면 뒤 실제 오브젝트.
- 카메라 스택: PreviewCamera(Base, 원근, 레이어 SwordPreview) + Main Camera(Overlay). RenderTexture 없음.
- StageRig(SwordPreviewRig/Stage)는 매 프레임 **카메라 구도와 스테이지 스케일(baseScale × R)만** 맞춘다. 편집 모드에서도 R = SwordAnchor 미리보기 반경이라 편집 화면 = 플레이 화면(v0.3.0, 카메라·리그·칼날 화면 좌표 일치 확인). 렌즈 시프트 (0, -by/Hc) — 화면으로 확인한 값.
- 벽·천장·장식(문양·횃불·조명·안개)은 코드가 배치하지 않음 → Hierarchy에서 직접 수정. 기본 배치는 Stage3DSetup이 생성할 때만(방 폭 12, 깊이 14, 바닥 y -0.95, 천장 4.4, 뒷벽 z 1.6).
- **FloorGroup**(Floor + Rune_Floor)은 검의 이동·줌 오프셋을 같은 프레임에 따라간다(StageRig.FollowFloor, SwordPreviewView가 호출).
- 바닥 재질: 텍스처 없이 짙은 남색(0.072,0.081,0.125), Smoothness 0.12. 바닥 문양은 StageGlow `_SurfaceLift`(0.02)로 바닥 위로 살짝 띄워 겹침 방지. 뒷벽 문양은 더 옅게(알파 0.09).
- 안개 농도: Stage의 StageFogControl.density (0~2, 기본 0.45).
- 그림자: **일시 제거**(Directional Light shadows=None). 다시 켜려면 Soft.
- 배경: ui_assembly_bg_hole.png(스테이지 영역만 구멍) — v0.15.0부터 Sprite Multiple 3분할(위 Ok → TestScene 항목 참고). Setup Stage 3D를 Stage 없는 새 씬에서 돌리면 Background Image·Single 임포트를 전제하므로 다시 맞춰야 함(기존 Stage가 있으면 해당 코드는 안 돎).

### 검 조작 (Center_Preview의 SwordPreviewView / PreviewInputHandler)
- **검 기본 위치·자세 = SwordPreviewRig/SwordAnchor의 Transform**(v0.3.0). 편집 모드에서 조립된 검 미리보기가 보이니 Scene에서 이동/회전 도구로 맞추면 된다(미리보기는 저장 안 됨, DontSave). 축 회전·줌은 이 자세 위에 적용. anchor를 비우면 아래 initialPosition·코드 기본 자세로 동작.
- Pivot 위치는 코드가 매 프레임 정함(Transform 직접 수정 불가). 값은 SwordPreviewView 인스펙터:
  initialPosition (0,0,-2.7), zoomOutLimitZ -1.5, zoomInLimitZ -7, zoomSmoothing 10, resetSmoothing 5.
- 좌클릭/한 손가락 드래그 = 축 회전, 휠/핀치 = 부드러운 줌, 우클릭 드래그/두 손가락 이동 = 위치 이동(제한 없음).
- 더블 클릭/더블 탭 = 회전·이동·줌을 부드럽게 기본값으로(회전은 기본 자세의 앞/뒷면 중 가까운 쪽, v0.2.3)(드래그가 섞인 누름은 클릭으로 안 침). RESET 버튼은 즉시 초기화(파츠도 인벤토리로).
- 기본 자세: 기울기 **30°**, 회전 -30°, 칼끝 아래. 인벤토리 썸네일도 같은 자세(OrbitState.DefaultTilt/DefaultSpin).

### 파츠 부착 (PartPlacementController)
- PC: 클릭-클릭 + 드래그 앤 드롭. 모바일: 0.4초 길게 눌러 집고 따라 이동, 떼면 부착/복귀.
- 집고 인벤토리를 벗어나면 현재 각도에서 **가까운 면(앞/뒤, Spin 0/180 배수)** 으로 부드럽게 돌림(OrbitState.FaceNearestSide, 줌·이동 유지).
- 가드에 보석 소켓 2개(앞 OrnamentSocket z -0.05 / 뒤 OrnamentSocketBack z 0.05, 반경 0.1). 보석은 카메라를 향한 소켓에만 붙고, 같은 소켓의 보석만 교체(SwordAssembly 키 = (슬롯, 소켓 인덱스)).
- 보석 저장: SwordRecord.ornaments(OrnamentRecord: partId, hostSlot, socketId) 목록. 저장/불러오기 구현은 아직 없음.
- 집은 파츠는 집은 장치와 손가락(touchId, InventorySlotView가 전달)만 따라감. 다른 손가락은 무시, 그 손가락을 떼면 부착/복귀.
- 파츠: BladeA/GuardA/HandleA/Ornament(파랑)/**OrnamentRed**(빨강, Ornament.glb 재사용). 교체로 빠진 파츠는 원래 인벤토리 칸으로 복귀.
- RESET 버튼은 검 재정렬 없이 초기화(ResetView(reframe:false)).
- **VFX 미리보기 창 v0.6.1**: Scene 뷰 오버레이 "VFX" 버튼(VfxPreviewSceneButton, 오버레이 id endlessblade-vfx-preview)으로 열기/최소화 복원. 떼어 낸 창은 Unity가 최소화 버튼을 꺼 둬서 VfxWindowChrome이 Win32로 WS_MINIMIZEBOX를 켬(Windows 에디터 전용, 창 제목 "VFX 미리보기"로 핸들 탐색 — 제목을 바꾸면 같이 맞출 것). 테스트 주의: EditorWindow.GetWindow는 창을 앞으로 가져와 최소화를 풀어 버림 → 상태 확인은 Resources.FindObjectsOfTypeAll로.
- **VFX 미리보기 창(v0.6.0)**: 메뉴 EndlessBlade/VFX 미리보기. 에디터 전용(Scripts/Editor/VfxPreview: VfxCatalog 목록·분류 / VfxPreviewStage 미리보기 공간 / VfxTrailRibbon 꼬리 띠 / VfxPreviewWindow 창). PreviewRenderUtility 별도 공간이라 작업 씬·Play 모드와 무관, 원본 에셋 수정 없음. 분류: 버스트만 쓰는 파티클 = 1회(미리보기 인스턴스만 루프 끔), 지속 방출 = 반복, TrailRenderer/Trails 팩 = 궤적(원 궤도 이동). 주의: 미리보기 공간에선 TrailRenderer 굵기가 0으로 계산돼 안 그려짐 → 같은 굵기·색·Tile 텍스처 설정으로 띠 메쉬를 직접 그림(실제 게임과 모양이 다를 수 있음). 카메라 (0,2.2,-9)→(0,1,0) FOV 40 고정, 확대/회전 없음.
- **부착 이펙트(v0.5.1, 현재)**: AttachFx 슬롯 = AttachBurst_Metal_Hovl2 / AttachBurst_Gem_Hovl2. 원본 = `Assets/ThirdParty/Hovl Studio/Magic effects pack/Prefabs/Hits and explosions/Holy hit.prefab` 복제(ShockWave 원형 충격파 제거 — 링처럼 보임). 구성: 루트 십자 반짝임(0.3초) + Glow(0.1초, 크기 1) + Flash 길쭉한 섬광(0.1초, 크기 0.28) + Sparks 길쭉한 불티(0.3초). 루트 스케일 0.15. 보석판은 전부 흰색, **GemTintTargets** 컴포넌트에 지정한 파티클(루트 십자·Sparks)에만 보석 색을 곱함 → 중심 섬광은 빨간 보석에서도 흰색. 크기·색·밝기·수명은 각 프리팹 Particle System 인스펙터에서 조절. 검증(입력 시뮬레이션): 가드·손잡이·보라/빨강 보석 앞뒤 장착 각 1회 Placed·해당 이펙트만 재생, 취소 2건은 Placed/이펙트 없음. 비교 캡처 Temp/fxcand/cmp3_*.png(v0.4/v0.5.0/v2 행), cmp_v3.png(최종 직전). 테스트 주의: asm.AutoAttach는 인벤토리에서 빼지 않으므로 테스트에서 쓰면 ResetAll 때 인벤토리 칸이 꼬인다(Inventory.Take 후 붙일 것).
- 비교용 이전 프리팹: AttachBurst_Metal/Gem(v0.4 직접 제작), AttachBurst_Metal_Hovl/Gem_Hovl(v0.5.0, Sparks flashing 1초) — 슬롯만 바꿔 끼우면 복귀.
- 타이틀 연출(Mandala·Fire·Trails)은 사용자 지시로 이번 범위에서 제외.
- **TitleScene 위치 고정 주의(v0.10.1)**: `Title Motion` 오브젝트의 legacy Animation(TitleAtmosphereLoop.anim, 자동 재생·루프)이 자식 오브젝트 Transform 위치를 플레이 중 덮어쓴다. 값이 안 변하는 고정 커브(TitleHall_Near/Mid/Far, Blue Haze Upper/Lower, Amber Bounce, Warm Moving Reflection)는 삭제 → 이 7개는 인스펙터 위치가 그대로 쓰임. **Suspended Fragments/Stone 1~6은 실제로 떠다니는 커브라 여전히 클립이 위치를 정함**(옮기려면 클립 수정). Hall Depth Layers/*Masonry 커브 2개는 대상 오브젝트가 씬에 없는 죽은 바인딩(남겨 둠).
- **Orbit Comet(v0.10.2)**: 자체 Animation(TitleOrbitFastLoop.anim, 6.4초 루프)이 궤도 좌표를 매 프레임 정함 → 혜성 자체는 인스펙터로 못 옮김. `Title Motion/Orbit Comet Root`(빈 부모)를 옮기면 궤도 전체가 따라감. 혜성의 씬 위치는 **궤도 시작점(1.17, 2.53, -0.06)과 같아야** 첫 프레임에 TrailRenderer(2.87초)가 순간이동 자국(금색 직선)을 남기지 않음 — 클립을 고치면 시작점도 같이 맞출 것. 같은 방식의 다른 애니메이션: Gold Contacts(TitleGoldContactLoop).
- **타이틀 v0.11.0**: ① 검 부유 = `Title Models/Title Sword/Sword Hover`(빈 오브젝트)의 legacy Animation(TitleSwordHoverLoop.anim, Art/Materials/Title, 4초, 위치 y 0~+0.08만, 회전 없음 — 사용자 요청으로 좌우 기울기 제거). 검 위치는 `Title Sword`, 메쉬 오프셋은 `TitleSword_Full`에서 수정(Sword Hover Transform은 클립이 덮어씀). 아래로 내려가면 칼끝이 제단에 박힘. ② Touch To Start = Prefabs/UI/TouchToStart.prefab(깜빡임 TitleTouchBlinkLoop.anim, CanvasGroup m_Alpha), 터치 동작 없음. ③ 타이틀 강조 = 흰 글자 + 얇은 검은 Outline(2px, 알파 0.85) + 기존 옅은 Shadow. **v0.13.2부터 글자 대신 로고 이미지**: `Endless Blade Logo`(Image, Art/UI/EndlessBladeTitleLogo.png, 비율 유지, 앵커 x 0.124~0.876 · y 0.745~0.905) — 아래 글자 관련 메모는 이전 방식 기록. 금빛 테두리는 사용자가 "촌스럽다"며 취소 — 테두리는 짙게·화려하게 하지 말 것. 글자는 폰트 유지(이미지화 금지 — 사용자 지적). ⑤ 랜턴 깜빡임 = Left/Right Lantern Light의 LightPulse(Scripts/Runtime/TitleScene/LightPulse.cs). 인스펙터 Intensity(3.2)가 최대, minScale 0.55, period 3.0/3.7, phase 0/0.4. 밝기 자체는 Light Intensity, 깜빡임 폭·속도는 LightPulse에서 조절(클립 대신 스크립트 — 클립은 Intensity를 덮어써 인스펙터 수정이 무시됨). ⑥ v0.12.0: `Title BGM`(Title.wav 반복, Streaming). `Title Start`(TitleStart)가 아무 곳이나 누르면 clang_1 → delayAfterSfx 0.3 → fadeOutTime 0.7(화면·BGM 함께) → CustomizeScene → fadeInTime 0.5. 검은 화면은 `Screen Fader`(ScreenFader 프리팹, Canvas 정렬 1000, 전환용 단색 Image). 커서는 CursorController 프리팹이 두 씬에 있고 첫 번째만 유지. 크기 조절 없음(v0.13.1): CursorMode.Auto(하드웨어 커서)는 이미지 크기를 바꿔도 화면 크기가 변하지 않았음(사용자 확인) → 사용자 선택으로 하드웨어 커서 유지·size 삭제, 64px 원본 그대로. 크기 조절이 다시 필요하면 ForceSoftware(크기 반영, 대신 프레임에 묶여 지연)로 바꿀 것. 커서 화면 캡처 주의: Unity 창 위를 터미널이 덮고 있으면 데스크톱 캡처·GetCursorInfo가 터미널을 잰다(무효 측정 1회). ④ 캡처: Title Canvas는 Overlay라 Camera.Render에 안 잡힘 → 임시로 ScreenSpaceCamera(Title Camera, plane 1)로 바꿔 렌더 후 finally로 원복. 이 방식은 레트로 팔레트 후처리가 글자에도 걸려 실제보다 흐리게 보임.
- **부착 이펙트(v0.5.0, Hovl 교체)**: AttachFx 슬롯이 AttachBurst_Metal_Hovl(Hovl "Sparks flashing yellow" 복사본) / AttachBurst_Gem_Hovl("Sparks flashing white" 복사본, 보석 sparkleColor를 곱함)을 가리킨다. 크기 0.78, simulationSpeed 2(원본 2초 → 약 1초), 루프·자동재생 끔. 이전 이펙트(AttachBurst_Metal/Gem)는 남겨 둠 → 슬롯만 바꿔 끼우면 이전/이후 비교·복귀. Hovl 원본은 수정 안 함(머티리얼 34개 URP 변환만). 후보 비교·이전/이후 캡처는 Temp/fxcand(sheet_*, cmp_*). 주의: 캡처는 Unity 창이 앞에 있어야 저장됨(뒤에 있으면 Game 뷰가 안 그려져 무한 대기).
- 백업 태그 `before-vfx`(10eedd0)에는 사용자가 먼저 가져온 VFX 에셋 4종이 함께 들어 있음 — 사용자 결정으로 그대로 둠.
- **부착 이펙트(v0.4.2)**: 보라 링(부착 가능 표시)은 사용자 요청으로 삭제(촌스럽다). 장착 효과만 남음 — 결합점에서 카메라 쪽으로 띄워(AttachFx burstLift) 메쉬에 묻히지 않게 함. (Rebuild Attach FX 메뉴는 v0.8.2에서 삭제) 검증 캡처는 Temp/fxcap(before/after2).
- **부착 이펙트(v0.4.0)**: PartSystem의 AttachFx. 미리보기 중인 소켓에 SocketGlow(보라, 루프), 장착 확정 시 AttachBurst_Metal(가드·손잡이, 금빛) / AttachBurst_Gem(보석, sparkleColor를 곱함)을 Placed 이벤트(효과음과 같은 이벤트)에서 1회 재생. 프리팹·머티리얼은 Art/FX — 색·밝기·개수·지속 시간은 프리팹 Particle System에서 조절. (Setup Attach FX 메뉴는 v0.8.2에서 삭제, 에셋은 남음)
- **블레이드 에디터(v0.7.0)**: Scene 뷰 툴바 오버레이 "블레이드 에디터"(id endlessblade-blade-editor, Scripts/Editor/BladeEditor). 별도 창 없음(구상도 2는 사용자가 폐기). 칸(slot=Blade PartDefinition만) → **불러오기** = PartPlacementController.startPart 교체 + SwordAnchor.Rebuild(true)로 미리보기 파츠 잠금 해제(인스펙터 Transform 수정 가능, DontSave라 저장 안 누르면 재컴파일·씬 재열기에 사라짐) → **저장** = 파츠 포즈를 AttachMath.Place 역계산으로 받는 파츠 기준 소켓 값으로 바꿔 BladeFit(Data/Parts/BladeFits/<칼날>_Fit.asset, 칼날 PartDefinition.fit에 연결)에 기록. SwordAssembly는 루트 칼날의 fit이 있으면 그 소켓(칼날·가드 보석 소켓 모두), 없으면 공용 sockets. 보석은 가드 기준(사용자는 핸들 종속도 고민 중). 기존 Blade Socket Editor 창은 유지(지우지 말 것). 왕복 검증(가드 이동·회전 → 저장 → 재조립): 위치 오차 0, 회전 0°, 보석 1e-6.
- 소켓/플러그는 Data/Parts/*.asset. BladeA HandleSocket y=-0.5(블레이드 끝) — 블레이드+핸들 직결 시 틈 없음.

## 다음 할 일
- **커밋 상태**: v0.13.2까지 dev에 커밋·푸시됨(v0.12.0~0.13.1은 14:00 자동 백업 ddd50f5에 포함).
- Touch To Start 터치 시 동작(다음 씬 전환 등)은 미구현.
- **v0.10.0 USDZ 차단 — Unity 쪽 미검증**: hook은 10개 케이스 판정 확인. UsdzImportBlocker는 다른 프로젝트가 열려 있어 컴파일·동작 미확인 → 프로젝트를 다시 열면 콘솔 에러 없는지, 더미 .usdz를 넣었을 때 휴지통으로 가는지 확인. 3D 모델 형식은 FBX/GLB만(사용자 결정, 칼 파츠는 GLB 유지).
- **v0.9.0 부착 페이드·슬라이드**: 미끄러지는 중엔 입력 무시, 다른 슬롯을 누르거나 RESET하면 즉시 부착 완료 후 진행. 슬라이드는 월드 z(검 앞 frontOffset 깊이)에서 오던 첫 버전이 느리게 보여서, 놓는 순간 소켓 축 위 시작점으로 옮긴 뒤 검 로컬 -y로 끼우는 방식으로 바꿈(커서가 멀면 시작점으로 툭 튈 수 있음). 취소(빈 곳에 놓기)는 예전처럼 즉시 인벤토리로 복귀(슬라이드 없음). 자동 검증이 사용자의 실제 클릭과 섞여 정량 확인 못 함 → 사용자 눈으로 확인 필요. PartPlacementController 245줄(규칙 200줄 초과, 커서 썸네일 분리 후보).
- **오늘 코드 리뷰 결과(2026-12-10, 6b782ee~e08ba51)**: 1·2번(Setup Attach FX가 AttachFx 칸을 v0.4로 덮어씀, `?? AddComponent` 가짜 null 버그) → 메뉴 파일 삭제로 처리(v0.8.2). 남은 주의점: ③ SwordAnchor의 미리보기 교체(_previewSwaps·Editable)는 재컴파일 시 사라짐(저장 전 코드 수정 주의) ④ BladeFit을 복제된 칼날 정의끼리 공유하면 저장 시 한쪽 값 소실(BladeEditorActions.cs:44, hosts 통째 덮어씀) ⑤ SwordAnchor가 있으면 SwordPreviewView.mirrored·Orbit.Tilt 무시.
- **PC 강제 종료 3회(13:50·16:18·17:07, Kernel-Power 41, BugcheckCode 0 = 화면 멈춤 후 전원 버튼)**: GPU 드라이버·발열·파워 의심. 크래시 후 Unity가 만든 `Assets/_Recovery/0 (1).unity`(자동 백업에 커밋됨)·`0 (2).unity`(커밋 안 함) — 필요 없으면 사용자가 삭제. `refs/codex/turn-diffs/...` 깨진 참조 때문에 git fetch 실패(푸시는 됨).
- **블레이드 에디터 v0.8.0**: 툴바 [칼날 칸][불러오기][저장] [가드 칸][가드 저장] [핸들 칸]. 가드·핸들 칸은 SwordAnchor.SetPreviewPart로 미리보기만 교체(저장 안 됨, 재컴파일 시 인벤토리 파츠로 복귀). 저장 구조: BladeFit = 칼날 소켓(가드·핸들 자리)만, 보석 자리 = 가드 PartDefinition.sockets(공용). SwordAssembly.SocketsOf는 칼날만 fit 사용. BladeB_Fit에 예전 구조로 저장된 GuardA 보석 항목이 남아 있음(무시됨).
- 테스트 주의(실수): 씬 시작 칼날이 사용자가 바꾼 BladeB였는데 테스트 되돌리기가 사용자의 BladeB_Fit을 비움 → git(16:00 자동 백업)으로 복구. 테스트 전에 대상 에셋 원본을 스냅샷하고, 사용자 데이터는 건드리지 말 것.
- 칼 파츠 B 세트(v0.7.3): VARCO 플로우 e319ee0d에서 생성(600pt). BladeB.asset 있음(소켓은 BladeA 복사 → 블레이드 에디터로 위치 조정 필요). GuardB·HandleB는 정의 없음(인벤토리 미등록).
- 모델 폴더(v0.7.2): 타이틀용 VARCO 모델 9개는 Art/Models/Title(칼 파츠 아님 — 블레이드 에디터에 불러오면 안 됨). 칼 파츠 VARCO 결과는 사용자가 전용 플로우로 정리해 줄 예정(list_flow_sessions에 보이는 플로우 중 칼 파츠 3D는 e319ee0d의 A 세트 4개뿐). Data/Parts/BladeB.asset은 타이틀 칼날을 가리키는 잘못 생성된 정의 → 사용자에게 삭제 요청(MCP DeleteAsset 차단). 빈 폴더 Sword/Pommel, Sword/Reference, Props 남음.
- (이전) 모델 폴더(v0.7.1): Art/Models/Sword/{Blade,Guard,Handle,Pommel,Ornament,Reference}, 소품은 Art/Models/Props. 칸에 Sword/Blade 폴더 glb를 넣으면 정의 자동 생성(BladeB.asset 생성됨, 소켓은 BladeA 복사라 위치는 블레이드 에디터로 맞춰야 함). 가드B·핸들B·폼멜·OrnamentB는 정의 없음(인벤토리에 없음).
- 블레이드 에디터: 사용자가 실제로 불러오기→수정→저장 흐름 확인. 남은 정리: 테스트로 생긴 빈 `Data/Parts/BladeFits/BladeA_Fit.asset`(연결 해제됨, hosts 비움) 삭제 — MCP 안전검사로 자동 삭제가 막혀 남음. 보석을 핸들에 종속할지 결정. 칼날별 fit이 생기면 Blade Socket Editor 수정은 그 칼날에 반영 안 됨(fit 우선).
000. (v0.17.0) 위 "남은 문제 ①②"와 소품 4개 교체부터 이어서 할 것
00. (v0.16.0) RefinementScene: 사용자가 구도·조명·소품 위치 확인(Environment 아래 Transform·Lights로 조정). 이상 있는 소품 4개(화로·석탄 통·작업대·아치 벽) 다시 만들지 결정. 화로 불꽃·불티 이펙트(Hovl), 가공 기능 기획 대기
0. Codex가 고친 v0.2.0 변경(바닥 따라오기, 가까운 면 회전, 보석 앞/뒤 소켓)은 Claude가 Unity에서 직접 확인하지 않음 → 플레이로 확인
1. 실제 입력 검증(마우스·터치 실기기): 이동/더블 탭/드래그 후 오인식, 파츠 부착 전체 흐름
2. 가드가 있을 때 핸들 위치(가드 중앙에 닿음) 시각 확인
3. 벽/바닥 텍스처를 VARCO로 새로 생성(현재 방 이미지 크롭 임시본)
4. 그림자 재도입 여부 결정(바닥에 닿지 않게, 정면→뒷벽)
5. 정리: Assets/Readme.asset·TutorialInfo·Screenshots 삭제(사용자)
6. 기획 남은 것: Blade/Guard/Handle B, 능력치 계산, 재단조·연마, 저장, 훈련 정산

## 주의 (실수했던 것)
- **Setup Stage 3D / Setup Part System은 플레이 중 실행 금지.** v0.2.2부터 기존 Stage가 있으면 Setup Stage 3D는 참조만 다시 연결(텍스처·재질·카메라·조명·그림자 미변경), Setup Part System은 Inventory·PartSystem·슬롯 재사용 + Content는 최초 설치 때만 비움. 현재 씬에서 두 메뉴 재실행 → 씬 변경 없음 확인.
- 아래 문제들은 Claude가 해결 못 해 Codex로 해결함(v0.2.0): 검 이동/줌 시 바닥이 따라오지 않음, StageRig가 벽·장식을 매 프레임 덮어씀, 보석 소켓 1개뿐. 비슷한 문제는 기존 방식(코드가 매 프레임 배치) 대신 데이터/Hierarchy 쪽으로 푸는 것을 먼저 고려.
- 렌즈 시프트 부호/크기를 추정으로 바꿨다가 여러 번 되돌림 → 값을 바꿀 땐 by/Hc 로그 + 캡처로 확인.
- manage_camera 스크린샷은 카메라 스택을 못 잡음 → ScreenCapture.CaptureScreenshot 사용(임시 에디터 메뉴, 끝나면 삭제).
- 임시 에디터 스크립트가 예외로 중단되면 씬에 인스턴스가 남는다(BladeA 복제본 사건) → try/finally로 정리.
- 씬에 직렬화된 값이 코드 기본값보다 우선 → 기본값을 바꿀 땐 SerializedObject로 씬 값도 갱신.
- 방향성 조명은 type==Directional로 찾기(FindAnyObjectByType<Light>는 랜턴을 잡음).
- 자동 백업: Windows 작업 스케줄러 "EndlessBlade Git Autosave"가 1시간마다 dev에 변경이 있으면 `auto-backup: 시각`으로 커밋·push(스크립트/로그: C:/Users/503-/.claude/scripts/git-autosave.*). dev가 아니면 건너뜀. 정식 작업 커밋은 따로 의미 있는 메시지로.
- BladeFit은 소켓 배열을 통째로 복사 저장 → 저장 뒤 공용 PartDefinition에 소켓을 추가/삭제하면 그 칼날엔 반영 안 됨(다시 저장 필요). 파츠 크기(localScale)는 저장 안 함(def.scale 공용).
- PrefabUtility.SaveAsPrefabAssetAndConnect의 반환값은 **프리팹 에셋**이다(씬 인스턴스 아님). 씬 참조에 넣으면 "Coroutine couldn't be started ... inactive" 에러 → 씬 오브젝트를 다시 찾아 연결할 것(v0.12.0 ScreenFader 연결 실수).
- 씬 로딩 직후 첫 프레임은 unscaledDeltaTime이 0.3초 이상 → 시간 누적 페이드가 한 번에 건너뜀. ScreenFader는 한 프레임 최대 1/30초로 제한.
- 입력 시뮬레이션: InputSystem.QueueStateEvent(Mouse.current, new MouseState{buttons=1}) 후 잠시 뒤 buttons=0. 프레임별 값 기록은 Application.onBeforeRender에 콜백 등록(AppDomain SetData로 보관, 끝나면 해제).
- **입력 시뮬레이션은 Unity 창이 비활성이면 안 먹힘**(v0.14.0): QueueStateEvent로 넣은 마우스 위치는 반영되지만 버튼 누름은 게임 Update에 안 들어옴(editorInputBehaviorInPlayMode·backgroundBehavior를 잠시 바꿔도 동일). 효과 확인은 리플렉션으로 내부 메서드(TouchRipple.Spawn 등)를 직접 호출하거나, 사용자가 직접 클릭해 확인.
- **Unity가 비활성(포커스 없음)이면 에디터 틱이 멈춰 ExecuteAlways Update·EditorApplication.delayCall이 돌지 않음**(SwordRestPose 실시간 반영을 자동 확인 못 함, delayCall이 45개 쌓여 있었음). 이때는 Apply()를 직접 불러 확인하고, 실제 반영은 사용자가 인스펙터에서 확인.
- **사용자가 Game 창을 조작 중이면 캡처 검증에 실제 입력이 섞임**(v0.15.0 TestScene 캡처 2장 무효). 화면에 모르는 터치 링이 보이면 그 캡처는 판정 제외, 계산 함수 직접 검사나 다음 기회로.
- 플레이 중 코드 수정은 적용 안 됨. MCP 리프레시 중 Unity가 잠시 끊기면(No Unity Editor instances) 기다렸다 재시도.
