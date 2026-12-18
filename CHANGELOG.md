# CHANGELOG

## 0.37.0 — 2026-12-18

### 추가
- 연마 진행도 아이콘(GrindProgressHud, InteractionHud 프리팹 SafeArea/GrindProgress): 연마 모드에서만 좌측 상단에 작은 칼날 실루엣 두 개(위 앞면 = 면 0, 아래 뒷면 = 면 1), GrindMap 칸별 0% 빨강 ~ 100% 초록, 숫돌에 닿는 면에 테두리. 실루엣 = BladeA 칸별 반폭(GrindGloss.Width).
- 관전 확대·이동: 좌클릭 드래그 위 = 확대(진입 크기 ~ 3배), 아래 = 축소, 확대 중 우클릭 드래그 = 화면 안 이동, 기본 크기면 가운데. 관전 중 드래그는 감상 대상에만(연마·크랭크는 Halt).
- 크랭크 회전음 Audio/Sfx/CrankLoop.wav(VARCO Sound → 2.68초 루프), 속도에 따라 음량·높이, 멈추면 정지(GrindSound 재사용, GrindLoop은 연마음 그대로).
- 2D 조수: 작업 시작마다 1회 50% 구경(AssistantWatch, 구경 자리 4곳), 안 볼 때 메롱(AssistantTease, Core/TeaseTimer, 발견 후 2~5초, 1.3배 도망), 빈손 E 볼 꼬집기(AssistantPinch, "[E] 상호 작용", HandReach·GloveFingers.Pinch, 손가락 이동 거리로 그림 3단계). 표정 Expr_tongue·Expr_pinch_0~2(VARCO 이미지 편집).

### 변경
- 재련 씬 조명 1.5배: Light 강도(Directional 0.9·AnvilKey 4.5)·LightFlicker 기준값(ForgeFire 7.5)·환경광 색. 같은 카메라 캡처 평균 밝기 42.98 → 52.42.
- 크랭크 손잡이 축을 숫돌 쪽으로 고정(손등 위·손목 플레이어 쪽, 한 바퀴 내내 같은 자세).
- 2페이즈 끝 원석 → 칼날: 칼날이 원석 안에서 펴지던 연출(BladeReveal) 삭제, 같은 실루엣 메시로 0.1초 교차만(OreFade 단순화).

### 삭제
- Core/BladeReveal, BladeRevealTests.

### 확인
- 코드 검토(별도 에이전트) 지적 2건 수정: 등을 보일 때 쳐다보고 있어도 메롱이 시작되던 것, 감상 종료 직후 누른 버튼이 연마로 넘어가던 것.
- 컴파일 오류 0, EditMode 53/53, 누락 참조 검사 기존 5건. 플레이: 시작 시 오류 없음, 조수 조준 = Assistant → Interact, 꼬집기 3단계 전환(최대 0.068m). 나머지 플레이 검증은 사용자.

## 0.36.0 — 2026-12-18

### 변경
- 연마대를 초안(UI/연마대.png)대로 재조립: 받침대 yaw 90, 숫돌을 상판 끝 홈(로컬 x 0.68)에 세우고 축 높이 0.66, 크랭크를 숫돌 축 바깥(x 0.96)에. 숫돌 두께 0.111→0.084·안쪽 축 제거, 받침대 끝에 베어링 블록(Tools/BlenderEdit/grind_station_fix.py, 열린 엣지 0, 같은 이름 덮어씀). Touch·Contact·BladeSpot·GrindStand 다시 맞춤.
- 연마대는 숫돌·크랭크가 오른쪽인 긴 면에서만 안내·E(WorkStation.side). 진입 = 왼손 집게로 담금질 칼날, 망치 없음, 오른손 빈손. 망치가 없으면 모루 진입도 차단.
- 집게(왼손)·망치(오른손)를 따로 집음(망치 = 기존 "[E] 집기"). 진열대 E 한 번이면 든 도구 모두 동시에 제자리. AimRules = HandState 플래그.
- 연마 3회/5회 → 0~100%: Core/GrindMap(앞·뒷면 × 64칸, 면적 가중, 닿은 면·숫돌 폭 띠만, 다 간 칸은 다른 칸을 안 올림), 최고 속도 0.5초당 1%p(속도 비례, 프레임 무관). 100% = Ground, 떠난 뒤 진열대에 놓아야 완료(그 전엔 놓아도 완료 아님, 중간에 떠났다 이어 감).
- 칸별 광택: GrindGloss가 칼날 UV에 거칠기·금속감 지도(metallicRoughnessTexture, MPB)를 그려 0% = 담금질 무광 ~ 100% = 옛 5회 광택. 감상 복제본도 같은 MPB. 휠 위 감상 중 연마 입력 정지.
- 연마 조작: 호버(4cm) ↔ 좌클릭 닿음, W/S 뒤집기는 안 닿을 때만. 크랭크 = 우클릭 누른 채 위아래(클릭 판정 없음), 묵직하게 시작해 속도가 붙을수록 잘 돎(CrankSpin heavy). 연마 중 집게는 칼날 뿌리를 문 채, 오른손은 크랭크 손잡이를 쥐고 돌며 두 손 모두 손등이 하늘(HandReach.KeepBackUp).

### 추가
- 연마음 Audio/Sfx/GrindLoop.wav(VARCO Sound 생성 → 4초 루프, Tools/SfxLoop/make_loop.py), 회전 중 실제로 닿을 때만, 속도에 따라 음량·높이(GrindSound).
- CLAUDE.md "분리된 모델 부품 조립" 규칙.

### 삭제
- Core/GrindStroke, ForgingSession 스트로크·광택 단계, HeatGlow 전체 광택(polishRate).

### 확인
- EditMode 49/49(GrindMap·연마율·완료 조건·묵직한 크랭크 테스트). 플레이: 도구 따로 집기·동시 내려놓기, 망치 없는 모루 차단. 나머지 플레이 검증은 사용자가 하기로 함(미확인).

## 0.35.0 — 2026-12-18

### 변경
- 2D 조수(BlacksmithAssistant): 매 프레임 카메라를 향해 돌던 판 삭제 → 걸음을 시작할 때만 걷는 방향에 맞춰 돌고 멈추면 그대로. 1cm 두께 흰 판(등신대): 앞면 그림·뒷면 뒷모습·사이에 흰 실루엣 층. 크기 1.3배(키 1.82m, 발 위치·구역·속도 그대로).
- 대각선 포함 8방향 이동(그림은 가장 가까운 앞·뒤·좌·우), 구역·NavMesh 검사 유지.

### 추가
- 걷기·대기를 각각 무작위 시간으로 반복(Core/WanderSchedule), 대기 = Idle/Front 2프레임(걷기 프레임과 발·키·머리 맞춤). 플레이어가 1.3m 안이면 걷던 중에도 멈춰 대기, 1.7m 밖이면 다시 걷기.
- 표정(AssistantFace): Expressions/Front 4종을 3~10초마다 무작위로, placement.json 위치를 대기 프레임별로 맞춰 정면 대기 때만 표시(이동과 따로 도는 타이머).
- Tools/CharacterFrames/walk_frames.py: 대기 프레임·흰 판 실루엣(Mask/) 생성, 표정 복사·위치 출력.

### 확인
- EditMode 42/42(대각선·판 방향·걷기/대기 시간·접근 거리 차이 테스트 추가).
- 플레이: 대각선 이동((0,0)→(-0.67,-0.67) 등), 판 회전은 걸음 시작 때만, 걷기·대기 번갈아, 1.09m에서 정지(near) → 2.5m에서 재개, 대기 중 표정 변경(angry→tired 등), 발 y 0.0002·두께 0.0100m. 옆 캡처 = 얇은 흰 띠, 뒤 캡처 = 뒷모습 + 흰 판 가장자리.

## 0.34.0 — 2026-12-18

