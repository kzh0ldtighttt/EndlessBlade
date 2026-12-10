using UnityEditor;
using UnityEngine;

/// <summary>
/// 작업 씬과 분리된 미리보기 공간(PreviewRenderUtility). 어두운 배경·고정 카메라·고정 조명에서 프리팹 하나를 재생한다.
/// Play 모드가 아니어도 파티클을 직접 시간만큼 진행시킨다. 궤적은 원 궤도로 움직이는 오브젝트에 붙인다.
/// </summary>
public class VfxPreviewStage : System.IDisposable
{
    public static readonly Color Background = new Color(0.07f, 0.08f, 0.12f);
    static readonly Vector3 CamPos = new Vector3(0f, 2.2f, -9f), CamTarget = new Vector3(0f, 1f, 0f);
    const float TrailRadius = 2f, TrailSpeed = 1.6f;   // 궤적 이동 반경(m)·각속도(rad/s)

    readonly PreviewRenderUtility _pru;
    readonly GameObject _mover;
    readonly Material _floorMat;
    readonly Mesh _quad;
    GameObject _inst;
    ParticleSystem[] _roots = new ParticleSystem[0];
    VfxPlayKind _kind;
    float _angle;

    public bool HasEffect => _inst != null;

    public VfxPreviewStage()
    {
        _pru = new PreviewRenderUtility();
        var cam = _pru.camera;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Background;
        cam.fieldOfView = 40f; cam.nearClipPlane = 0.05f; cam.farClipPlane = 200f;
        cam.transform.position = CamPos; cam.transform.LookAt(CamTarget);
        _pru.lights[0].intensity = 1f; _pru.lights[0].transform.rotation = Quaternion.Euler(40f, -30f, 0f);
        _pru.lights[1].intensity = 0.4f;
        _pru.ambientColor = new Color(0.15f, 0.16f, 0.22f);

        _quad = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
        _floorMat = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { hideFlags = HideFlags.HideAndDontSave };
        _floorMat.SetColor("_BaseColor", new Color(0.10f, 0.11f, 0.16f));
        _mover = EditorUtility.CreateGameObjectWithHideFlags("VfxPreviewMover", HideFlags.HideAndDontSave);
        _pru.AddSingleGO(_mover);
    }

    public void Load(VfxEntry entry)
    {
        Unload();
        var prefab = entry?.Prefab;
        if (prefab == null) return;
        _kind = entry.kind;
        _inst = _pru.InstantiatePrefabInScene(prefab);
        _inst.hideFlags = HideFlags.HideAndDontSave;
        if (_kind == VfxPlayKind.Trail) _inst.transform.SetParent(_mover.transform, false);
        // 하위 파티클은 부모가 함께 진행하므로 최상위 파티클만 모은다.
        _roots = System.Array.FindAll(_inst.GetComponentsInChildren<ParticleSystem>(true),
            ps => ps.transform.parent == null || ps.transform.parent.GetComponentInParent<ParticleSystem>(true) == null);
        if (_kind == VfxPlayKind.OneShot)   // 미리보기 인스턴스에서만 반복을 끈다(원본 프리팹은 그대로)
            foreach (var ps in _inst.GetComponentsInChildren<ParticleSystem>(true)) { var m = ps.main; m.loop = false; }
        Restart();
    }

    public void Restart()
    {
        _angle = 0f;
        MoveTrail();
        foreach (var ps in _roots) ps.Simulate(0f, true, true, false);
    }

    /// <summary>dt초만큼 진행. 다시 그려야 하면 true.</summary>
    public bool Tick(float dt)
    {
        if (_inst == null) return false;
        if (_kind == VfxPlayKind.Trail) { _angle += dt * TrailSpeed; MoveTrail(); }
        bool alive = _kind != VfxPlayKind.OneShot;
        foreach (var ps in _roots) { ps.Simulate(dt, true, false, false); alive |= ps.IsAlive(true); }
        return alive;
    }

    void MoveTrail() => _mover.transform.position = CamTarget + new Vector3(Mathf.Cos(_angle) * TrailRadius, Mathf.Sin(_angle * 2f) * 0.3f, Mathf.Sin(_angle) * TrailRadius);

    public Texture Render(Rect rect)
    {
        _pru.BeginPreview(rect, GUIStyle.none);
        DrawScene();
        return _pru.EndPreview();
    }

    /// <summary>검증용: 같은 화면을 텍스처로 받는다.</summary>
    public Texture2D Capture(int w, int h)
    {
        _pru.BeginStaticPreview(new Rect(0, 0, w, h));
        DrawScene();
        return _pru.EndStaticPreview();
    }

    void DrawScene()
    {
        _pru.DrawMesh(_quad, Matrix4x4.TRS(new Vector3(0f, 0f, 2f), Quaternion.Euler(90f, 0f, 0f), new Vector3(30f, 30f, 1f)), _floorMat, 0);
        _pru.Render(true);
    }

    void Unload()
    {
        if (_inst) Object.DestroyImmediate(_inst);
        _inst = null; _roots = new ParticleSystem[0];
    }

    public void Dispose()
    {
        Unload();
        if (_mover) Object.DestroyImmediate(_mover);
        if (_floorMat) Object.DestroyImmediate(_floorMat);
        _pru.Cleanup();
    }
}
