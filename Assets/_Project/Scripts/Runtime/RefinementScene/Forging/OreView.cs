using System.Collections.Generic;
using UnityEngine;

/// <summary>원석(이 오브젝트 = 이동 피벗, 바닥 가운데, +z = 칼끝 방향). 시각 자식의 메쉬를 진행도에 따라
/// 원석 → 납작 → 길쭉 → 칼날로 보간한다. 원석 메시 위에 완성 칼날의 표면을 점차 입힌다.
/// 터치 콜라이더는 현재 형태 크기에 맞추고, 표면 메쉬 콜라이더는 변형이 끝날 때마다 다시 굽는다(실제 타격점 판정).</summary>
public class OreView : MonoBehaviour
{
    [Tooltip("변형한 메시를 표시할 시각 자식")]
    [SerializeField] MeshFilter visual;
    [Tooltip("완성 칼날 원본(이 오브젝트 자식). 변형에 사용할 메시·UV·재질의 기준")]
    [SerializeField] MeshFilter finished;
    [Tooltip("완성 칼날의 파츠 정의(색 톤·광택을 검과 같게, 원석에도 같은 값을 써서 바뀌는 순간 색이 튀지 않게). 플레이 중에는 준비가 끝나 적용된 도안")]
    [SerializeField] PartDefinition finishedPart;
    [Tooltip("미리 계산한 정점 매핑(메뉴 EndlessBlade/도안 매핑 다시 만들기)")]
    [SerializeField] DesignMaps maps;
    [Tooltip("도안을 고른 뒤 단조 데이터 준비를 시작하기까지(초). 연속으로 넘기는 동안은 준비하지 않음")]
    [SerializeField, Min(0f)] float designDelay = 0.25f;
    [Tooltip("터치 콜라이더(이 오브젝트 자식, 위치·회전 0)")]
    [SerializeField] BoxCollider touch;
    [Tooltip("실제 표면 타격점 판정용(시각 메쉬와 같은 오브젝트). 변형이 끝날 때마다 메쉬를 다시 넣는다")]
    [SerializeField] MeshCollider surface;
    [SerializeField] HeatGlow glow;
    [Tooltip("원석·칼날에 쓸 발광 재질(완성 칼날 재질 사본 + _EMISSIVE). 비우면 칼날 재질 그대로(가열 발광 안 보임)")]
    [SerializeField] Material heatMaterial;
    [Tooltip("칼날 형태가 완성될 때(마지막 타격) 원석에 씌울 투명 재질(발광 재질의 Transparent 사본). 에셋이어야 빌드에 투명 변형이 포함된다")]
    [SerializeField] Material fadeMaterial;
    [Tooltip("마지막 타격의 변형이 끝난 순간 원석 메시를 같은 실루엣의 칼날 메시로 바꾸는 교차 시간(초). 칼날은 처음부터 최종 모양이라 모양 변화는 없다")]
    [SerializeField, Range(0f, 0.3f)] float swapSeconds = 0.1f;
    [Tooltip("납작해진 형태(진행 1/3)의 크기(m: 폭, 두께, 길이)")]
    [SerializeField] Vector3 flatSize = new Vector3(0.17f, 0.035f, 0.2f);
    [Tooltip("길쭉해진 형태(진행 2/3)의 크기(m: 폭, 두께, 길이)")]
    [SerializeField] Vector3 barSize = new Vector3(0.12f, 0.03f, 0.75f);
    [Tooltip("망치가 닿은 순간 형태가 바뀌는 시간(초). 짧을수록 충격처럼 보이고, 끝나면 다음 타격까지 그대로")]
    [SerializeField, Range(0f, 0.2f)] float morphSeconds = 0.06f;
    [Tooltip("칼날 윤곽을 재는 길이 방향 구간 수")]
    [SerializeField, Range(4, 64)] int profileBins = 32;
    [Tooltip("단조 순서: 초반 납작·조금 길어짐 → 중반 칼끝 → 후반 몸통 연장")]
    [SerializeField] ForgeTiming timing = ForgeTiming.Default;
    [Tooltip("집게가 잡는 점: 뿌리(-z) 끝에서 안쪽으로 들어온 거리(m)")]
    [SerializeField, Min(0f)] float holdInset = 0.03f;
    [Tooltip("망치가 칠 수 있는 범위: 뿌리 끝에서 이만큼은 집게 자리라 피함(m)")]
    [SerializeField, Min(0f)] float tongsClearance = 0.13f;
    [Tooltip("터치 판정 여유(m)")]
    [SerializeField, Min(0f)] float touchPadding = 0.03f;