### 추가
- 1차 단조 두 구간: 길이 가공 30~50타·형태 다듬기 10~20타 추첨(경계를 넘는 보너스는 남은 1타를 다음 구간으로). 형태 다듬기는 길이 고정에 폭·두께·윤곽만.
- 담금질 색: 냉각 진행도만큼 열색 → 회색 강철(거칠기 0.55·금속감 0.7), HeatGlow 한 곳에서 합성(MPB).
- 연마대 받침대·숫돌·크랭크 VARCO 분리 생성·반입(2,000/968/500 tri, 1K). GrindingStation(크랭크 흔들기·A/D·W/S·좌클릭 대기, 스트로크 3회 회수·5회 광택 — v0.36.0에서 0~100%로 교체). Core CrankSpin, Editor SceneShot, ForgeFlowProbe Hold·Pointer·Shake·StrikeAll, Tools/BlenderEdit/clip_stretch.py.

### 수정
- 마지막 타격 뒤 칼날이 다시 퍼지던 문제(폭 차 13mm → 3mm 이하), 교체 직전 청회색 수정.

### 확인
- PC 플레이: 경계 보너스, 길이 가공 끝 1.0005m, 담금질 색·내구도. EditMode 40/40.

## 0.33.0 — 2026-12-18

### 추가
- 가공 흐름 1차 모루 단조 → 2차 재가열·담금질 → 3차 연마: 마지막 타격에 칼날 형태·길이가 완성되고 원석이 칼날로 드러남(담금질에서 옮김). 모루에서 다시 집어 화로에서 끝까지 달군 뒤 기름통에 담그면 내구도 +1(한 번만), 이어서 연마대로. 담금질한 칼날은 진열대에 놓아 완료할 수도 있음.
- 임시 연마대(GrindStation, VARCO 생성 → 검수 → 4,000→2,000 tri·텍스처 1K → 배치, NavMesh 다시 구움). 담금질한 칼날을 들고 조준하면 "[E] 연마대 사용", 들어가면 칼날을 올림.
- 모루·연마대에 놓는 칼날은 칼끝이 플레이어 오른쪽(왼손·집게 = 뿌리), 어느 면에서 와도 같은 구도.
- Editor/ForgeFlowProbe.StrikeAll: 칠 수 있을 때마다 클릭해 형태 완성까지 치고 타격별 타수·길이를 기록.

### 변경
- 목표 타수 30~40(스크립트 기본값·씬 값).
- 모루 진입 자리 = 들어온 쪽 넓은 면의 상판 가운데 앞(WorkStation.top).
- 단조 곡선을 원래 단계 순서(납작 → 칼끝 → 칼끝 쪽부터 연장)로 되돌리고, 초반·후반 각각 타격마다 길이가 같은 만큼 늘게 함(v0.32.0의 단계와 따로 늘던 길이 삭제).

### 삭제
- 형태 완성 뒤 후속 가공 사이클(가열 → 담금질 → 모루 3타 × 3~5회).

### 확인
- PC 플레이: 모루 A·B면 진입 위치·정렬, 34타 길이 분포, 재가열·담금질(내구도 1), 연마대 올리기. EditMode 36/36.

## 0.32.0 — 2026-12-18

### 수정
- 단조: 칼날 형태로 바뀌는 구간에서 마지막 타격에 길이가 한꺼번에 늘던 문제(키 사이 smoothstep + 길쭉→칼날 구간이 진행도 끝 6%에 몰림). 길이는 타격마다 고르게(후반에 조금 빠르게) 늘고, 단면은 칼끝을 잡는 동안에도 조금씩 얇아짐. 보너스 타격(2타분)은 변형 시간을 2배로 펴서 한 번에 튀지 않음. 변형은 그대로 망치가 닿는 프레임에 시작.
- 집게로 광석을 들 때 왼손이 들리던 문제: 무는 점을 몸 기준 고정 높이(숙임 20°에서 멈춤)에 둬서 고개를 숙이면 왼손목이 오른손 반전 자세보다 0.136m 높고 0.333m 앞, 27.5° 틀어졌음. 이제 왼손을 오른손의 좌우 반전 자세에 맞춤. 긴 소재·칼날 운반은 그대로.

### 추가
- 모루 E 진입: 들어온 쪽 넓은 면 앞으로 짧게 옮겨 서며 좌우축을 모루 긴 축에 맞춤. 설 자리가 NavMesh 밖이거나 막히거나 손이 안 닿으면 진입하지 않음. 뿔·좁은 끝 쪽 제한은 그대로.
- Editor/ForgeFlowProbe: 플레이 중 가상 키보드·마우스 입력과 손·광석 프레임 기록(재사용 검증 도구).

### 확인
- 실제 입력(가상 E·클릭) 첫 사이클 30타: 일반 타격 길이 +16.6~37.5mm, 보너스 3회 +35·58·68mm, 모든 타격에서 망치면-타격점 0.0mm 프레임에 변형 시작, 최종 길이 1.0005m(칼날). 이어서 칼날 집기 → 재가열 → 담금질(냉각 1.0) 진행.
- 모루: A면 (0.865,-0.498)·B면 (-0.543,0.941)에서 비스듬히 진입 → 각각 설 자리로 이동, |좌우축·긴 축| 1.0000, NavMesh 위, 모루 콜라이더와 0.37m, 손 닿음. 뿔·좁은 끝은 E 없음, 설 자리가 NavMesh 밖이면 진입 취소.
- 왼손: 집게로 집은 뒤 오른손 반전 자세와 0mm·0.0°(숙임 66°), 2mm·0.9°(20°), 집게 턱-무는 점 0.00mm, 가열 정상. 칼날 운반 왼손목 좌우 0.355m 유지. EditMode 35/35.

## 0.31.0 — 2026-12-18

### 변경
- 재련 씬 바닥 타일 20개에 LOD 적용: 가까이는 저폴리 홈 메시(URP Lit), 멀리는 구운 평면 메시(베이스·노멀 1K). 전환은 0.5초 Cross Fade. 위치·회전·스케일, NavMesh는 그대로.
- 12-17 LOD 시험 에셋(프리팹·재질·메시·텍스처)을 git에서 GUID 그대로 `Scenes/RefinementScene/FloorLod/`로 복원. 전환 값은 12-18의 3m(screenRelativeHeight 0.5774).

### 확인
- 누락 참조 검사: 새 누락 0(기존 VFX 파티클 5개만). 콘솔 오류 0.
- 실측 전환 거리: Mobile 3.00m, PC 값(lodBias 2) 6.00m, 멀어질 때·가까워질 때 페이드 0.5초. 걷기 이동(PlayerRig.Move) 4.7m 정상, NavMesh 높이 0.000.
- 미확인: 실제 PC 품질 전환(WebGL 대상이라 에디터에서 lodBias만 대체), 실키 입력, WebGL·모바일 성능.

## 0.30.0 — 2026-12-16

### 추가
- 자유 타격: 칠 수 있는 상태면 화면 어디를 눌러도 한 번 친다. 소재를 누르면 그 표면 점, 다른 곳이면 소재 가운데.
- 1초 보너스: 표시가 새로 뜬 뒤 1초 안에 표시 근처를 누르면 남은 타격이 2회 줄어든다(후속 가공 사이클에도 적용). 맑은 금속음, 불꽃 3배, 왼손 집게의 짧은 떨림(약 0.3초).
- 대장간 구석의 2D 조수(임시): 네 방향 무작위 걷기와 걷기 프레임.

### 수정
- 모루에 둔 칼날을 집게로 다시 집을 때 집게가 몸 왼쪽으로 35도 틀어지며 왼손목이 꺾이던 문제. 집게 대신 칼날이 물린 점을 축으로 돌아 정렬된다.

### 확인
- 재집기(모루 앞·반대쪽): 운반 집게 방향 -35° → 15°, 양손 폭 0.709m, 문 뒤 턱-칼날·손-손잡이 간격 0mm.
- 입력 시각 0.4·0.8초 = 2회, 1초 초과·표시 밖 = 1회, 남은 1회에 보너스 = 사이클 완료 1회. 터치 방식의 빈 곳 타격.
- 조수: 네 방향·12프레임 모두 나옴, 중심에서 최대 0.695m(구역 0.7m). EditMode 32/32.

## 0.29.0 — 2026-12-16

