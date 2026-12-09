# HANDOFF

## 현재 상태 (2026-12-09)
명세: C:\Users\503-\Documents\Codex\2026-12-09\new-chat\outputs\Unity-Mobile-Prototype-Spec.md
- 완료: 세로/전체화면/안전영역 렌더 설정, MainCanvas(Scaler 1080x1920, Match 0) + SafeArea 루트 + 상단/중앙/하단 빈 영역 (EndlessBlade > Setup Mobile Prototype 메뉴로 재실행 가능)
- 데이터 골격: Assets/Scripts/Core (SwordStats, PartDefinition, SwordRecord/SaveData), UI/SafeAreaFitter

## 다음 할 일 (명세 03~07 순서)
1. 파츠 SO + 조립 시 SwordPreviewView.ReframeIfClipped() 호출 연결, 임시 검(SwordPreviewRig/Content 하위 Blade·Guard·Handle·Pommel) 교체
2. 칼날 2/가드 2/손잡이 2/장식 1 파츠 SO + 조립, 능력치 계산(순수 클래스)
3. 재단조·연마, 로컬 저장, 오프라인 훈련 정산, 시험장 표적

## 완료: 3D 미리보기
Scripts/Preview (OrbitState, PreviewMath, SwordPreviewView, PreviewInputHandler), Editor/PreviewSetup 메뉴, 레이어 SwordPreview, 플레이 모드 캡처로 렌더 확인.