    [Tooltip("집기 안내에 넣을 광석 이름(번역 표 key). 비우면 이름 없음(손님 검)")]
    [SerializeField] string nameKey;

    static readonly int OreTextureId = Shader.PropertyToID("baseColorTexture");
    static readonly int OreOrmId = Shader.PropertyToID("metallicRoughnessTexture");

    Mesh _mesh;
    OreSurfaceBlend _surfaceBlend;
    Vector3[][] _keys;
    Vector3[] _work, _pivot;   // _pivot: 피벗 좌표의 지금 형태(성형 지점·집게 두께 계산용)
    float[] _u;
    Matrix4x4 _toMesh;
    Bounds _shape;
    float _floor, _shown, _from, _to, _t = 1f, _seconds, _alpha = 1f, _holdThickness, _swap;
    float _blend, _blendFrom, _blendTo;   // 원석 → 칼날 표면 혼합(0~1 = 누적 유효 타수 / 목표 타수), 형태와 같은 시간에 오름
    MeshRenderer _rock;
    OreFade _fade;
    Vector3[] _blade;   // 완성 칼날 꼭짓점(피벗 좌표)
    Material[] _rockMaterials;   // 원석 발광 재질(투명 교차 전, 되돌릴 때)
    Vector3[] _rockPoints;   // 처음 원석 꼭짓점(피벗 좌표). 도안마다 이것으로 변형 키를 만든다
    OreShapeSource _source;
    Texture _oreTexture, _oreOrm;
    readonly Dictionary<PartDefinition, OreDesign> _designs = new Dictionary<PartDefinition, OreDesign>();   // 준비를 마친 도안(첫 타격 뒤에는 적용한 것만 남김)
    OreDesign _building;         // 준비 중인 도안
    PartDefinition _design;      // 고른 도안
    float _selectedAt;
    Vector3 _hold, _otherHold;   // 집게 무는 점(holdInset), 다른 inset 하나의 잡는 점(맨손) — 실제 단면 가운데
    float _otherInset = -1f;
    bool _tongsOnHilt;   // 손님 완제품(Dress)
    SwordAssembly _fittings;   // Fittings가 만든 파츠 묶음(없으면 null)
    PartDefinition _firstDesign;   // 처음(씬) 도안: 새 원석의 기본 도안