### 변경
- 맨손 운반: 광석·긴 소재·칼날의 손목이 같은 자리(HandCarry.wristPosition). 쥐는 형태는 그대로.
- 집게 운반: 빈 집게·광석·칼날 모두 양 손목 폭 0.709m로 고정(이전 0.709 / 0.596 / 0.744m).
- 긴 소재·칼날을 들 때 넓은 면을 보이려고 90도 돌리던 동작(bladeCarryRoll) 제거. 눕힌 채 들고, 모루·담금질에 필요한 정렬은 그 작업 안에서만.
- 광석을 집을 때 집게가 왼쪽에서 다가가 광석이 집게 오른쪽(몸 안쪽)에 물림.
- 진열대·모루에 덩어리를 내려놓을 때 손안에서 돌지 않게 지금 향한 쪽 그대로 눕힘.
- 감상 모드: 원본은 손·집게에 그대로 두고 복제본(InspectCopy)이 서서히 나타났다 사라짐.
- 조명: 환경광 (0.13, 0.10, 0.17) → (0.26, 0.21, 0.32), Directional 0.35 → 0.6. 팔 길이 1.15 → 1.05m.

### 수정
- 맨손으로 광석을 들어 올릴 때 광석이 손 안에서 돌던 문제.

### 확인
- 같은 카메라 자세에서 광석·칼날 손목 위치 차이 1mm 미만(이전 최대 23cm), 들어 올리는 동안 광석 각도 변화 0. 화로·담금질·모루·터치 흐름 이어서 진행, 감상 반복 진입 후 복제본 0개·원본 이동 0. EditMode 28/28.

## 0.28.0 — 2026-12-16

### 변경
- 상호작용 거리: 작업 지점 중심 1.05m 대신 어깨에서 손이 실제로 갈 점까지의 거리로 판정(ArmReach, 팔 1.15m, 집게를 들면 +0.2m). 안내·E·작업 모드 클릭·터치 탭이 같은 판정을 씀. 터치에서 먼 곳을 탭하면 걸어가기만 하고 다시 탭해야 실행.
- 가열: [E] 화로 사용·화로 작업 모드·클릭 삽입을 없애고, 집게로 든 재료의 형상이 불 영역(FireZone)에 닿는 동안만 가열. 빼면 바로 식음. 열량 0.25를 넘으면 모루로, 후속 사이클은 끝까지 달구면 담금질로.
- 집게로 든 광석은 집은 순간의 월드 회전을 유지하고, 30cm 넘는 소재·칼날은 칼끝이 앞을 향함(불에 칼끝을 댈 수 있게).
- 모루는 넓은 옆면 쪽에 서야 사용 가능(모루 모델 로컬 방향 기준). 뿔·좁은 끝 쪽에서는 안내와 입력이 없음.

### 수정
- 기름통을 옮긴 뒤 옛 자리에서 막히고 새 통은 통과되던 문제: NavMesh를 다시 굽고 BarrelStand를 새 통 앞으로 옮김(콜라이더·수면·효과는 통과 함께 옮겨져 있었음). BenchStand·ForgeStand도 손이 닿는 자리로 조정.
- 터치에서 달구는 중에 시선이 모루로 돌아가 재료가 불에서 빠지던 문제(이번 변경 중 발견).

### 확인
- 플레이: 집게 집기 → 광석 집기 → 불 접촉 가열 → 모루 → 담금질 → 후속 타격 → 진열대에 놓기를 이어서 진행, 지점마다 먼 입력·가까운 입력 비교. 광석은 들어 올리는 동안 회전 변화 0, 물림점 틈 0.0mm. EditMode 25/25.

## 0.27.1 — 2026-12-16

### 수정
- 맨손으로 광석을 들 때 약지·새끼손가락으로만 쥐던 문제(0.27.0에서 망치용 HandReach.slide 72mm가 재료에도 적용됨). slide는 도구에만 적용하고, 광석은 중앙을 쥠.

### 추가
- HandCarry.oreGripShift: 광석을 쥐는 위치 조절(0 = 중앙, + = 손이 엄지 쪽, 플레이 중 바로 반영).

## 0.27.0 — 2026-12-16

### 변경
- 왼손 집게 파지: 오른손 망치와 좌우 대칭(손등이 몸 바깥쪽). 쥐는 회전을 도구 기준으로 고정해 쥔 뒤 손이 손잡이 위에서 돌거나 뒤집히지 않음. 완성 칼날 운반도 손등이 위(bladeCarryRoll 90 → -90).
- 오른손 망치: 드는 동안에만 손안에서 세워지고 든 뒤 고정. 손잡이 축을 실제 자루 중심에 맞춤.
- 손가락: 고정 각도 대신 손잡이에 닿을 때까지 마디 순서대로 굽힘(FingerChain, HandleRods). 엄지는 뿌리가 바깥에서 돌아 맞선 뒤 가운데·끝 마디가 차례로 굽음.
- 집게 개폐: 모든 경로를 0~9°(손잡이 간격 24~44mm)로 제한하고 손가락이 간격을 따라 벌어지고 오므려짐. 손잡이 대가 휘고(TongsReins) 두께마다 무는 위치가 달라져 광석 70mm~칼날 6.5mm를 모두 묾.

### 수정
- 장갑 리깅: 엄지에 잘못 묶인 손바닥 가장자리를 손목 뼈로 옮기고 소매 뼈(cuff)를 추가해 재출력(GloveL/R.glb). 엄지 쪽 살이 일그러지고 팔이 위에서 내려오는 듯 보이던 원인.

### 추가
- Editor/GripProbe: 쥐는 과정을 네 방향 연속 사진과 관통 깊이(mm)로 기록하는 검증 도구.

### 확인
- 플레이(0.15~0.5배속): 집기·가열·모루·타격·담금질·칼날 운반·진열대에 놓기·도구 놓기에서 손잡이 이탈 없음. 남은 겹침: 왼손 엄지 최대 5mm, 오른손 손가락 1mm(드는 도중 최대 5mm), 엄지 뿌리와 손바닥이 접히는 곳 약 9mm. EditMode 24/24, 콘솔 오류 0.

## 0.26.0 — 2026-12-16 (플레이 검증 미완)

### 추가
- 화로·모루 작업 모드에서 화면 확대(WorkFraming, 화각 60 → 45), 종료하면 시선·화각 복원.
- 든 채 진열대를 조준하면 [E] 진열대에 놓기(재료 먼저, 다음에 도구를 원래 자리에). 3회 이상 마친 칼날을 놓으면 완료.
- 감상 중 우측 하단에 [휠 클릭] 감상 종료.

### 변경
- 작업 모드 진입·종료 때 자동으로 걷지 않음. 종료하면 재료는 모루·화로에 남고 도구는 계속 듦. 작업 지점에서 1.05m 밖이면 안내와 E가 없음.
- 도구 작업대는 진열대로 취급: 사용 안내와 작업 모드 진입 제거, 물건을 직접 조준해 집는 것은 그대로.
- 손 자세: PC 빈손은 씬의 장갑 배치를 따름, 도구를 쥘 때 전용 손가락 자세(GloveFingers.GripTool), 광석은 폭과 두께를 감싸 쥠. 집게는 손잡이를 손 안에 두고 리벳 앞쪽만 벌어짐(TongsJaw).
- 화로 판정 상자를 줄이고 눈 위치에서 광선을 쏨(화로 옆에서 클릭이 빗나가던 문제, 재확인 전).

### 제거
- 합의하지 않은 "~를 터치하세요" 안내(ForgingHud, PH_ForgingHud 프리팹).

### 확인
- 플레이 확인: 진열대 몸체 무반응, 도구·광석 집기 안내, 화로 제자리 진입·종료, 모루 제자리 진입·종료(가열 전 재료). 이후 바뀐 손·집게 자세와 나머지 항목, EditMode 테스트는 미확인(HANDOFF "다음 할 일" 0번).

## 0.25.0 — 2026-12-16

