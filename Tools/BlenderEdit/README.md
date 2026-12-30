# BlenderEdit — VARCO 모델 블렌더 보정 기록 (2026-12-15 CoalBarrel 빈 통 작업)

블렌더는 창 없이 `blender -b --factory-startup --python <스크립트> -- <인자>`로 돌린다(Blender 5.1: "C:/Program Files/Blender Foundation/Blender 5.1/blender.exe").
결과를 사용자에게 보여 줄 땐 GUI로 띄우되, 시작 스크립트에선 선택 목록이 비어 있으므로 불러오기 전후 `bpy.data.objects` 차집합으로 새 오브젝트를 찾아 배치한다.

## 전체 순서
1. VARCO 생성물 받기: `get_output_downloads(nodeId, glb, pivotToBottom=true)`. 원본은 scratchpad에 보관(다시 받기 무료).
2. 검수: `Tools/ModelInspect/inspect_glb.py`(오브젝트·삼각형·열린 엣지·이미지·6방향 렌더) + 열린 통이면 `check_holes.py`.
3. 보정(아래 메커니즘) → 폴리곤 1/2 → 텍스처 1K.
4. 크기·피벗: `inspect_glb.py ... --fit-height H --export fit.glb`(바닥 가운데 피벗, 균일 스케일). 기존 모델의 바닥 폭을 유지하려면 H = 기존폭/새폭 × 새높이.
5. 이름 맞춤: `python Tools/BlenderEdit/glb_fix_names.py fit.glb` → 같은 이름으로 덮어써 GUID 유지.
6. Unity: refresh → 씬 MeshFilter 메시 연결 확인, 재질이 늘었으면 MeshRenderer.sharedMaterials 다시 지정 후 씬 저장 → 누락 참조 검사.
7. **눈 확인(필수)**: 실제 씬에서 임시 카메라로 위·사선 4방향·옆 근접 캡처(밝은 배경 금지 — 씬 조명 그대로) + 메인 카메라. 수치 통과만으로 완료 보고 금지. 보이는 흠은 작아도 보고.

## 메커니즘
### 안쪽 재제작(rebuild_interior.py) — VARCO 안쪽 이음매·바닥 틈 해결
- VARCO는 안쪽 벽에 UV 이음매(쐐기 모양 찢김)와 바닥 판자 틈(관통)을 자주 만든다. 고치려 하지 말고 **안쪽 면을 지우고 새로 만든다**.
- 지울 면 판정: 면 중심 반지름 < R_CUT(안쪽 벽 반지름과 바깥 벽 반지름 사이), 단 밑면(법선 z<-0.6, 높이<0.02)·테두리 윗면(법선 z>0.6, 높이>0.88)은 남김. R_CUT은 높이별 "안쪽 향한 면/바깥 향한 면 반지름" 표를 먼저 뽑아 두 범위 사이로 정한다(통: 안 0.30~0.33, 밖 0.38~0.44 → 0.345).
- 새 벽: 원래 안쪽 반지름 프로필(높이 0.1 단위 중앙값)을 따라 고리 9단, 맨 위 고리는 테두리 경계 루프와 bridge_loops로 연결, 맨 아래 고리는 중심 부채꼴로 바닥, 남은 밑면 구멍은 holes_fill.
- 테두리 안쪽 입술면(남긴 VARCO 면)도 이음매가 비치면 **지우지 말고 재질·UV만 교체**(지우면 경계 루프가 꼬여 열린 엣지가 생겼음).
- 안쪽은 별도 재질(barrel_inner) + VARCO로 만든 이음매 없는 판자 타일 텍스처(GenerateImage, 바깥 통 이미지를 reference로, "seamless tileable … left and right edges tile"). 2×2로 이어 붙여 이음매 확인.
### 판자 홈 맞춤(find_grooves.py → G)
- 바깥 홈 각도는 형상이 아니라 **색 텍스처**에서 잰다(광선 → UV → 밝기 지역 최소). 쇠띠 높이를 섞으면 반쪽 홈·누락이 생김 → 펼친 밝기 그림(각도×높이)을 만들어 판자 구간 행만 골라 다시 찾는다(통: 20개, 16.5°·넓은 판 24°).
- 안쪽 벽 꼭짓점을 홈 각도 + 판자 중간 각도에 두고, 판자 i = 텍스처 판자 (i % TEX_PLANKS)로 u 지정(타일 텍스처의 홈 위치는 열 밝기 최소로 확인: 8개, u=k/8). 브리지·입술면은 면 중심이 속한 판자 기준으로 각 꼭짓점 u 계산.
- 검증: `check_alignment.py`로 완성 GLB를 다른 높이에서 재측정(통: 20/20, 대부분 ≤0.5°, 최대 2.5°).
### 폴리곤 1/2
- 단순한 덩어리(오브젝트 1개, 재질 1개)는 `reduce_glb.py -- <in> <out> <이름> --tris N --yaw 도 --size 폭 높이 길이`로 감면·방향·크기·바닥 가운데 피벗을 한 번에 맞춘다(2026-12-17 은 광석). 돌을 작은 접점으로 세우려면 `--tilt 앞뒤 좌우`(미리 기울이기) → `--rest 도`(안정된 면으로 놓기) → `--settle m`(맨 아래만 눌러 접점 만들기)을 쓴다(2026-12-30 광석 5종). 접점 수는 `Tools/ModelInspect/inspect_glb.py`, 나란한 비교는 `Tools/ModelInspect/lineup_views.py`.
- 감면 뒤 면이 얼룩지게 반사되면 `--keep-normals`(감면 전 법선을 DataTransfer로 옮김, 2026-12-21 FlatWall).
- **Decimate 전에 반드시 remove_doubles(1e-5)** — glTF는 UV 이음매마다 꼭짓점이 나뉘어 있어, 안 합치면 감면 중 이음매가 벌어짐(열린 엣지 1,172개 발생).
- 안쪽을 새로 만들 거면 바깥면만 먼저 감면하고 새 안쪽 몫을 빼서 TARGET을 맞춘다. 감면하면 쇠띠 등 일부가 매끈해지는 건 감수(보고에 적기).
### 텍스처 1K
- VARCO는 textureSize=1024여도 **노멀 맵을 2048로** 낸다. 블렌더에선 `img.scale(1024,1024)` 후 내보내기, 블렌더를 안 거치면 `Tools/GlbTextures/glb_textures.py downscale`.