    public bool IsFinished { get; private set; }
    /// <summary>아직 칼날이 아닌 광석의 이름(번역 표 key). 칼날이 된 뒤에는 null.</summary>
    public string OreName => IsFinished || string.IsNullOrEmpty(nameKey) ? null : nameKey;
    /// <summary>작업대 위 처음 자리(월드).</summary>
    public Pose Home { get; private set; }
    /// <summary>진열대를 옮김: 원래 자리도 함께.</summary>
    public void MoveHome(RigidMove move) => Home = move.Of(Home);
    /// <summary>이 광석의 연마 광택 지도·타격 진동(같은 오브젝트).</summary>
    public GrindGloss Gloss { get; private set; }
    public OreShake Shake { get; private set; }
    public HeatGlow Glow => glow;
    public bool IsMorphing => _t < 1f;
    /// <summary>집게가 무는 자리의 지금 두께(m, 원석 로컬 y).</summary>
    public float HoldThickness => _holdThickness;
    /// <summary>형태 진행도 form 타격이 두드리는 지점의 윗면, 이 오브젝트 로컬.</summary>
    public Vector3 FrontLocal(float form) => OreShapes.PointAt(_pivot, _u, OreShapes.StrikeU(form, timing), 0.03f);
    public Collider Touch => touch;
    /// <summary>완성 칼날 메시 오브젝트와 그 파츠 정의(조립대가 가드·보석을 붙일 루트).</summary>
    public Transform FinishedBlade => finished.transform;
    public PartDefinition FinishedPart => finishedPart;
    /// <summary>이 광석의 도안(단조될 칼날 파츠).</summary>
    public PartDefinition Design => _design;
    /// <summary>고른 도안의 단조 데이터가 원석에 적용됨(아니면 첫 타격을 시작하지 않는다).</summary>
    public bool DesignReady => _design == finishedPart;
    /// <summary>도안 매핑 계산의 입력(플레이 전 씬 값 기준).</summary>
    public OreShapeSource ShapeSource => new OreShapeSource
    {
        rock = visual.sharedMesh,
        rockToPivot = Matrix4x4.TRS(visual.transform.localPosition, visual.transform.localRotation, visual.transform.localScale),
        bladeRotation = finished.transform.localRotation,
        bladeScale = finished.transform.localScale.y / finishedPart.scale.y,
        flatSize = flatSize, barSize = barSize, profileBins = profileBins
    };
    public DesignMaps Maps => maps;
    /// <summary>붙인 파츠 묶음(만든 적 없거나 꺼져 있으면 null). 조준 중 매 프레임 불러도 계층을 다시 찾지 않는다.</summary>
    public SwordAssembly ActiveFittings => _fittings && _fittings.gameObject.activeInHierarchy ? _fittings : null;
    /// <summary>조립대에서 붙인 손잡이(Fittings의 Handle 슬롯). 없으면 false. 손잡이가 달린 검은 오른손 맨손으로만 다룬다.</summary>
    public bool TryHandle(out PartDefinition def, out Transform handle)
    {
        var fit = ActiveFittings;
        if (fit) return fit.TryGetPart(PartSlot.Handle, out def, out handle);
        def = null; handle = null;
        return false;
    }
    /// <summary>오른손 맨손으로만 다루는 검(손잡이를 단 제작 검). 손님이 맡긴 완제품은 공정을 위해 집게로도 손잡이를 묾.</summary>
    public bool HandOnly => !_tongsOnHilt && TryHandle(out _, out _);

    /// <summary>칼날에 붙은 파츠 묶음. 처음이면 완성 칼날 메시를 루트로 삼아 만든다(조립 씬의 칼날과 같은 비율이 되게 크기를 맞춤).</summary>
    public SwordAssembly Fittings()
    {
        if (_fittings) return _fittings;
        var blade = finished.transform;
        var go = new GameObject("Fittings") { layer = gameObject.layer };
        var t = go.transform;
        t.SetParent(blade.parent, false);
        t.localPosition = blade.localPosition;
        t.localRotation = blade.localRotation;
        t.localScale = Vector3.one * (blade.localScale.y / finishedPart.scale.y);
        var fit = go.AddComponent<SwordAssembly>();
        fit.AdoptRoot(finishedPart, blade.gameObject);
        fit.ScalePlug = true;   // 핸들처럼 플러그가 0이 아닌 파츠도 줄인 칼날 비율대로
        return _fittings = fit;
    }

    /// <summary>손님이 맡긴 완제품으로: sword의 가드·손잡이·보석을 붙이고, 집게는 이제 손잡이를 묾(가드에 걸리지 않게).</summary>
    public void Dress(SwordLoadout sword)
    {
        sword.AttachParts(Fittings());
        _tongsOnHilt = true;
        MeasureHold();
    }
    /// <summary>지금 형태의 칼끝(+z 끝, 폭·두께 가운데), 이 오브젝트 로컬.</summary>
    public Vector3 TipLocal => new Vector3(_shape.center.x, _shape.center.y, _shape.max.z);
    public float WorldBottom
    {
        get
        {
            var m = transform.localToWorldMatrix;
            var e = _shape.extents;
            return m.MultiplyPoint3x4(_shape.center).y - Mathf.Abs(m.m10) * e.x - Mathf.Abs(m.m11) * e.y - Mathf.Abs(m.m12) * e.z;
        }
    }
    public Vector3 TopCenter => SurfacePoint(_shape.center);
    /// <summary>집게가 잡는 점(뿌리 쪽 끝, 두께 가운데), 이 오브젝트 로컬.</summary>
    public Vector3 HoldInner => _hold;
    /// <summary>approach(이 오브젝트 로컬) 방향으로 다가오는 집게가 무는 점과 그곳의 두께: 덩어리는 집게 쪽 가장자리에서 조금 안쪽, 긴 소재는 뿌리 쪽 끝.</summary>
    public Vector3 BiteLocal(Vector3 approach, out float thickness)
    {
        thickness = _holdThickness;
        approach.y = 0f;
        return IsLong || approach == Vector3.zero ? HoldInner : OreShapes.EdgePoint(_pivot, _shape.center, approach.normalized, holdInset, 0.02f, ref thickness);
    }
    /// <summary>뿌리 쪽 끝에서 inset만큼 안쪽(짧으면 가운데)의 잡는 점, 이 오브젝트 로컬.</summary>
    public Vector3 HoldLocal(float inset)
    {
        if (inset == holdInset) return _hold;
        if (inset != _otherInset) { _otherHold = Section(inset, out _); _otherInset = inset; }   // 맨손 운반은 매 프레임 부르므로 형태가 바뀔 때만 다시 잼
        return _otherHold;
    }