### 추가
- 재련 씬 PC 조작: WASD(몸 좌우 방향 기준, NavMesh 가장자리를 따라 미끄러짐)·마우스 시점·화면 중앙 조준점. PC에서는 기존 탭 자동 이동이 꺼지고, 모바일 기기에서는 기존 터치 흐름이 그대로 동작(DesktopControls.scheme).
- 작업 모드(WorkMode): 작업대를 바라보고 E → 기존 자동 이동 → 시점 고정, 마우스로 작업. E로 종료하면 도구는 작업대 원래 자리, 재료는 모루·화로 또는 작업대에 두고 진행 상태 유지. 다시 들어가면 이어서 작업.
- 집기: 식은 광석·칼날은 손(HandCarry), 뜨거운 것은 집게로만. 빈손으로 뜨거운 재료를 조준하면 안내도 동작도 없음(뒤의 작업대로 넘어가지 않음). 규칙 = Core/AimRules.
- 감상(InspectView): 들고 있는 재료를 휠로 회전(긴 축 하나), 배경 흐림, 휠 클릭으로 종료하며 위치·각도 복원. 빈손·빈 집게·도구는 제외.
- Esc 일시 정지를 타이틀에도 적용. 작업·감상 중에도 동작하고 풀면 직전 모드·각도 그대로.
- CLAUDE.md: 사용자에게 보이는 문구는 합의된 것만 추가하는 지침.

### 변경
- ForgingController의 동작 코루틴을 ForgingMotions로 분리(터치 흐름 동작은 같음). ForgingSession.Lift 추가(모루·화로에서 집어 가도 타격 수·사이클 유지).
- BenchBladeSpot을 작업대 안쪽으로 약 0.2m 옮김(집게와 칼날이 겹치던 문제).

## 0.24.0 — 2026-12-15

### 추가
- 후속 가공 사이클: 형태 완성 뒤 화로 가열 → 기름 담금질 → 모루 복귀 3타 = 1회(마지막 타격 동작이 끝날 때 집계). 첫 담금질에서 끝나지 않고, 3회부터 작업대 탭으로 완료(칼날을 작업대 BenchBladeSpot에 내려놓음), 5회면 완료만. 형태는 그대로(타격해도 변형 없음). 안내 "(n/5)". 테스트 9/9.
- Editor/ForgingClearanceProbe: 플레이 중 원석·칼날 꼭짓점이 장애물 메시 안에 들어간 구간을 기록(재사용).
- 담금질 소리 교체(VARCO Sound 5개 중 1개: 날카로운 시작 + 기포음 꼬리, 앞 무음 60ms 제거, 망치 소리 수준으로 음량).

### 변경
- 칼날 운반: 몸(수평) 기준으로 몸 앞을 가로질러 날이 위를 향하게 → 모루·기름통 관통 0(이전: 고개를 숙이면 칼날이 통·모루를 찌름). 담금질은 통 입구 위 정렬 → 수직 담금/수직 인출, 화로는 입구 앞 정렬 → 곧게 삽입·인출(칼끝만 원석과 같은 깊이).
- 집게: 두께 + 1cm만 벌림(28° → 10.9°), 턱 간격 실측 보정(closedHalfGap 0.0188, gripRadius 0.138, 0° 아래로 다묾) → 원석 물림 틈 18mm → 0.5mm. 칼날 방향에 맞춰 턱이 돎. 양손 운반 간격 확대.
- 원석: 밝은 적갈색(oreTint HDR 1.7/1.35/1.1)·광택(oreRoughness 0.55).

## 0.23.0 — 2026-12-15

### 추가
- 기름 담금질: 마지막 타격 뒤 바로 식지 않고 '담금질 대기'(열 유지, 안내 "기름통을 터치해 담금질하세요"). CoalBarrel을 다른 작업 지점처럼 탭하면 모루에서 칼날을 들어 BarrelStand로 가서, 집게로 통 위로 옮겨 칼끝부터 15° 기울여 담금(QuenchBarrel, PoseTween 재사용). 칼끝이 기름 수면(별도 오브젝트 OilSurface)에 닿는 순간 잔물결(OilRipple)·연기(QuenchSmoke)·치익 소리(quench_sizzle.wav, VARCO Sound) 1회, 그때부터 3초 동안 발광·원석 외형이 줄어듦. 다 식은 칼날을 꺼내 든 뒤에만 완료(Done). 담금질 중 입력은 Busy로 막힘, 시간은 scaled time.
- ForgingSession: 단계 ToQuench·Quenching, ForgeTarget.Quench, BeginQuench(), IsQuenched. 테스트 LastHit_WaitsHotForQuench_ThenCoolsInOilAndCompletesOnlyAfterLiftOut(8/8 통과).
- 광석 모델 Ore.glb: 광석 프롬프트 이미지 2번으로 VARCO 3D 생성(3,000 tri) → 1,500 tri, 텍스처 1K, 길이 0.19m, 바닥 가운데 피벗(열린 엣지 0). PH_OreModel의 메시·재질을 교체(피벗·집게 자리·타격·가열 연결 유지). 원석은 자기 텍스처로 시작해 타격마다 칼날 텍스처로 섞임(OreSurfaceBlend가 칼날 텍스처를 원석 UV로 구움).

### 변경
- 손 자세: 쥘 때 손목이 같은 쪽 팔꿈치(카메라 수평 방향 기준)를 향하도록 매 프레임 손잡이 축 둘레 회전을 맞춤(손목이 안에서 밖으로 꺾이지 않고 주먹이 세로). backHint·gripRoll 제거, HandReach.elbow 추가.
- 손가락: 다가갈 때 네 손가락 벌림을 줄이고 살짝 굽힘(GloveFingers.Ready), 쥘 때 엄지를 손가락 쪽으로 50° 돌려 손잡이를 감쌈.
- 완료 때 집게를 놓던 동작 제거(집게는 칼날을 계속 듦).

### 확인
- 일찍 끝나는 문제: 코드상 중복 집계 경로 없음(RegisterHit이 대기 동작을 비우고, 동작 중 입력은 Busy로 막힘). 목표 타수는 실행마다 10~30 중 무작위 → 보고된 실행은 10(최솟값)이 뽑힘. 실측: 목표 10에서 탭 12회 → 10타 → 담금질 대기, 목표 26에서도 마지막 타격에 정확히 26/26. 한 번 탭이 타수 2를 올린 적은 없음.

## 0.22.0 — 2026-12-15

### 추가
- 집게 VARCO 교체: 단조 집게 구조(같은 팔 2개를 길이 축으로 180° 돌려 리벳으로 고정)대로 팔 1개(TongsArm.glb)와 리벳(TongsRivet.glb)을 따로 생성해 조립. Forging/Tongs/TongsModel = ArmA(0,180,0) + ArmB(Z180 후 Y180) + Rivet, 원점 = 리벳 축(집게 회전 중심)이라 ArmA·ArmB를 로컬 Y로 반대로 돌리면 벌어지고 오므라듦(개폐 코드는 아직 없음). PH_TongsModel은 비활성으로 남김(롤백용).
- 팔: 회전판 둘레 원(반지름 3.75cm) 안 아래 절반을 잘라 반턱(50%) 처리. 손잡이는 -x, 입은 +x로 구간별로 비켜 두 팔이 겹치지 않음(0~15° 열림 관통 0, 맞닿는 반턱 면 제외). 2,204 tri, 길이 0.50m, 텍스처 1K×2.
- 리벳: VARCO 윗머리가 찢어져 깨끗한 아랫머리를 뒤집어 양쪽 머리로 쓰고, 몸통을 두 판 두께(3.65cm)·구멍 지름에 맞춤. 942 tri, 텍스처 1K×2.
- 작업대 위 쉬는 자세에서 두께 차이로 1.3cm 파묻혀 Tongs를 그만큼 올림.
- 집게 개폐(TongsJaw): 집기 전 벌림(28°) → 닿으면 원석 두께에 맞춰 오므림 → 두드려 얇아지면 다시 맞춤 → 놓으면 벌림. 운반 중엔 집게를 90° 세움.
- 타격 표식(StrikeGuide, PH_StrikeMarker): 다음 타격 위치를 원석 표면에 표시, 표식 근처(7cm)를 눌렀을 때만 타격, 망치는 표식 위치에 닿음.
- 장갑 GloveL.glb·GloveR.glb: 펼친 손 VARCO 5,000 tri → 2,500 tri, 텍스처 1K×2, 피벗 손목, 오른손 = 왼손 대칭. 손목+손가락 15마디 뼈 리깅(Tools/BlenderEdit/rig_glove.py). Forging/Hands에 배치: 빈손은 화면 아래 좌우(HandReach), 집을 때 편 손으로 뻗어 손잡이에 닿으면 뿌리 마디부터 감싸 쥠(GloveFingers). PH_HandL/R은 손 기준점으로 유지(주먹 모델만 비활성).
- 작업대 위 집게를 왼쪽·망치를 오른쪽으로 맞바꾸고 손잡이를 플레이어 쪽으로(양손 교차 없음, 최소 간격 6cm). 완료 후 작업대를 탭하면 망치를 원래 자리에 내려놓음(집게는 계속 듦).