## 완료: 첫 검 3D 모델 (분리·조립 방식)
- VARCO flow e319ee0d…: 완성본 이미지(x=540) → 파츠 체인(x=1500~2580, reference 연결) → Generate3D(PRIVATE, tri). 메시 생성한 것: BladeA/GuardA/HandleA/Ornament (나머지 BladeB·GuardB·HandleB는 이미지만/미생성, 보석 문제로 재생성 필요한 것 있음)
- Assets/Models/Sword/*.glb (glTFast 6.21.0 설치됨). 삼각형: 4332/2670/2732/1560. 모델은 최대 변 1.0으로 정규화돼 있어 스케일은 Editor/PreviewModels.cs의 Parts 표에서 조정
- 미리보기 임시 검을 실제 모델로 교체함 (메뉴: EndlessBlade > Use Sword Models In Preview)
- 크레딧 사용: 이미지 약 50점, 메시 200점/개

## 완료: 시안 UI 적용 + 검 기울기 고정
- 시안(UI/UI, 864x1536) → VARCO EditImage로 텍스트·중앙 검 제거 → Assets/UI/Sprites/ui_assembly_bg.png를 Background에 적용 (메뉴: EndlessBlade > Apply UI Mock Background). 미리보기 카메라 배경은 투명.
- 시안은 파츠 슬롯 4칸·버튼 2개·헤더가 이미지에 구워져 있음(아이콘 포함). 슬롯/버튼 위치에 실제 UI를 얹을 때 이 이미지를 기준으로 앵커를 잡는다.
- 검: 칼끝이 아래, 기울기 30~40도(OrbitState.Tilt=35) 고정. 드래그는 검 축 회전(Spin)만, 핀치/휠은 줌.
- 사양 메모: 메모리 prototype-goals-and-interaction (모바일+itch.io, 파츠 클릭→커서 따라옴→부착 위치 미리보기→클릭 부착)

## 다음 할 일 갱신
- 파츠 SO + 결합점 → 인벤토리 슬롯(클릭 시 인벤토리에서 빠짐) → 커서 따라오는 고스트 → 부착 위치 근접 시 미리보기 → 클릭 부착

## 완료: 파츠 부착 시스템 (프로토타입)
- Scripts/Parts: PartInventory(순수), SwordAssembly, PartPlacementController, PartInventoryView, PartVisuals / Scripts/UI/InventorySlotView
- 데이터: Assets/Data/Parts/*.asset (BladeA/GuardA/HandleA/Ornament, 소켓 위치·크기 포함), 아이콘은 모델을 투명 배경으로 렌더(Assets/UI/Sprites/icon_*.png), 고스트 재질 Assets/Materials/GhostPreview.mat
- 씬 구성 메뉴: EndlessBlade > Setup Part System (OpenScene이 에셋을 언로드하므로 씬을 연 뒤 에셋을 다시 로드해야 함 — 이전에 참조가 0이 되는 버그였음)
- 동작: 슬롯 누름 → 인벤토리에서 빠져 커서를 따라옴 → 소켓 반경(snapRadius 0.35) 안이면 그 자리에 반투명 미리보기 → 클릭 시 부착. 미리보기 밖 빈 곳을 누르거나 슬롯을 다시 누르면 인벤토리로 복귀. 같은 슬롯 파츠가 있으면 교체되어 인벤토리로 돌아감.
- 검증: 가상 마우스 이벤트(InputSystem.QueueStateEvent)로 가드 부착 확인. Game 뷰가 포커스되지 않으면 입력이 무시되므로 테스트 시 editorInputBehaviorInPlayMode 조정 필요.

## 갱신: 소켓/플러그 구조 + 에디터 툴
- 부착 방식 변경: 전역 숫자 대신 파츠별 데이터. PartDefinition.plug(자신이 끼워지는 점) / sockets(받는 자리: 위치·회전·반경·받을 파츠 종류) / scale. 배치 계산은 AttachMath.Place(플러그를 소켓에 정렬) — 런타임과 툴이 같이 씀. 같은 슬롯 교체 시 딸린 파츠(예: 가드를 빼면 장식)도 함께 인벤토리로 복귀.
- 에디터 전용 툴: EndlessBlade > Part Socket Editor (Assets/Editor/PartSocketEditorWindow.cs). PartDefinition 선택 → Scene 뷰에서 소켓(청록)/플러그(초록) 핸들 이동·회전·반경 조절, 테스트 파츠를 소켓에 끼워 보기. 앱 사용자 접근 불가, 빌드 제외.
- Setup Part System 메뉴는 이미 편집된 소켓/플러그 값을 덮어쓰지 않음(초기 기본값은 눈대중). 소켓 값은 이 툴로 모델에 맞게 다듬을 것.
- 인벤토리 슬롯: 부착되는 프리팹을 PartThumbnailRenderer가 투명 배경 RenderTexture로 렌더(기존 baked 아이콘은 VARCO EditImage로 배경에서 제거함, 50점).
- 확인 방법 팁: Game 뷰 캡처는 미리보기 갱신이 늦다. 미리보기 카메라의 targetTexture를 ReadPixels로 저장하면 정확함.
- 핸드오프 시 첫 Play에서 Start()가 완성된 검으로 프레임을 맞춘 뒤 칼날 외 파츠를 인벤토리로 보냄.

## 갱신: 파츠 집기 연출 + 커서
- 파츠를 집으면 반투명 고스트 하나만 커서를 따라다님(원본 텍스처 유지, 재질 복제). 소켓 반경 안에 들어가면 pullRate로 부드럽게 소켓 포즈로 끌려가고 색이 snapTint로 바뀜. 벗어나면 다시 커서로 복귀. (PartPlacementController, PartVisuals.MakeGhost)
- 커서: VARCO로 생성한 아이콘(초록 배경 키잉) → Assets/UI/Cursors/cursor_default.png, CursorController + 메뉴 EndlessBlade/Setup Cursor. 터치 기기에서는 표시 안 됨.
- 미검증: 위 고스트/끌림 동작은 컴파일·콘솔 에러 없음까지만 확인. 자동 마우스 시뮬레이션은 에디터 프레임이 진행되지 않아 실패. 실제 Game 창에서 확인 필요.

## 갱신 (최신)
- 고스트(반투명)/끌림 연출은 폐기: 집은 파츠는 불투명 원본 재질로 커서 x,y만 따라가며(깊이는 frontOffset 평면 고정, 그림자 끔), 소켓 근처면 부착 위치에 불투명 미리보기를 따로 표시. 3D 미리보기 밖(인벤토리 위)에서는 같은 파츠의 3D 썸네일이 커서에 붙어 다님.
- 검 방향은 시안 그대로(칼끝 아래-왼쪽, 손잡이 위-오른쪽). 인벤토리의 손잡이 썸네일만 좌우 반전해 같은 기울기로 맞춤(SwordPreviewView.mirrored 옵션은 기본 꺼짐).
- 썸네일: 원근 카메라 + 배경 빛 + 바닥 접지 그림자(공간감).
- 에디터: EndlessBlade > Blade Socket Editor (칼날 전용, 소켓에 붙을 파츠를 불투명으로 함께 표시).
- 검 공간: VARCO 150점 사용(2026-12-09). 방 배경(stage_room), 뒤 문양(rune_back), 바닥 문양(rune_floor)을 분리해 Background 아래 3개 레이어로 배치, 문양은 RunePulse로 은은히 깜빡임. 원본/가공 파일은 Assets/UI/Stage, 재가공은 메뉴 EndlessBlade > Setup Stage(색·투명도는 StageSetup.cs의 Key 호출 인자). 위 상단 바/하단 패널은 기존 시안 그대로.
- 동작(집기/이동/부착)은 자동 입력 시뮬레이션이 불가해 사용자 직접 확인 필요.

## 갱신 (무대 연출/광택)
- 부착 미리보기는 반투명(ghostMaterial+previewTint), 집은 모델은 불투명. 부착 반경 축소(가드/손잡이 0.12, 장식 0.1).
- 광택: PartDefinition.metallic/roughness(기본 0.35/0.28)를 MaterialPropertyBlock으로 덮어씀(glTF 재질 기본은 무광). 검이 어둡게 보이면 값 조정.
- 무대: 뒤 문양 알파 0.1, RuneShimmer 셰이더(중앙→바깥 물결), 실시간 FogLayer 2겹. 기획서.md 신규.
- 방 이미지 재생성 완료(기둥·안개 제거, 50점). 효과음: VARCO Sound로 clang/thud 생성 → Assets/Audio/Sfx, PartPlacementController.Placed → AttachSound가 무작위 재생(메뉴 Setup Sfx). VARCO 이미지 작업은 승인 불필요(메모리).

## 갱신 (그림자/광택/연출 강도)
- SwordShadow: 검의 화면 가로 범위를 따라 바닥 문양 높이에 UI 그림자(위에서 내려오는 빛 기준 바로 아래). 조명은 위에서 아래(65,0,0). 3D 미리보기가 투명 RT라 바닥에 실제 그림자가 맺히지 않아 UI로 대체.
- 광택 기본값 metallic 0.1 / roughness 0.65. 문양 물결 amp(뒤 0.75, 바닥 0.9)·안개 density(0.34/0.28)는 StageSetup.cs에서 조정 후 Setup Stage 재실행.

## 남은 문제
- 시안 배경(ui_assembly_bg.png)에 슬롯 3칸의 아이콘이 구워져 있어, 파츠를 집어도 배경 아이콘이 남고 우리 아이콘과 겹쳐 보임. VARCO EditImage로 슬롯 아이콘 제거(약 50점) 승인 대기 — 권한이 거부되어 실행하지 않음
- 부착 위치는 소켓 눈대중 값, 슬롯/버튼 외 UI(뒤로가기, 취소/부착 버튼) 동작 없음
- Blade/Guard/Handle B 및 파츠 능력치 계산 미구현

## 주의 (실수한 것)
- 단일 이미지 → 3D 메시는 깊이(두께)를 임의로 채운다: BladeA가 기둥형(0.11x0.11)으로 나옴 → PreviewModels.cs에서 Z 스케일 0.3으로 눌러 해결 (근본 해결은 아님; 칼날 B 등 새 칼날도 같은 처리 필요)
- 파츠 장식(보석)은 소켓 없이 임의 좌표에 두면 뜬다 → 결합점 데이터(PartDefinition.attachPointId)로 정렬 구현 필요
- Game 뷰 캡처(manage_camera screenshot)는 같은 프레임만 반복되어 회전 확인에 못 씀. 에디터에서 카메라를 직접 Render하는 편이 정확
- Linear 색 공간이라 UI 색이 캡처에서 더 밝은 회색으로 보임

## 미검증
- 드래그/핀치 실제 입력(MCP로 불가) → 에디터/기기에서 확인 필요
- 플레이 캡처에서 상·하단 영역이 Background(어두운 색)가 아닌 회색으로 보였음. 원인 미확인

## 미적용/주의
- Resolution Scaling Mode=Disabled, Native Aspect Ratio, Game 뷰 1080x1920/2400 프리셋은 API 불확실해 수동 설정 필요
- Android 빌드 프로파일 전환은 하지 않음
- 이 폴더는 git 저장소가 아님

## 갱신 (실행 설정/색 톤/보석)
- 안개·문양 연출이 "안 보인" 원인: PlayerSettings.runInBackground=false라 유니티 창이 포커스를 잃으면 게임이 멈춤(Time.frameCount 정지). RuntimeSettingsSetup([InitializeOnLoad])이 항상 true로 켬. 이후 포커스 없이도 ~175fps로 안개 이동 확인.
- PartDefinition.tint: 칼날 청회색 강철 / 가드 청동 / 손잡이 붉은 구리. 보석(Ornament)은 sparkle=true, roughness 0.08, GemGlint가 발광을 일렁이다 몇 초에 한 번 번쩍.

## 갱신 (줌 동기화/안개/조명)
- StageZoomSync: 검 줌(Orbit.Zoom)과 같은 비율로 뒤/바닥 문양을 검 중심 기준 확대·축소(RectTransform pivot을 검 중심으로 옮기고 localScale만 변경). 검-문양 거리 비율 유지, 확대 시 일부는 화면 밖.
- 안개: 바닥에 낮게(Fog_A 0.31~0.43, Fog_B 0.31~0.38, density 0.2/0.16).
- 조명: 정면에서 뒤 벽 방향(20,0,0)으로 변경. 바닥 접지 그림자는 별도 각도(SwordShadow.shadowPitch=65)로 유지.

## 갱신 (줌 클리핑/부드러운 줌/조명)
- 바닥 문양+검 그림자는 Background/Stage_Clip(RectMask2D, 인벤토리 위~상단 바 아래) 안에 있어 줌인 시 영역 밖은 잘림. 뒤 문양은 줌 동기화 제외(고정).
- 줌: OrbitState.ZoomTarget(휠/핀치가 바꿈) → Zoom이 SmoothStep(zoomSmoothing=10)으로 따라감. 휠 1노치=1.15배.
- 바닥 문양도 줌 동기화 제외(뒤/바닥 문양 모두 고정, StageZoomSync targets 비움). 안개 재조정: Fog_A 0.30~0.50 d0.34, Fog_B 0.30~0.44 d0.28.
- 조명: Euler(50,0,0) = 위에서 아래, 화면 속 뒤 벽 방향.
- 입력: 마우스 좌클릭=터치(포인터 이벤트 공용), 휠=핀치(2포인터). 실기기 터치는 미검증.

## 갱신 (3D 무대 전환, 2.5D)
- 프로젝트 성격: 무대(검 미리보기)=3D, 인벤토리/버튼=2D UI인 2.5D. 참고: UI/제안서.png (유리 전면 디오라마 상자: 바닥+뒤벽+양옆벽+천장, 랜턴 주황빛, 보랏빛 포인트, 바닥/벽 문양).
- 무대는 SwordPreviewRig/Stage(StageRig)에 실제 3D 지오메트리: Wall, Wall_L/R, Ceiling, Floor, Rune_Back/Rune_Floor(EndlessBlade/Stage/Glow 셰이더, 중심에서 퍼지는 물결), Fog0~2(EndlessBlade/Stage/Fog 스크롤 노이즈 판), Lantern 2 + Point Light, PurpleLight. 단위는 검 반경 R, StageRig가 검 중심/크기에 맞춤.
- 빌더: 메뉴 EndlessBlade/Setup Stage 3D (재실행 가능, 플레이 중 실행 금지). 텍스처는 SourceArt/UI의 stage_room_raw/rune_back_raw에서 잘라 Art/Stage3D에 저장.
- 카메라: 원근(fov 30, pitch 9, frameScale 1.05). 줌은 dolly(카메라 접근)라 시차 발생. 조명 Euler(30,0,0)로 정면→뒤 벽, 그림자는 실제 그림자(바닥+벽). URP 그림자 거리 14, 소프트 그림자 켬.
- 삭제됨: SwordShadow, StageZoomSync, FogLayer, RuneShimmer, StageSetup, ShadowSetup 및 관련 재질.
- 주의: Stage3DSetup에서 방향성 조명은 type==Directional로 명시해 찾는다(FindAnyObjectByType<Light>는 랜턴 점광을 집어 한쪽이 하얗게 번쩍이는 버그가 있었음).
- 알려진 한계: 벽/바닥 텍스처는 방 이미지에서 잘라 쓴 임시(이음새/해상도), 안개는 옅음. 터치 입력은 실기기 미검증.

## 갱신 (그림자/입력)
- SwordShadow: 정면 빛 → 뒤 벽 그림자. 미리보기와 같은 시점의 실루엣을 미리보기 영역에 아래·옆(offset)으로 밀어 벽 위에 깐다(opacity 0.55).
- 인벤토리 썸네일 기울기 partTilt=35, 검 기본 Tilt=OrbitState.DefaultTilt=35.
- 인벤토리에서 집어 미리보기 영역에 들어오는 순간 ResetView()(회전/줌 초기화).
- 입력: 마우스=클릭-클릭 + 드래그 앤 드롭(20px 이상 움직이고 떼면 놓기), 터치=0.4초 길게 눌러 집고 손가락 따라 이동, 떼면 부착(가능 위치) 또는 인벤토리 복귀. 터치는 실기기 미검증.
- 미해결 논의: 무대가 2D UI 이미지 합성이라 공간감 한계 → 3D 무대 전환 제안 중.

## 폴더 구조 (모바일 게임 현업 관례, 2026-12-09 개편)
```
Assets/
  _Project/                      프로젝트 자체 에셋 (맨 위 정렬, 서드파티와 분리)
    Art/
      Models/Sword/              GLB 파츠 모델
      Materials/  Shaders/
      UI/{Sprites, Stage, Cursors}   게임에 쓰는 UI 이미지
    Audio/Sfx/                   효과음(0.3~1초로 정리본)
    Data/Parts/                  PartDefinition 등 ScriptableObject
    Scenes/
    Scripts/
      Runtime/{Core,Parts,Preview,UI}   EndlessBlade.Runtime (asmdef)
      Editor/                    EndlessBlade.Editor (asmdef, 에디터 전용)
    Settings/                    입력 액션 등 프로젝트 설정
  Settings/                      URP 렌더 파이프라인 에셋(유니티 기본 위치)
SourceArt/                       Assets 밖: 생성 원본(raw 이미지, 원본 효과음). 빌드/임포트 대상 아님
```
- 이동은 .meta와 함께 옮겨 GUID를 보존했으므로 씬/에셋 참조는 그대로. 에디터 메뉴의 경로 상수도 새 경로로 수정함.
- Assembly Definition으로 런타임/에디터를 분리(증분 컴파일 단축, 에디터 코드가 빌드에 섞이지 않음).
- 남은 정리: Assets/Readme.asset, Assets/TutorialInfo(유니티 템플릿 잔여물), Assets/Screenshots(MCP 캡처 도구가 매번 만드는 폴더)는 삭제 권한 문제로 그대로 둠 → 직접 삭제 권장.

## 2.5D 무대 전환 (최신)
- 구조: 화면 고정 Canvas(Screen Space-Camera, Main Camera=Overlay 직교) 뒤에 실제 3D 방. StageCam(Base, 원근, 레이어 SwordPreview) + Main Camera 스택. RenderTexture 없음.
- StageRig가 매 프레임 카메라/방/문양/조명을 스테이지 영역(Center_Preview) 기준으로 배치. 렌즈 시프트는 (0, -by/Hc) — 반대 부호/2배는 틀렸음(화면 확인 완료).
- 줌 = 검 pivot이 카메라 쪽으로 이동(MinZoom=1, Max=4). 방/카메라는 고정.
- Setup: 메뉴 "EndlessBlade/Setup Stage 3D" (플레이 중 실행 금지). 배경 구멍 PNG(ui_assembly_bg_hole)는 Sprite Single로 임포트해야 함(안 하면 배경 null → 흰 화면).
- 주의: manage_camera 스크린샷은 카메라 스택을 못 잡음 → ScreenCapture.CaptureScreenshot 사용.
- 남은 일: VARCO로 벽돌 벽/바닥 타일 텍스처 새로 생성, 안개 가시성 상향, 입력(클릭/드래그/롱프레스/부착) 실사용 검증, 모바일 실기기 확인, PreviewSetup.cs(구 RT 방식) 정리, Assets/Readme.asset·TutorialInfo·Screenshots 삭제.