    /// <summary>보이는 형태(완성 칼날이면 그 메시)의 뿌리 쪽 inset 위치 단면 가운데와 두께.</summary>
    Vector3 Section(float inset, out float thickness)
    {
        float z = Mathf.Min(_shape.center.z, _shape.min.z + inset);
        return OreShapes.SectionNear(ShapePoints, z, 0.02f, out var c, out thickness) ? c : new Vector3(_shape.center.x, _shape.center.y, z);
    }

    void MeasureHold()
    {
        _otherInset = -1f;
        _hold = Section(holdInset, out _holdThickness);
        if (!_tongsOnHilt || !TryHandle(out var def, out var handle)) return;
        _hold = transform.InverseTransformPoint(handle.TransformPoint(def.grip));
        _holdThickness = def.gripRadius * handle.lossyScale.x * 2f;
    }
    /// <summary>지금 형태의 길이(m, 칼끝 방향).</summary>
    public float Length => _shape.size.z;
    public float Width => _shape.size.x;
    /// <summary>덩어리가 아니라 길어진 소재·칼날.</summary>
    public bool IsLong => Length > 0.3f;
    /// <summary>지금 형태의 경계 상자(이 오브젝트 로컬, m). 칼날에 붙인 가드·손잡이는 들어 있지 않다.</summary>
    public Bounds ShapeBounds => _shape;
    /// <summary>보이는 형태의 꼭짓점(이 오브젝트 로컬).</summary>
    public Vector3[] ShapePoints => IsFinished ? _blade : _pivot;

    void Awake()
    {
        Home = new Pose(transform.position, transform.rotation);
        _firstDesign = _design = finishedPart;
        _source = ShapeSource;
        Gloss = GetComponent<GrindGloss>();
        Shake = GetComponent<OreShake>();
        _mesh = Instantiate(visual.sharedMesh);
        visual.sharedMesh = _mesh;
        _mesh.MarkDynamic();
        _toMesh = _source.rockToPivot.inverse;
        _rockPoints = _source.Points();
        _work = new Vector3[_rockPoints.Length];
        _pivot = new Vector3[_rockPoints.Length];
        _rock = visual.GetComponent<MeshRenderer>();
        _oreTexture = _rock.sharedMaterial ? _rock.sharedMaterial.GetTexture(OreTextureId) : null;   // 광석 모델 자체 색 텍스처(UV0)
        _oreOrm = _rock.sharedMaterial && _rock.sharedMaterial.HasProperty(OreOrmId) ? _rock.sharedMaterial.GetTexture(OreOrmId) : null;   // 광맥 금속성·거칠기(UV0)
        glow.AddFinishedRenderer(finished.GetComponent<MeshRenderer>());
        BindNow();
        finished.gameObject.SetActive(false);
        Apply(0f, 0f);
        Bake();
    }

    /// <summary>도안(칼날 파츠)을 고른다. 첫 타격 전에만 부를 것(DesignLectern이 확인). 고른 것만 기억하고, 단조 데이터는 이어지는 프레임에 나눠 준비한다.</summary>
    public void SelectDesign(PartDefinition blade)
    {
        if (!blade || blade == _design || IsFinished) return;
        _design = blade;
        _selectedAt = Time.time;
    }

    /// <summary>고른 도안의 준비를 한 단계 진행하고, 다 됐으면 다음 프레임에 적용한다. 그사이 선택이 바뀐 준비는 버린다.</summary>
    void Prepare()
    {
        DropStale();
        if (DesignReady || Time.time - _selectedAt < designDelay) return;
        if (_designs.TryGetValue(_design, out var ready)) Bind(ready);
        else StepDesign();
    }