### 변경
- 단조 순서를 칼끝 먼저로(실제 칼 단조 참고: 끝 → 몸통): 초반은 덩어리를 유지하며 두께만 줄이고, 중반은 길이 그대로 끝 30%를 창끝처럼 좁히고, 후반은 칼끝 쪽부터 몸통이 늘어나 마지막 타격에 완성 단면(Core/OreShapes ForgeTiming). 타격 위치도 단계별로(중반 끝 → 후반 앞쪽에서 뿌리 쪽).
- 변형을 망치 접촉 순간에 맞춤: 0.25초 smoothstep(맞은 뒤에도 계속 늘어나 보임) → 접촉 프레임에 시작하는 0.06초 ease-out, 다음 타격까지 형태 유지.

## 0.21.1 — 2026-12-15

### 수정
- CoalBarrel 안쪽 재제작: 0.21.0 교체본은 안쪽 벽에 VARCO 이음매(텍스처 찢어짐)와 바닥 틈 2줄이 남아 있었음. 블렌더에서 VARCO 안쪽 벽·바닥 면(1,216개)을 지우고 원통 안쪽 벽(32분할)·평평한 바닥을 새로 만들어 별도 재질 barrel_inner(VARCO로 만든 이음매 없는 판자 텍스처 1K, 원통 UV)를 입힘. 테두리 안쪽 면도 같은 재질로 교체. 1,964 tri, 열린 경계 엣지 0, 안쪽 관통 광선 0/14,400. 씬 MeshRenderer 재질 2개(material_0, barrel_inner).
- CoalBarrel 안쪽 판자 홈을 바깥 판자 홈(20개, 바깥 색 텍스처에서 측정)과 같은 각도에 맞춤: 안쪽 벽 꼭짓점을 홈 각도에 두고 판자 1장 = 텍스처 판자 1장으로 UV 지정. 완성 GLB 재측정 결과 20/20 일치, 차이 대부분 0.5° 이하(최대 2.5°).
- RefinementScene에서 석탄 통용 CoalFlames(불꽃·소리)와 CoalGlow(주황 조명) 삭제.

## 0.21.0 — 2026-12-15

### 추가
- 마지막 타격 후 최종 냉각 동안 원석이 서서히 투명해지며 칼날로 전환(ForgingSession.FinalCoolProgress → OreView.SetFade, OreFade). 칼날은 원석 안쪽에서 시작해 제 모양으로 펴짐(Core/BladeReveal) → 튀어나옴·z-fighting 없음. 일시 정지하면 멈추고 재개하면 이어짐.
- Tools/ModelInspect/inspect_glb.py: GLB 검수(오브젝트 수·삼각형·크기·열린 경계 엣지·속 빈 형태·이미지 해상도·6방향 밝은 배경 렌더, 높이 맞춤 + 바닥 가운데 피벗 내보내기).
- CLAUDE.md: 검증 원칙 교체, VARCO 3D 반입 절차(텍스처 전부 1K 이하, 폴리곤 1/2) 추가.

### 변경
- HeatGlow 가열색: 강철 열색 차트(Wikipedia "Red heat" — Chapman, *Workshop Technology* 1972)를 따라 검붉음 → 체리 → 주황 → 선명한 노랑 Gradient, 발광은 열에 비례(흰색으로 날아가지 않음).
- CoalBarrel.glb를 속이 빈 열린 통으로 교체(GUID·메시 fileID 유지): VARCO 재생성(4,000 tri) → 바닥 관통 틈 2줄을 아래 판으로 막음 → 2,000 tri → 텍스처 1K+1K(노멀 2K→1K) → 바닥 폭 0.752m에 맞춤(높이 0.877m, 피벗 바닥 가운데).

### 수정
- 칼날 재질(BladeA.glb)의 _EMISSIVE 키워드가 꺼져 가열 발광이 보이지 않던 문제: 키워드를 켠 OreHeat(불투명)·OreFade(투명) 머티리얼을 OreView에 연결.

### 알려진 문제
- 칼끝 쪽 원석 최종 형태가 접혀 있어 칼날 정점 약 170개가 최대 3.5mm 원석 밖에서 시작. BladeReveal 계산이 Awake에서 약 250ms(에디터 측정, 모바일 미측정).
- WebGL에서 가열색·전환 미확인(빌드 생략).

## 0.20.1 — 2026-12-15

### 수정
- 일시 정지 중 씬 전환 차단: SceneTransition 추가. 정지 중에는 타이틀 시작·Ok 전환이 시작되지 않고, 전환 중(효과음·밀려나기·페이드 포함, 다음 씬이 다 밝아질 때까지)에는 Esc·버튼으로 정지되지 않음.
- PartThumbnailRenderer: 프리팹·렌더러가 없는 파츠에서 예외 대신 빈 칸 표시, 실패도 캐시해 재렌더 없음, 임시 리그는 항상 제거. 썸네일 없는 파츠를 집으면 커서 썸네일을 숨김.

### 변경
- Assets/Screenshots·Assets/_Recovery를 Archive/Screenshots·Archive/Recovery로 이동(.meta 포함, 참조 없음 확인).
- 에디터 메뉴 EndlessBlade/누락 참조 검사(MissingReferenceAudit) 추가.

## 0.20.0 — 2026-12-15

### 추가
- 공통 일시 정지(CustomizeScene·RefinementScene, 타이틀 제외): Esc 또는 오른쪽 위 버튼으로 정지, 새 키·클릭·터치로 재개. 정지 중 25% 검정 오버레이 + pause 글자. 정지·재개 입력은 게임 조작으로 이어지지 않음.
- Tools/GlbTextures(GLB 내장 텍스처 조회·축소·비교), Tools/BuildSize(빌드 용량 측정).
- CLAUDE.md에 검증 도구 사용 규칙(필수) 추가.

### 변경
- Forge·Workbench·Anvil(2장)·Chain·DrapedCloth·FloorTile·HandleA.glb의 2048 텍스처를 1024로 축소(1K 이미지·메시·UV·머티리얼·.meta 유지). WebGL 용량 비교는 생략.

## 0.19.4 — 2026-12-14

### 추가
- Unity 재련 Web 테스트 메뉴에 성공 시 자동 배포를 연결했다. 모바일 테스트용 임시 터널은 최신 빌드만 제공한다.

## 0.19.3 — 2026-12-14

### 변경
- RefinementScene 화로를 장작·화로 분리 모델로 교체: Forge.glb(장작·불꽃 없이 숯 바닥만, 뒷면 불 아치 복제 해결, GUID 유지) + 새 Firewood.glb(Forge 자식, 숯 바닥 뒤편). VARCO Refinement 플로우에서 기존 화로 이미지를 편집해 분리한 뒤 3D 생성.

## 0.19.2 — 2026-12-14

### 수정
- 재련 씬 카메라에서 VFX에 필요한 깊이·배경 텍스처를 요청해 WebGL에서 타격 불똥이 보이도록 수정했다.

## 0.19.1 — 2026-12-14

### 수정
- WebGL에서 PC 품질을 제외해 추가 조명 그림자 샘플러 오류로 재련 씬이 검게 보이는 문제를 해결했다.

## 0.19.0 — 2026-12-14

### 추가
- Web 테스트 빌드: 메뉴 EndlessBlade/Web 테스트 빌드 (재련 씬). RefinementScene만 Builds/WebTest/<빌드 ID>/에 빌드(씬 목록·Android 설정 그대로, 끝나면 원래 플랫폼 복귀).
- Tools/WebDeploy: deploy.mjs(리비전 경로 업로드 → 파일·압축 헤더 검증 → /test/ 원자 전환, 실패 시 이전 빌드 유지, 같은 리비전 덮어쓰기 거부, 빌드 ID 표시), serve.mjs(로컬 호스트: br 헤더, /test/ no-cache, /builds/ immutable), selftest.mjs.

