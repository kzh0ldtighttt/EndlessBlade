using UnityEngine;

/// <summary>원석(이 오브젝트 = 이동 피벗, 바닥 가운데, +z = 칼끝 방향). 시각 자식의 메쉬를 진행도에 따라
/// 원석 → 납작 → 길쭉 → 칼날로 보간하고, 마지막 변형이 끝나면 같은 윤곽·위치의 완성 칼날로 바꾼다.
/// 터치 콜라이더는 현재 형태 크기에 맞춘다.</summary>
public class OreView : MonoBehaviour
{
    [Tooltip("변형할 시각 메쉬. 모델을 바꿀 땐 이 MeshFilter의 메쉬만 바꾸면 된다")]
    [SerializeField] MeshFilter visual;
    [Tooltip("마지막 타격 뒤 보여 줄 완성 칼날(이 오브젝트 자식). 마지막 형태의 윤곽·바닥은 이 메쉬에서 잰다")]
    [SerializeField] MeshFilter finished;
    [Tooltip("완성 칼날의 파츠 정의(색 톤·광택을 검과 같게). 비워 두면 머티리얼 그대로")]
    [SerializeField] PartDefinition finishedPart;
    [Tooltip("터치 콜라이더(이 오브젝트 자식, 위치·회전 0)")]
    [SerializeField] BoxCollider touch;
    [SerializeField] HeatGlow glow;
    [Tooltip("납작해진 형태(진행 1/3)의 크기(m: 폭, 두께, 길이)")]
    [SerializeField] Vector3 flatSize = new Vector3(0.17f, 0.035f, 0.2f);
    [Tooltip("길쭉해진 형태(진행 2/3)의 크기(m: 폭, 두께, 길이)")]
    [SerializeField] Vector3 barSize = new Vector3(0.12f, 0.03f, 0.75f);
    [Tooltip("한 번 맞을 때 다음 형태로 바뀌는 시간(초). 망치가 돌아가는 동안 이어진다")]
    [SerializeField, Min(0.05f)] float morphSeconds = 0.5f;
    [Tooltip("칼날 윤곽을 재는 길이 방향 구간 수")]
    [SerializeField, Range(4, 64)] int profileBins = 32;
    [Tooltip("터치 판정 여유(m)")]
    [SerializeField, Min(0f)] float touchPadding = 0.03f;

    Mesh _mesh;
    Vector3[][] _keys;
    Vector3[] _work;
    Matrix4x4 _toMesh;
    Bounds _shape;
    float _floor, _shown, _from, _to, _t = 1f;

    public bool IsFinished { get; private set; }
    public Collider Touch => touch;
    public Vector3 TopCenter => transform.TransformPoint(new Vector3(_shape.center.x, _shape.max.y, _shape.center.z));

    void Awake()
    {
        _mesh = Instantiate(visual.sharedMesh);
        visual.sharedMesh = _mesh;
        var toPivot = transform.worldToLocalMatrix * visual.transform.localToWorldMatrix;
        _toMesh = toPivot.inverse;
        var rock = _mesh.vertices;
        for (int i = 0; i < rock.Length; i++) rock[i] = toPivot.MultiplyPoint3x4(rock[i]);
        var bladeToPivot = transform.worldToLocalMatrix * finished.transform.localToWorldMatrix;
        var blade = finished.sharedMesh.vertices;
        for (int i = 0; i < blade.Length; i++) blade[i] = bladeToPivot.MultiplyPoint3x4(blade[i]);
        var profile = BladeProfile.Measure(blade, profileBins);
        _floor = profile.Floor;
        _keys = OreShapes.BuildKeys(rock, flatSize, barSize, profile);
        _work = new Vector3[rock.Length];
        if (finishedPart) PartVisuals.ApplyGloss(finished.gameObject, finishedPart);
        finished.gameObject.SetActive(false);
        Apply(0f);
    }

    public void SetHeat(float heat) => glow.SetHeat(heat);

    /// <summary>망치가 칠 점: 누른 곳을 칼날 축 위로 옮겨 현재 형태 윗면에 둔다.</summary>
    public Vector3 HitPoint(Vector3 world)
    {
        float z = transform.InverseTransformPoint(world).z, half = _shape.extents.z * 0.8f;
        return transform.TransformPoint(new Vector3(_shape.center.x, _shape.max.y, Mathf.Clamp(z, _shape.center.z - half, _shape.center.z + half)));
    }

    /// <summary>현재 보이는 형태에서 progress 형태로 morphSeconds 동안 부드럽게 바꾼다.</summary>
    public void MorphTo(float progress)
    {
        _from = _shown;
        _to = Mathf.Clamp01(progress);
        _t = 0f;
    }

    void Update()
    {
        if (_t >= 1f) return;
        _t = Mathf.Min(1f, _t + Time.deltaTime / morphSeconds);
        Apply(Mathf.Lerp(_from, _to, _t * _t * (3f - 2f * _t)));
        if (_t >= 1f && _to >= 1f) Finish();
    }

    void Apply(float progress)
    {
        _shown = progress;
        _shape = OreShapes.Evaluate(_keys, progress, _floor, _work);
        for (int i = 0; i < _work.Length; i++) _work[i] = _toMesh.MultiplyPoint3x4(_work[i]);
        _mesh.SetVertices(_work);
        _mesh.RecalculateNormals();
        _mesh.RecalculateBounds();
        touch.center = _shape.center;
        touch.size = _shape.size + Vector3.one * (touchPadding * 2f);
    }

    void Finish()
    {
        visual.gameObject.SetActive(false);
        finished.gameObject.SetActive(true);
        IsFinished = true;
    }
}