    /// <summary>고른 도안을 이 프레임에 끝까지 준비해 적용한다(처음 시작, 손님 검, 테스트 단축키처럼 바로 보여야 할 때).</summary>
    void BindNow()
    {
        DropStale();
        while (!_designs.ContainsKey(_design)) StepDesign();
        Bind(_designs[_design]);
    }

    void DropStale()
    {
        if (_building == null || (_building.Part == _design && !_designs.ContainsKey(_design))) return;
        _building.Dispose();
        _building = null;
    }

    void StepDesign()
    {
        _building ??= new OreDesign(_design);
        if (!_building.Step(_source, _rockPoints, _mesh, maps, heatMaterial, _oreTexture, glow.UsesOreMetal ? _oreOrm : null)) return;
        _designs.Add(_design, _building);
        _building = null;
    }

    /// <summary>준비한 도안을 원석과 완성 칼날에 붙인다. 첫 타격 전 원석의 꼭짓점은 도안과 상관없이 같아 메시와 콜라이더는 그대로 둔다.</summary>
    void Bind(OreDesign design)
    {
        finishedPart = design.Part;
        var shape = design.Shape;
        finished.sharedMesh = shape.Blade;
        finished.transform.localPosition = shape.Position;
        finished.transform.localScale = shape.Scale;
        var bladeRenderer = finished.GetComponent<MeshRenderer>();
        bladeRenderer.sharedMaterial = design.Material;
        BladeDesign.PinTextures(bladeRenderer, design.Material);
        _rock.sharedMaterials = _rockMaterials = bladeRenderer.sharedMaterials;
        PartVisuals.ApplyGloss(visual.gameObject, finishedPart);
        PartVisuals.ApplyGloss(finished.gameObject, finishedPart);
        _blade = shape.Points;
        _keys = shape.Keys;
        _u = shape.U;
        _floor = shape.Floor;
        _surfaceBlend = design.Surface;
        _surfaceBlend.Bind(_rock);
        _surfaceBlend.Apply(_blend);
        glow.SetOreMetal(_rock, _surfaceBlend.Orm ? _surfaceBlend.Orm : _oreOrm);   // 광맥 맵도 표면 혼합값만큼 칼날 쪽으로
        glow.Rebind();
    }

    /// <summary>첫 타격 뒤에는 도안이 고정되므로 고르다 만 도안의 텍스처를 놓아준다.</summary>
    void DropUnused()
    {
        if (_designs.Count < 2) return;
        var used = _designs[finishedPart];
        foreach (var d in _designs.Values) if (d != used) d.Dispose();
        _designs.Clear();
        _designs.Add(finishedPart, used);
    }

    void OnDestroy()
    {
        _building?.Dispose();
        foreach (var d in _designs.Values) d.Dispose();
        _fade?.Dispose();
        Destroy(_mesh);
    }

    void Bake()
    {
        surface.sharedMesh = null;   // 같은 메쉬를 다시 넣어야 새 모양으로 굽는다
        surface.sharedMesh = _mesh;
    }

    /// <summary>열량과 담금질 단계(마친 횟수 + 기름 속 냉각 진행도)를 표면에 반영한다(매 프레임).</summary>
    public void SetSurface(float heat, float temperLevel)
    {
        glow.SetFinish(temperLevel);
        glow.SetSurface(heat, _blend, _alpha);
    }

    /// <summary>원석 → 칼날 메시 교차(0 = 원석만, 1 = 칼날만). 마지막 변형이 끝난 뒤 swapSeconds 동안, 두 메시의 실루엣이 같아 모양은 그대로다.</summary>
    void Swap(float dt)
    {
        _swap = swapSeconds > 0f ? Mathf.Min(1f, _swap + dt / swapSeconds) : 1f;
        _alpha = 1f - _swap;
        _fade.Apply(_swap);
    }