### 알려진 문제
- Web 빌드에서 재련 씬 화면이 거의 검게 나옴(원인 조사 전).

## 0.18.2 — 2026-12-14

### 수정
- 원석 메시의 기존 4단계 변형 복원. 타격 진행도에 따라 원석 표면에서 칼날 텍스처로 보간.
- 처음 가열과 재가열에서 화로 입구에서 0.35m 더 삽입하고, 꺼낼 때 입구를 거쳐 이동.
- 모루에서 들어 올린 뒤 회전하고, 복귀할 때 상판 위에 정렬한 뒤 수직으로 내려놓음.

## 0.18.1 — 2026-12-14

### 수정
- 작업 지점 이동과 카메라 회전을 같은 진행도로 전환하고, 집기·가열 후 꺼내기 연출이 끝난 뒤 다음 시점을 적용.
- 가열 1.5초 → 3초, 작업 중 완전 냉각 60초 → 30초. 최종 형태 완성부터 냉각 3초.
- 같은 칼날 메시로 윤곽을 보간하고 타격 진행도에 따라 표면을 정돈. 대장간 주 조명에 소프트 그림자 적용.

## 0.18.0 — 2026-12-14

### 추가
- RefinementScene 원석 가열·타격(타이틀에서 넘어오면 가장 먼저 시작): 집게 터치 → 작업대 원석 터치(집게가 집음) → 화로 터치(넣어 1.5초 달군 뒤 꺼냄) → 모루 터치(상판 지정 지점에 올림) → 망치 터치(작업대 망치가 대기 자세로) → 원석 터치마다 내려침. 닿는 순간 clang_1/2 중 하나와 타격 1회 집계, 동작 중 입력은 버림
- 목표 타격 10~30회(양 끝 포함, 시작 때 한 번), 누적/목표 비율로 원석 → 납작 → 길쭉 → 칼날 형태로 타격마다 부드럽게 변형(바닥면은 모루 상판에 붙음). 마지막 형태는 BladeA 메쉬의 길이별 폭·두께를 재서 만들어 완성 칼날로 바꿀 때 윤곽 차이 2mm 이내
- 냉각: 가열 끝난 순간부터 선형(완전 냉각 60초, 타격 하한 25% → 약 45초 뒤 재가열 필요). 식으면 타격 막히고 "화로를 터치해 다시 달구세요". 재가열은 열·색만 회복(형태·목표·누적 유지)
- 화면 위 안내 + "타격 n / 목표"(PH_ForgingHud 프리팹, Noto Sans KR 폰트 추가 — OFL)
- 집게·원석은 임시 도형(PH_TongsModel, PH_OreModel). 이동 피벗·터치 콜라이더·집는 점/놓는 지점이 시각 모델과 분리돼 모델만 교체 가능
- 플레이 중 SwordSpot 검 숨김(에디터 값 조정용 배치, 조립 코드·Customize 진입 경로는 그대로)
- ForgingSession·OreShapes EditMode 테스트 6개


## 0.17.3 — 2026-12-14

### 수정
- RefinementScene 화로·석탄 조명(LightFlicker)이 너무 빠르게 깜빡이던 문제: 흔들림 속도를 1/4로 낮춤. 인스펙터에서 **밝기(가장 밝을 때)·가장 어두울 때 배율·주기(초)**를 조절 가능, 플레이 중 바꿔도 바로 반영(주기를 바꿔도 밝기가 튀지 않음). 기존 speed 값은 period로 바뀜(ForgeFire 밝기 5, CoalGlow 1.5, 주기 0.67초)
- RefinementScene 효과음(화로·석탄 불 소리) 볼륨을 Environment/Fx의 SfxVolume 슬라이더(0~1) 하나로 조절 가능. 각 AudioSource Volume에 곱해 소리끼리 비율 유지, 플레이 중 바로 반영(SfxVolume, Scripts/Runtime/RefinementScene/Fx)

## 0.17.2 — 2026-12-14

### 변경
- RefinementScene 모루 교체: 뿔·좁은 허리·넓은 받침이 있는 대장간 모루(VARCO, 기존 소품과 같은 화풍·색감, 받침 블록 포함). 뿔이 화면 왼쪽으로 보이게 회전 Y 150, 검은 칼날이 상판에 닿고 가드·손잡이는 모루 밖으로 나가게 배치
- 타이틀에서 누르면 RefinementScene으로 바로 넘어감(임시). 커스터마이즈를 거치지 않으므로 기본 파츠(BladeA·GuardA·HandleA) 검이 놓임

### 수정
- 재련 씬에서 검(Sword)을 옮긴 값이 플레이에서 무시되던 문제: 길이·손잡이 보정을 자식 Parts에만 하도록 LoadoutSword 변경. 검 메쉬를 클릭하면 파츠 대신 Sword가 선택됨([SelectionBase])
- 씬에 저장된 검 미리보기가 실제 조립 결과와 달라 플레이에서 검이 모루에 박히던 문제(미리보기를 같은 코드로 다시 조립)

## 0.17.1 — 2026-12-14

### 수정
- RefinementScene 아치 벽(ArchWall_0~2) 모델 교체: 아치 안에 구멍이 뚫려 뒤가 비치던 모델을 VARCO에서 새로 만든 구멍 없는 모델로 바꿈(같은 파일 이름이라 GUID 유지). 새 모델은 앞면 방향이 달라 회전 Y 180 → 90, 높이는 2.67m → 3.42m로 조금 높아짐

## 0.17.0 — 2026-12-11

### 추가
- RefinementScene 불·빛 효과: 화로 불꽃·불티, 석탄 통 불꽃 이펙트, 화로·석탄 조명이 불빛처럼 흔들림(LightFlicker, Scripts/Runtime/RefinementScene/Fx). Bloom·Vignette 볼륨(카메라 후처리는 아직 꺼 둠)
- 이상 있던 소품 4개(아치 벽 구멍·화로·석탄 통·작업대) VARCO 재생성 시작 — 모델 교체는 다음 작업

### 알려진 문제
- 화로 불꽃 파티클이 화면에서 안 보임, 불 이펙트 추가 후 캡처 화면이 오돌토돌하게 보임(원인 미확인)

## 0.16.0 — 2026-12-11

### 추가
- RefinementScene: 가공.png 구상도처럼 대장간 모루 위에 조립한 검을 눕혀 보여 줌(칼끝 왼쪽 아래·손잡이 오른쪽 위, 검 면이 위). 소품 11개(모루·화로·작업대·망치·석탄 통·깃발·늘어진 천·아치 벽·기둥·바닥 타일·사슬)를 VARCO 3D로 만들어 Art/Models/Refinement에 넣고 배치, 화로·석탄 불빛 조명
- 커스터마이즈에서 Ok를 누르면(UI 밀려나는 연출은 그대로) RefinementScene으로 넘어옴

### 변경
- TestScene → RefinementScene 이름 변경(빌드 목록 3번째, GUID 유지), 스크립트 폴더 Runtime/TestScene → Runtime/RefinementScene, HeldSword → LoadoutSword

### 삭제
- 검 휘두르기·찌르기(SwordSwing·SwordRestPose·SwingMath)

## 0.15.0 — 2026-12-11

### 추가
- 커스터마이즈 Ok 버튼: 하단 보라 버튼에 "Ok" 글자. 칼날·가드·손잡이가 모두 붙어야 눌림(그 전엔 글자가 흐림). OkButton(Scripts/Runtime/CustomizeScene/UI)
- Ok를 누르면 조작이 잠기고, 바닥이 검에서 풀려 아래로 내려가며, 상단 UI는 위로·인벤토리 등 하단 UI는 아래로 밀려나 사라진 뒤 페이드로 TestScene 전환. CustomizeExit·SlideAway(Scripts/Runtime/CustomizeScene/Exit, 거리·시간 인스펙터), SwordPreviewView.FloorFollows
- TestScene(빌드 목록 3번째): 커스터마이즈에서 조립한 검(보석 포함)을 같은 소켓에 다시 조립해 1인칭으로 쥠. 스와이프 = 칼날 2/3 지점이 손가락 경로를 지나며 움직임 방향으로 휘두름, 탭 = 칼날 2/3 지점이 누른 곳으로 가며 칼날 방향으로 찌르고 복귀. 기본 자세는 SwordRestPose(손잡이 화면 위치 75%·10%, 화면 기울기 30°, 회전 95°) — 인스펙터 값을 바꾸면 에디터에서 바로 반영, 씬에 기본 검 미리 배치. SwordLoadout·SwingMath(Core), HeldSword·SwordSwing·SwordRestPose(Scripts/Runtime/TestScene/Sword). 이 씬을 바로 실행하면 기본 파츠(BladeA·GuardA·HandleA)로 조립, 바닥 없음