### 새 부품을 본체 좌표로 만들기
- `grind_bracket.py <GrindStation.glb> <GrindCrank.glb> <out.glb>`: 연마대 축 고정부. 연마대 루트 로컬(유니티 m) 수치로 짓고, 재질은 기존 부품 GLB에서 가져와 금속 판 UV 영역에 평면 투영. 씬에선 본체 자식(위치·회전 0)으로 둔다(2026-12-21).

## 실수했던 것
- 속 비우기(기존 석탄 통) 시도: 바깥 텍스처를 안쪽에 옮겨 붙이면 늘어지고 번짐 → 안쪽은 타일 텍스처를 새로 쓸 것.
- 바닥 틈을 "아래 판"으로 막으면 관통은 없어도 틈은 그대로 보여 구멍처럼 보임 → 바닥 자체를 새로 만들 것.
- 광선·열린 엣지 수치만 보고 완료라고 보고했다가 사용자 지적(안쪽 찢김·틈). 근접 캡처 눈 확인을 건너뛰지 말 것.
- 블렌더 재내보내기로 메시 이름이 Mesh_0이 되어 씬 참조가 끊김 → glb_fix_names.py.
- execute_code: `0.02` 같은 double 리터럴은 f 접미사 필요, 바깥 변수 이름(go)과 안쪽 블록 변수 이름 충돌 주의.

- `radial_stretch.py <in> <out> --axis z --center x,y,z --hub 반지름 --to 새반지름`: 숫돌처럼 축이 있는 부품을 축에 수직으로만 키움(hub 안쪽과 축 방향 폭은 그대로).
- `cut_box.py <in> <out> --min x,y,z --max x,y,z --sample x,y,z`: 상자 모양 홈을 파고 원본 법선을 옮김(단면 색 = sample 둘레 밝은 면). 뒤에 glb_fix_names.py 실행.
- `add_plate.py <in> <out> --sample x,y,z --plate x0,y0,z0,x1,y1,z1 [--plate ...]`: 관통된 장식 자리를 닫힌 판으로 막음(블렌더 없이 GLB만 고쳐 이름·fileID 유지, 2026-12-23 GuardA·B). 사용법은 파일 머리말.
- `cut_opening.py`: 벽 GLB에 아치 개구부를 관통(원본 법선 유지). `fix_part.py`: 기울거나 돌아간 부품 세우기·정면 맞추기·뒤쪽 잘라내기. 사용법은 각 파일 머리말.
- `clean_blades.py <in 폴더> <out 폴더> <이름> ...`(블렌더): 기존 칼날의 흠만 정리(BladeA 과분할, BladeCleaver 앞면 덩어리, BladeEstoc 슴베 혹). 이름·재질·피벗 유지, Cleaver는 뒤에 `clean_patch_texture.py`. 블렌더 Decimate는 UV를 보지 않아 텍스처 직선이 물결치므로 `simplify()`를 쓴다. 검사 = `Tools/ModelInspect/mesh_defects.py`(결함)·`mesh_diff.py`(전후 편차·런타임 측정값)·`wire_views.py`(와이어 렌더), 2026-12-28.
- `smooth_outline.py <in> <out> --range y0 y1 --fit a0 a1 b0 b1`(블렌더): 칼날 +x 윤곽의 턱·물결만 양옆 곡선에 맞춰 폄(정점·법선·UV까지). `heal_texture.py <in> <out> --poly/--box`: 색·노멀 텍스처의 그려진 주름만 둘레 색으로 메움. **요철이 보이면 단색 렌더로 먼저 가려 볼 것** — 단색에서 매끈하면 메시가 아니라 텍스처 문제. 확인 = `Tools/ModelInspect/light_sweep.py`(빛 5방향), `wire_views.py --zoom`. 2026-12-28 BladeKopis.
- `widen_blade.py <in> <기준> <out> --root y --blend y0 y1`(시스템 파이썬): 날만 폭 방향으로 늘려 정면 면적을 기준 칼날에 맞춤. 탱·길이·두께·UV 유지, 법선은 다시 계산(2026-12-28 BladeA).
- `split_long_edges.py`: 긴 엣지를 나눠 연마 칸마다 꼭짓점이 있게 함(모양·UV 그대로). `bake_lowpoly.py`: 고폴리 원본을 감면하고 새 UV에 색·노멀을 구움(단순 감면하면 면이 얼룩지는 칼날용). 사용법은 각 파일 머리말.