    /// <summary>누른 광선이 소재에 닿았는지와 그 점(이 오브젝트 로컬). 표면을 빗나가도 터치 여유 안이면 닿은 것으로 본다.</summary>
    public bool TryHit(Ray ray, out Vector3 local)
    {
        Physics.SyncTransforms();   // 진동 직후에도 콜라이더 위치가 맞게(입력 때만)
        bool hit = surface.Raycast(ray, out var at, 50f) || touch.Raycast(ray, out at, 50f);
        local = hit ? transform.InverseTransformPoint(at.point) : default;
        return hit;
    }

    /// <summary>저장한 로컬 점 위치의 지금 형태 윗면(망치가 닿을 점). 집게 자리와 끝은 피한다.</summary>
    public Vector3 SurfacePoint(Vector3 local)
    {
        float lo = Mathf.Min(_shape.center.z, _shape.min.z + tongsClearance), hi = Mathf.Max(lo, _shape.max.z - 0.05f);
        local.x = Mathf.Clamp(local.x, _shape.center.x - _shape.extents.x * 0.8f, _shape.center.x + _shape.extents.x * 0.8f);
        local.z = Mathf.Clamp(local.z, lo, hi);
        local.y = _shape.max.y + 0.05f;
        var top = transform.TransformPoint(local);
        if (surface.Raycast(new Ray(top, -transform.up), out var hit, 0.2f)) return hit.point;
        local.y = _shape.max.y;
        return transform.TransformPoint(local);
    }

    const int PatchRays = 8;
    readonly Vector3[] _patch = new Vector3[PatchRays];

    /// <summary>표면의 한 점 center(이 오브젝트 로컬) 둘레 radius 안의 지금 형태 위에 얹을 원판의 자세(로컬, 위 = +y):
    /// 둘레 경사에 맞춰 maxTilt(도)까지 기울이고, 그 안의 가장 높은 돌기보다 margin만큼 위에 둔다.</summary>
    public Pose PatchOver(Vector3 center, float radius, float maxTilt, float margin)
    {
        Physics.SyncTransforms();   // 타격 진동으로 옮겨진 콜라이더를 맞춤(표시가 새로 뜰 때만)
        for (int i = 0; i < PatchRays; i++)
        {
            float a = i * 2f * Mathf.PI / PatchRays;
            var from = new Vector3(center.x + Mathf.Cos(a) * radius, _shape.max.y + 0.05f, center.z + Mathf.Sin(a) * radius);
            bool hit = surface.Raycast(new Ray(transform.TransformPoint(from), -transform.up), out var at, _shape.size.y + 0.1f);
            _patch[i] = hit ? transform.InverseTransformPoint(at.point) : new Vector3(from.x, center.y, from.z);   // 가장자리 밖은 평평한 것으로
        }
        var normal = Vector3.zero;
        for (int i = 0; i < PatchRays; i++) normal += Vector3.Cross(_patch[(i + 1) % PatchRays] - center, _patch[i] - center);
        normal = Vector3.RotateTowards(Vector3.up, normal.normalized, maxTilt * Mathf.Deg2Rad, 0f);
        float lift = 0f;
        foreach (var p in _patch) lift = Mathf.Max(lift, Vector3.Dot(p - center, normal));
        foreach (var p in ShapePoints)
        {
            var d = p - center;
            float up = Vector3.Dot(d, normal);
            if (up > lift && (d - normal * up).sqrMagnitude <= radius * radius) lift = up;
        }
        return new Pose(center + normal * (lift + margin), Quaternion.FromToRotation(Vector3.up, normal));
    }

    /// <summary>망치가 닿은 순간 호출: 그 프레임에 바로 형태 진행도 form(0~2, ForgingSession.Form)으로 변형을 시작해 morphSeconds × strikes 안에 끝내고,
    /// 다음 타격까지 그 형태를 유지한다. strikes = 이번 타격이 몇 타격분인지(보너스는 그만큼 길게 펴서 한 번에 튀지 않게).
    /// blend = 표면 혼합 목표(누적 유효 타수 / 목표 타수), 같은 시간·이징으로 따라 오른다.</summary>
    public void MorphTo(float form, float blend, float strikes = 1f)
    {
        DropUnused();
        _blendFrom = _blend;
        _blendTo = Mathf.Clamp01(blend);
        _seconds = morphSeconds * Mathf.Max(1f, strikes);
        _from = _shown;
        _to = Mathf.Clamp(form, 0f, 2f);
        _t = 0f;
        Step(Time.deltaTime);   // 접촉 프레임에 첫 변형(코루틴은 Update 뒤에 돌아 이 프레임 Update는 이미 지남)
    }