### 변경
- 터치 효과 링: 투명도 50% 낮춤(0.55 → 0.275), 링 폭 50% 얇게(touch_ripple.png 다시 생성)
- CustomizeScene 배경 이미지(ui_assembly_bg_hole.png)를 같은 파일 안에서 상단·중앙·하단 Sprite 3개로 나눔(Background 자식 Bg_Top/Bg_Mid/Bg_Bottom). 화면은 이전과 같음

## 0.14.0 — 2026-12-11

### 추가
- 터치(클릭) 효과: 화면을 누르면(마우스 클릭·손가락마다) 그 자리에 반투명 흰 링이 0.35초 동안 작게 퍼지며 사라짐. TitleScene·CustomizeScene 모두. TouchRipple(Scripts/Runtime/Common, 크기·시간 인스펙터) + Prefabs/UI/TouchRipple.prefab(맨 위 Overlay Canvas, 링 모양·색은 자식 Ring Image) + Art/UI/Sprites/touch_ripple.png(Hovl Circle2 흰색 사본). 이미지 8개를 재사용해 누를 때마다 새로 만들지 않음

## 0.13.2 — 2026-12-11

### 변경
- TitleScene 제목을 글자(Text + Outline + Shadow)에서 로고 이미지로 교체: `Endless Blade Logo`(Image, Art/UI/EndlessBladeTitleLogo.png, 비율 유지, 앵커 x 0.124~0.876 · y 0.745~0.905)
- TitleScene: TitleAltar_ConceptCutout 프리팹 인스턴스의 자식 오브젝트 하나를 활성화
- Hovl Studio 머티리얼 17개 저장값 갱신: 셰이더 설정(_Surface = Transparent)과 어긋나 있던 RenderType·렌더 큐·ZWrite 저장값을 Unity가 Transparent 기준(큐 3000, ZWrite 0)으로 다시 저장

## 0.13.1 — 2026-12-11

### 수정
- 커서 크기 조절(CursorController.size) 삭제: 하드웨어 커서(CursorMode.Auto)는 OS가 크기를 정해 size를 바꿔도 화면 크기가 변하지 않았음. 사용자 선택으로 하드웨어 커서 유지 — 64px 원본 이미지를 그대로 사용

## 0.13.0 — 2026-12-11

### 추가
- 커서 크기 인스펙터 조절: CursorController.size(16~256, 기본 64). 원본 텍스처를 그 크기로 늘리거나 줄인 사본을 커서로 씀. 플레이 중 바꿔도 즉시 반영되고 씬이 바뀌어도 유지. 원본이 64px라 더 키우면 흐려짐

### 변경
- 레트로 팔레트(TitlePalettePass)를 모든 씬에 적용: TitleScene 전용 조건 삭제 → MainCamera 태그 카메라에 적용. CustomizeScene은 UI까지 그리는 Main Camera(카메라 스택 마지막)라 UI 포함 화면 전체에 적용(사용자 선택). 볼륨(Bloom·피사계 심도)은 씬별 유지
- 런타임 스크립트 폴더를 씬 기준으로 정리(GUID 유지 이동, 씬·프리팹 연결 끊김 0): Runtime/TitleScene, Runtime/CustomizeScene/{Parts,Preview,Stage,UI}, Runtime/Common(두 씬 공용: CursorController·ScreenFader), Core(인스펙터 없는 순수 코드·데이터 정의 — PartInventory·PartSlide·PartVisuals·OrbitState·PreviewMath 추가)

## 0.12.0 — 2026-12-11

### 추가
- 타이틀 BGM: TitleScene `Title BGM`(AudioSource, Audio/Bgm/Title.wav 반복·자동 재생, 볼륨 0.8). Title.wav 불러오기를 Streaming(Vorbis 0.7)으로 바꿈(82초 스테레오를 메모리에 통째로 풀지 않음)
- 터치 시작: 화면 아무 곳이나 누르면(터치·마우스) clang_1 효과음 → 0.3초 뒤 0.7초 동안 화면이 검게 어두워지며 BGM이 줄어듦 → CustomizeScene 로드 → 0.5초 동안 밝아짐. TitleStart(Scripts/Runtime/Title, 시간 값 인스펙터), ScreenFader(Scripts/Runtime/UI, Prefabs/UI/ScreenFader.prefab — 전환 중 씬이 바뀌어도 유지, 끝나면 스스로 삭제)

### 변경
- 커서를 모든 씬에서 사용: CursorController를 프리팹(Prefabs/UI/CursorController.prefab)으로 만들어 TitleScene·CustomizeScene에 배치. 처음 생긴 하나만 씬이 바뀌어도 유지(DontDestroyOnLoad), 뒤에 생긴 것은 스스로 삭제
- SampleScene → CustomizeScene 이름 변경(GUID 유지). 빌드 목록 = TitleScene(0), CustomizeScene(1). 에디터 설정 메뉴 7개 파일의 씬 경로 갱신

## 0.11.0 — 2026-12-11

### 추가
- TitleScene 검이 제단 위에 뜬 채로 위아래로만 천천히 움직임: `Title Sword/Sword Hover`(빈 오브젝트, legacy Animation) + TitleSwordHoverLoop.anim(4초 반복, y 0~+0.08). 칼끝이 제단에 박히지 않게 아래로는 내려가지 않음. `Title Sword`·`TitleSword_Full` Transform은 클립이 건드리지 않음
- 하단 "Touch To Start" 문구: 프리팹 Prefabs/UI/TouchToStart.prefab(Title Canvas 아래, 앵커 y 0.07~0.12, CormorantGaramond 자동 축소 24~56) + TitleTouchBlinkLoop.anim(2.8초 주기, CanvasGroup 투명도 1↔0.25). 터치 시 동작은 아직 없음
- Left/Right Lantern Light 밝기가 느리게 오르내림: LightPulse(Scripts/Runtime/Title) — 인스펙터 Intensity를 최대로 minScale(0.55)배까지, 주기 왼쪽 3.0초·오른쪽 3.7초(phase 0.4)로 어긋나게. 플레이 중에만 동작

### 변경
- 타이틀 글자 강조: Endless Blade(흰 글자)에 얇은 검은 Outline(2px, 알파 0.85) 추가. 기존 옅은 Shadow 유지
- 사용자 디테일 수정 저장(TitleScene: 이전 제단 3개·Gothic Arch 2개 삭제 등)

## 0.10.2 — 2026-12-11

### 수정
- TitleScene 첫 플레이 때 Orbit Comet의 금색 꼬리가 씬 위치에서 궤도 시작점으로 그어지던 현상(약 1.37 길이 직선): 혜성의 씬 위치를 궤도 클립 시작점(1.17, 2.53, -0.06)으로 맞춤
- Orbit Comet을 빈 부모 `Orbit Comet Root`로 감쌈: 부모를 옮기면 궤도 전체가 함께 이동(혜성 좌표는 TitleOrbitFastLoop 클립이 정하므로 혜성 자체는 인스펙터로 못 옮김)

## 0.10.1 — 2026-12-11

### 수정
- TitleScene에서 TitleHall_Near 등을 인스펙터로 옮겨도 플레이하면 원래 좌표로 돌아가던 문제: `Title Motion`의 TitleAtmosphereLoop 애니메이션 클립이 값이 변하지 않는 위치 커브로 7개 오브젝트(TitleHall_Near/Mid/Far, Blue Haze Upper/Lower, Amber Bounce, Warm Moving Reflection)를 고정하고 있었음 → 해당 커브 삭제. 돌 조각(Stone 1~6) 부유 움직임은 유지

