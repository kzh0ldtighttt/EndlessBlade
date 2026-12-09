# HANDOFF

> 이전 누적 기록(폐기된 2D 무대·RenderTexture 방식 포함)은 git 첫 커밋(acdb900)의 HANDOFF.md에 있다. 작업 요약은 CHANGELOG.md.

## 현재 상태 (2026-12-09, v0.1.0)
- Unity 6000.4 / URP 17.4 / 세로 1080x1920 / Input System. 씬: Assets/_Project/Scenes/SampleScene.unity
- git: GitHub private **kzh0ldtighttt/EndlessBlade**. main = 초기 설정, **dev = 작업 브랜치**(작업은 dev에 커밋/푸시). GitHub 자격 증명은 kzh0ldtighttt 하나만 남김.

### 화면 구조 (2.5D)
- UI(상단 바/인벤토리/버튼) = MainCanvas(Screen Space-Camera, Main Camera = Overlay 직교). 3D 방은 UI 평면 뒤 실제 오브젝트.
- 카메라 스택: PreviewCamera(Base, 원근, 레이어 SwordPreview) + Main Camera(Overlay). RenderTexture 없음.
- StageRig(SwordPreviewRig/Stage)가 매 프레임 카메라·벽·바닥·천장을 스테이지 영역(Center_Preview) 기준으로 배치. 렌즈 시프트 (0, -by/Hc) — 화면으로 확인한 값.
- 장식(문양·횃불·조명·안개)과 **바닥 회전**은 처음 한 번만 기본 배치, 이후 Hierarchy에서 직접 수정 가능(StageRig.autoLayoutDecor=false). 기본값 복귀: StageRig 컴포넌트 메뉴 "장식 위치를 기본값으로 다시 배치".
- 안개 농도: Stage의 StageFogControl.density (0~2, 기본 0.45).
- 그림자: **일시 제거**(Directional Light shadows=None). 다시 켜려면 Soft.
- 배경: ui_assembly_bg_hole.png(스테이지 영역만 구멍) — Sprite(Single)로 임포트돼야 함.

### 검 조작 (Center_Preview의 SwordPreviewView / PreviewInputHandler)
- Pivot 위치는 코드가 매 프레임 정함(Transform 직접 수정 불가). 값은 SwordPreviewView 인스펙터:
  initialPosition (0,0,-2.7), zoomOutLimitZ -1.5, zoomInLimitZ -7, zoomSmoothing 10, resetSmoothing 5.
- 좌클릭/한 손가락 드래그 = 축 회전, 휠/핀치 = 부드러운 줌, 우클릭 드래그/두 손가락 이동 = 위치 이동(제한 없음).
- 더블 클릭/더블 탭 = 회전·이동·줌을 부드럽게 기본값으로(드래그가 섞인 누름은 클릭으로 안 침). RESET 버튼은 즉시 초기화(파츠도 인벤토리로).
- 기본 자세: 기울기 35°, 회전 -30°, 칼끝 아래. 인벤토리 썸네일도 같은 자세(OrbitState.DefaultTilt/DefaultSpin).

### 파츠 부착 (PartPlacementController)
- PC: 클릭-클릭 + 드래그 앤 드롭. 모바일: 0.4초 길게 눌러 집고 따라 이동, 떼면 부착/복귀.
- 집고 인벤토리를 벗어나면 **축 회전만** 부드럽게 복구(줌·이동 유지).
- 소켓/플러그는 Data/Parts/*.asset. BladeA HandleSocket y=-0.5(블레이드 끝) — 블레이드+핸들 직결 시 틈 없음.

## 다음 할 일
1. 실제 입력 검증(마우스·터치 실기기): 이동/더블 탭/드래그 후 오인식, 파츠 부착 전체 흐름
2. 가드가 있을 때 핸들 위치(가드 중앙에 닿음) 시각 확인
3. 벽/바닥 텍스처를 VARCO로 새로 생성(현재 방 이미지 크롭 임시본)
4. 그림자 재도입 여부 결정(바닥에 닿지 않게, 정면→뒷벽)
5. 정리: PreviewSetup.cs(구 RT 방식, 실행 금지) 삭제, Assets/Readme.asset·TutorialInfo·Screenshots 삭제(사용자)
6. 기획 남은 것: Blade/Guard/Handle B, 능력치 계산, 재단조·연마, 저장, 훈련 정산

## 주의 (실수했던 것)
- **Setup Stage 3D는 플레이 중 실행 금지**, 재실행하면 Stage를 새로 만들어 직접 배치한 장식이 사라진다.
- 렌즈 시프트 부호/크기를 추정으로 바꿨다가 여러 번 되돌림 → 값을 바꿀 땐 by/Hc 로그 + 캡처로 확인.
- manage_camera 스크린샷은 카메라 스택을 못 잡음 → ScreenCapture.CaptureScreenshot 사용(임시 에디터 메뉴, 끝나면 삭제).
- 임시 에디터 스크립트가 예외로 중단되면 씬에 인스턴스가 남는다(BladeA 복제본 사건) → try/finally로 정리.
- 씬에 직렬화된 값이 코드 기본값보다 우선 → 기본값을 바꿀 땐 SerializedObject로 씬 값도 갱신.
- 방향성 조명은 type==Directional로 찾기(FindAnyObjectByType<Light>는 랜턴을 잡음).
- 플레이 중 코드 수정은 적용 안 됨. MCP 리프레시 중 Unity가 잠시 끊기면(No Unity Editor instances) 기다렸다 재시도.