    void Update()
    {
        if (!DesignReady || _building != null) Prepare();
        if (_t < 1f) Step(Time.deltaTime);
        else if (_fade != null && _swap < 1f) Swap(Time.deltaTime);
    }

    void Step(float dt)
    {
        _t = _seconds > 0f ? Mathf.Min(1f, _t + dt / _seconds) : 1f;
        float e = 1f - (1f - _t) * (1f - _t);   // 충격처럼 처음에 크게
        Apply(Mathf.Lerp(_from, _to, e), Mathf.Lerp(_blendFrom, _blendTo, e));
        if (_t < 1f) return;
        Bake();
        if (_to >= 2f) BeginFade();
    }

    /// <summary>형태 완성(1차 작업 끝): 칼날을 켜고 원석에서 칼날로 메시를 넘긴다(재질이 없으면 바로 교체). 칼날이 펴지거나 모양이 바뀌는 연출은 없다.</summary>
    void BeginFade()
    {
        finished.gameObject.SetActive(true);
        IsFinished = true;
        MeasureHold();   // 이제부터 완성 칼날 메시의 단면을 묾
        if (fadeMaterial) _fade = new OreFade(_rock, fadeMaterial);
        else _rock.enabled = false;
    }

    /// <summary>새 원석으로 되돌린다(판매 뒤 구매): 붙인 파츠 제거, 원석 형태·광택, 도안(없으면 처음 도안), 작업대 처음 자리.</summary>
    public void Restore(PartDefinition design = null)
    {
        if (_fittings)   // 가드·손잡이·보석. 칼날 자체는 Fittings의 자식이 아님
        {
            _fittings.transform.SetParent(null);   // Destroy는 프레임 끝이라, 같은 프레임에 다시 Dress할 때 옛 묶음이 잡히지 않게
            Destroy(_fittings.gameObject);
            _fittings = null;
        }
        _tongsOnHilt = false;
        ResetShape(false);
        SelectDesign(design ? design : _firstDesign);
        if (Gloss) Gloss.Clear();
        transform.SetPositionAndRotation(Home.position, Home.rotation);
    }

    /// <summary>테스트 단축키: 형태를 바로 원석(false) 또는 1차 완성 칼날(true)로 바꾼다(변형·교차 연출 없음).</summary>
    public void ResetShape(bool shaped) => ShowStage(shaped ? 2f : 0f, shaped ? 1f : 0f, shaped);

    /// <summary>형태 진행도 form·표면 혼합 blend를 바로 두고 원석(blade false) 또는 완성 칼날(true)만 보이게 한다(변형·교차 연출 없음). 테스트 단축키·단조 표면 비교 메뉴.</summary>
    public void ShowStage(float form, float blend, bool blade)
    {
        if (!DesignReady && (blade || form > 0f)) BindNow();
        _fade?.Dispose();
        _fade = null;
        _t = 1f;
        _swap = blade ? 1f : 0f;
        _alpha = blade ? 0f : 1f;
        _rock.sharedMaterials = _rockMaterials;
        _rock.enabled = !blade;
        finished.gameObject.SetActive(blade);
        IsFinished = blade;
        Apply(form, blend);
        Bake();
    }

    void Apply(float progress, float blend)
    {
        _shown = progress;
        _blend = blend;
        _surfaceBlend.Apply(blend);   // 마지막 타격(blend 1)에 칼날 텍스처가 됨(교체 때 색이 튀지 않게)
        _shape = OreShapes.Evaluate(_keys, _u, progress, timing, _floor, _work);
        System.Array.Copy(_work, _pivot, _work.Length);
        for (int i = 0; i < _work.Length; i++) _work[i] = _toMesh.MultiplyPoint3x4(_work[i]);
        _mesh.SetVertices(_work);
        _mesh.RecalculateNormals();
        _mesh.RecalculateTangents();   // 칼날과 같은 노멀 맵 재질을 쓰므로
        _mesh.RecalculateBounds();
        touch.center = _shape.center;
        touch.size = _shape.size + Vector3.one * (touchPadding * 2f);
        MeasureHold();
    }

}