## 0.10.0 — 2026-12-11

### 추가
- 3D 모델 형식 제한(FBX/GLB만, USD/USDZ 금지): Claude Code PreToolUse hook(`~/.claude/hooks/block-3d-format.ps1`, `.claude/settings.local.json`)이 VARCO 다운로드 exportType·Unity 모델 가져오기·블렌더 MCP·셸 다운로드에서 비허용 형식을 차단. Unity는 UsdzImportBlocker(AssetPostprocessor)가 Assets에 들어온 .usd/.usdz를 에러 로그 후 휴지통으로 이동

## 0.9.1 — 2026-12-11

### 수정
- 외부 VFX 패키지(Hovl Studio·MagicMandalaVFX·Vefects)를 Assets 루트에서 `Assets/ThirdParty/`로 이동(AssetDatabase.MoveAsset, GUID 유지 — 부착 이펙트 프리팹 참조 정상). VFX 미리보기 VfxCatalog 경로 갱신

## 0.9.0 — 2026-12-10

### 추가
- 부착 위치 미리보기(반투명 모델)가 나타나고 사라질 때 페이드 인/아웃(GhostFade, PartPlacementController.ghostFadeTime 0.15초). 사라지는 동안엔 마지막 자리에 머묾
- 부착 가능한 자리에서 놓으면 소켓 축 위로 옮겨 끼워지듯 붙음(PartSlide, slideTime 0.12초·slideDistance 0.25): 가드·손잡이는 검 로컬 -y(칼날 축)에서 밀려 올라오고, 보석은 소켓 면 바깥에서 눌려 들어감. 검이 도는 중이면 소켓을 따라가고, 효과음·부착 이펙트는 도착 순간 재생

## 0.8.2 — 2026-12-10

### 수정
- 메뉴 EndlessBlade/Setup Attach FX·Rebuild Attach FX 삭제(AttachFxSetup.cs·FxTextureBaker.cs): 누르면 AttachFx 칸을 v0.4 이펙트로 덮어쓰고 씬을 저장하던 일회성 도구. v0.4 프리팹·재질·텍스처 에셋은 그대로 남음

## 0.8.1 — 2026-12-10

### 추가
- 타이틀 씬(Codex 작업) 이어서 저장: 제단 모델 2종(TitleAltar_Fractured·ConceptCutout), 검 뒤 빛·금빛 반짝임·돌 발광 재질 6개, TitleScene 연출 오브젝트(Sword Backlight Air·Light Veil·Gold Air·Golden Edge Glint·Altar Rupture Glow, 이전 제단 2종 보관)

## 0.8.0 — 2026-12-10

### 추가
- 블레이드 에디터 툴바에 가드 칸(+가드 저장)·핸들 칸 추가: 정의 또는 Sword/Guard·Handle 폴더 glb를 넣으면 씬 미리보기에서 즉시 교체(인벤토리·플레이 영향 없음). 정의가 없으면 같은 종류 기존 값 복사로 자동 생성(GuardB·HandleB 정의 생성)
- 가드 저장: 보석 위치를 가드 정의에 저장(모든 칼날 공용). 블레이드 저장은 칼날의 가드·핸들 자리 저장 + 가드 저장

### 변경
- 보석 위치는 칼날별로 갖지 않음: BladeFit은 칼날 자신의 소켓만 사용(이전에 저장된 가드 항목은 무시, 다음 블레이드 저장 때 제거)

## 0.7.3 — 2026-12-10

### 추가
- VARCO 칼 파츠 B 세트 생성·추가: BladeB(휘어진 칼날), GuardB(날개형 가드), HandleB(테이퍼형 핸들) → Art/Models/Sword/{Blade,Guard,Handle}
- Data/Parts/BladeB.asset이 새 BladeB 모델을 가리키도록 수정(이전엔 타이틀 칼날)

## 0.7.2 — 2026-12-10

### 수정
- VARCO 타이틀 화면용 모델(칼날·가드·핸들·폼멜·크리스탈·완성 검, 제단·아치·랜턴)을 칼 파츠 폴더에서 Art/Models/Title로 분리(Title* 이름으로 변경). 칼 파츠 폴더에는 A 세트만 남음

## 0.7.1 — 2026-12-10

### 수정
- 블레이드 에디터 칸에 Art/Models/Sword/Blade의 glb 모델도 넣을 수 있게 함: 연결된 칼날 정의를 찾고, 없으면 Data/Parts에 자동 생성(크기·소켓은 기존 칼날 값 복사). 다른 폴더 모델·칼날이 아닌 정의는 거부
- VARCO 칼 파츠를 Art/Models/Sword/{Blade,Guard,Handle,Pommel,Ornament,Reference}로 분류, B 세트·소품(Props) 추가, BladeB 정의 생성

## 0.7.0 — 2026-12-10

### 추가
- 블레이드 에디터(Scene 뷰 툴바): 칼날 칸 + 불러오기 + 저장. 불러오기로 씬의 칼날을 교체하고 가드·핸들·보석 위치를 인스펙터에서 수정, 저장하면 칼날별 부착 위치(BladeFit 에셋, Data/Parts/BladeFits)로 기록
- 플레이 조립(SwordAssembly)이 칼날의 BladeFit 부착 위치를 우선 사용(없으면 기존 소켓)

## 0.6.1 — 2026-12-10

### 추가
- Scene 뷰에 "VFX" 버튼(오버레이): VFX 미리보기 창 열기, 최소화돼 있으면 복원

### 수정
- VFX 미리보기 창을 떼어 냈을 때 최소화 버튼이 비활성이던 문제(Windows)
- VFX 미리보기 창: 목록을 오른쪽으로, 재생 가능/불가능 → 패키지로 분리

## 0.6.0 — 2026-12-10

### 추가
- VFX 미리보기 창(EndlessBlade/VFX 미리보기): 네 VFX 팩의 전체 프리팹을 패키지 폴더별 목록으로 보고, 클릭 즉시 재생·다시 재생. 도킹/별도 창 가능, Play 모드 불필요

## 0.5.1 — 2026-12-10

### 수정
- 장착 효과를 Hovl "Holy hit" 기반으로 재구성(AttachBurst_Metal_Hovl2 / AttachBurst_Gem_Hovl2): 짧은 섬광 → 바깥으로 튀는 길쭉한 불티, 약 0.3초, 원형 충격파 제거
- 보석: 흰 중심 섬광 유지, 바깥 반짝임에만 보석 색(GemTintTargets로 대상 지정)

## 0.5.0 — 2026-12-10

### 추가
- VFX 에셋 4종 가져오기(Hovl Magic Effects FREE, Magic Mandala VFX FREE, Vefects Free Fire / Trails URP). Hovl 머티리얼 34개 URP 변환
- 장착 효과를 Hovl 기반으로 교체: AttachBurst_Metal_Hovl(금빛 불티), AttachBurst_Gem_Hovl(흰 불티에 보석 색). 이전 프리팹은 비교용으로 유지

### 수정
- AttachFx: 보석 효과 프리팹의 파티클이 하나뿐이면 그 파티클에 보석 색을 곱함

## 0.3.0 ~ 0.4.2 — 2026-12-10 (요약, 상세는 git 이력)
- 파츠 부착·미리보기·인벤토리 개선과 버그 수정(상세는 git 이력).

## 0.1.0 ~ 0.2.3 — 2026-12-09 ~ 12-10 (요약, 상세는 git 이력)
- 0.1.0: 첫 프로토타입(검 조립 화면) — 세로 모바일 UI, VARCO 검 파츠·효과음·커서, 파츠 데이터·부착(클릭-클릭·드래그·롱프레스), 2.5D 무대, 검 회전·줌·이동·더블 탭 초기화. 실시간 그림자 일시 제거.
- 0.2.x: 빨간 보석·가드 뒷면 소켓, FloorGroup이 검을 따라감, 기본 기울기 30°, 보석 교체 규칙, 파츠 추적·RESET·해제 누락·보석 슬롯 구분 등 수정, 구형 Setup Sword Preview 제거.
