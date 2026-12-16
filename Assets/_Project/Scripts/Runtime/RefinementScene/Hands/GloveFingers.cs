using UnityEngine;

/// <summary>장갑 손가락(뼈 이름: thumb/index/middle/ring/pinky + 1~3, 끝점 _tip). 굽힘 0 = 편 손, 1 = 마디별 최대 각도.
/// Grip: 손잡이 원기둥(축 위 한 점·축 방향·반지름)을 뿌리 마디부터 차례로 굽혀 감싼다(각 마디는 그 마디부터 끝까지가 손잡이에 닿으면 멈춤). 한 번 계산하고 closeSeconds 동안 오므린다.
/// 굽힘 축은 바인드 자세의 손등 방향 × 마디 방향으로 구한다(블렌더 뼈 roll과 무관, 양수 = 손바닥 쪽).
/// 모음(close): 네 손가락 벌림을 가운뎃손가락 쪽으로 줄이고, 엄지를 손가락 쪽으로 돌려 손잡이를 감싸게 한다(손등 축 회전).</summary>
public class GloveFingers : MonoBehaviour
{
    const int Fingers = 5, Joints = 3, Steps = 20;
    static readonly string[] Names = { "thumb", "index", "middle", "ring", "pinky" };

    [Tooltip("손등이 향하는 방향(장갑 루트 로컬)")]
    [SerializeField] Vector3 backLocal = Vector3.up;
    [Tooltip("네 손가락을 최대로 굽힌 각도(도): 첫째·둘째·셋째 마디")]
    [SerializeField] Vector3 fingerCurl = new Vector3(80f, 95f, 65f);
    [Tooltip("엄지를 최대로 굽힌 각도(도)")]
    [SerializeField] Vector3 thumbCurl = new Vector3(35f, 45f, 50f);
    [Tooltip("마디 두께의 절반(m). 손잡이 표면에서 이 거리 안이면 닿은 것으로 봄")]
    [SerializeField, Min(0f)] float fingerRadius = 0.011f;
    [Tooltip("모을 때 네 손가락 벌림을 줄이는 비율(1 = 가운뎃손가락과 나란히)")]
    [SerializeField, Range(0f, 1f)] float spreadClose = 0.8f;
    [Tooltip("모을 때 엄지를 손가락 쪽으로 돌리는 각도(도). 쥘 때 엄지가 손잡이를 감싸게")]
    [SerializeField, Range(0f, 90f)] float thumbSwing = 50f;
    [Tooltip("다가가는 동안 미리 굽혀 둘 비율")]
    [SerializeField, Range(0f, 0.5f)] float preCurl = 0.2f;
    [Tooltip("펴거나 오므리는 시간(초)")]
    [SerializeField, Min(0.01f)] float closeSeconds = 0.15f;

    readonly Transform[,] _bones = new Transform[Fingers, Joints + 1];
    readonly Quaternion[,] _bind = new Quaternion[Fingers, Joints];
    readonly Vector3[,] _axis = new Vector3[Fingers, Joints];
    readonly float[,] _curl = new float[Fingers, Joints], _target = new float[Fingers, Joints];
    readonly float[] _spread = new float[Fingers];        // 모을 때 첫 마디를 손등 축으로 돌릴 각도(도)
    readonly Vector3[] _backAxis = new Vector3[Fingers];  // 손등 방향(첫 마디 로컬)
    float _close, _closeTarget;
    bool _tool;
    TongsJaw _jaw;
    float _grasp, _graspTarget;
    float _opening;

    public bool Moving { get; private set; }
    /// <summary>바인드 자세 기준 손바닥 중심(네 손가락 첫 마디 평균)·엄지 쪽·손등 방향(장갑 루트 로컬).</summary>
    public Vector3 PalmLocal { get; private set; }
    public Vector3 ThumbLocal { get; private set; }
    /// <summary>손목 → 손가락 뿌리 방향(장갑 루트 로컬, 손등·엄지 축에 수직).</summary>
    public Vector3 FingerLocal { get; private set; }
    public Vector3 BackLocal => backLocal.normalized;

    void Awake()
    {
        var back = transform.TransformDirection(backLocal);
        var palm = Vector3.zero;
        for (int f = 0; f < Fingers; f++)
        {
            for (int k = 0; k <= Joints; k++) _bones[f, k] = Deep(transform, k < Joints ? Names[f] + (k + 1) : Names[f] + "_tip");
            for (int k = 0; k < Joints; k++)
            {
                var b = _bones[f, k];
                _bind[f, k] = b.localRotation;
                _axis[f, k] = Quaternion.Inverse(b.rotation) * Vector3.Cross(back, _bones[f, k + 1].position - b.position).normalized;
            }
            if (f > 0) palm += transform.InverseTransformPoint(_bones[f, 0].position) / (Fingers - 1);
            _backAxis[f] = Quaternion.Inverse(_bones[f, 0].rotation) * back;
        }
        var middle = Dir(2, back);
        for (int f = 0; f < Fingers; f++)
        {
            float toMiddle = Vector3.SignedAngle(Dir(f, back), middle, back);
            _spread[f] = f == 0 ? Mathf.Sign(toMiddle) * thumbSwing : toMiddle * spreadClose;
        }
        PalmLocal = palm;
        ThumbLocal = Vector3.right * Mathf.Sign(transform.InverseTransformPoint(_bones[0, 0].position).x);
        FingerLocal = Vector3.ProjectOnPlane(Vector3.ProjectOnPlane(palm - transform.InverseTransformPoint(Deep(transform, "hand").position), BackLocal), ThumbLocal).normalized;
    }

    public void Open()
    {
        _graspTarget = 0f;
        _jaw = null;
        System.Array.Clear(_target, 0, _target.Length);
        _closeTarget = 0f;
        Moving = true;
    }

    /// <summary>쥐기 전: 손가락을 모으고 살짝 굽힌다.</summary>
    public void Ready(bool tool)
    {
        _tool = tool;
        for (int f = 0; f < Fingers; f++)
            for (int k = 0; k < Joints; k++) _target[f, k] = preCurl;
        _closeTarget = tool ? 0.55f : 1f;
        Moving = true;
    }

    public void GripTool(TongsJaw jaw)
    {
        _jaw = jaw;
        _graspTarget = 1f;
        Moving = true;
    }

    /// <summary>축이 axis이고 point를 지나는 반지름 radius 원기둥을 감싸 쥔다.</summary>
    public void Grip(Vector3 point, Vector3 axis, float radius)
    {
        axis.Normalize();
        float shown = _close;
        _close = _closeTarget = 1f;
        for (int f = 0; f < Fingers; f++)
        {
            for (int k = 0; k < Joints; k++) _target[f, k] = 0f;
            for (int k = 0; k < Joints; k++)
                for (int i = 1; i <= Steps; i++)
                {
                    _target[f, k] = i / (float)Steps;
                    Apply(f, _target);
                    if (Touches(f, k, point, axis, radius + fingerRadius)) break;
                }
            Apply(f, _curl);
        }
        _close = shown;
        Moving = true;
    }

    void Update()
    {
        if (!Moving) return;
        float step = Time.deltaTime / closeSeconds;
        _close = Mathf.MoveTowards(_close, _closeTarget, step);
        _grasp = Mathf.MoveTowards(_grasp, _graspTarget, step);
        bool moving = _close != _closeTarget || _grasp != _graspTarget;
        if (_tool)
        {
            Moving = moving;
            return;
        }
        for (int f = 0; f < Fingers; f++)
        {
            for (int k = 0; k < Joints; k++)
            {
                _curl[f, k] = Mathf.MoveTowards(_curl[f, k], _target[f, k], step);
                moving |= _curl[f, k] != _target[f, k];
            }
            Apply(f, _curl);
        }
        Moving = moving;
    }

    void LateUpdate()
    {
        if (!_tool) return;
        _opening = _jaw ? _jaw.Opening : 0f;
        PoseThumb();
        for (int finger = 1; finger < Fingers; finger++)
        {
            float offset = (finger - 2) * 0.08f;
            var closed = _jaw ? new Vector3(0.62f, 0.96f, 0.94f) : new Vector3(0.54f, 0.88f, 0.82f);
            closed.x += offset - _opening * 0.26f;
            closed.y -= _opening * 0.18f;
            for (int k = 0; k < Joints; k++)
                _curl[finger, k] = Mathf.Lerp(preCurl * _close, closed[k], _grasp);
            Apply(finger, _curl);
        }
        if (_close == 0f && _grasp == 0f && !Moving) _tool = false;
    }

    // 엄지 뿌리를 손바닥 밖으로 벌려 두고 뿌리 → 중간 마디 → 끝 순서로 감싼다.
    void PoseThumb()
    {
        float side = ThumbLocal.x;
        for (int k = 0; k < Joints; k++)
        {
            var bone = _bones[0, k];
            bone.localRotation = _bind[0, k];
            var direction = _bones[0, k + 1].position - bone.position;
            var goal = k == 0 ? new Vector3(side * 0.48f, -0.82f, -0.32f)
                : k == 1 ? new Vector3(-side * 0.12f, -0.78f, -0.62f + _opening * 0.25f)
                : new Vector3(-side * 0.83f, -0.06f, -0.55f + _opening * 0.22f);
            float amount = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(k * 0.15f, 0.7f + k * 0.15f, _grasp));
            var turn = Quaternion.FromToRotation(direction, transform.TransformDirection(goal));
            bone.rotation = Quaternion.Slerp(Quaternion.identity, turn, amount) * bone.rotation;
        }
    }

    /// <summary>마디 from부터 손끝까지 중 손잡이 표면에 닿은 곳이 있는지.</summary>
    bool Touches(int f, int from, Vector3 point, Vector3 axis, float reach)
    {
        for (int k = from; k < Joints; k++)
            for (float s = 0.5f; s <= 1f; s += 0.5f)
            {
                var d = Vector3.Lerp(_bones[f, k].position, _bones[f, k + 1].position, s) - point;
                if ((d - axis * Vector3.Dot(d, axis)).sqrMagnitude < reach * reach) return true;
            }
        return false;
    }

    void Apply(int f, float[,] c)
    {
        var max = f == 0 ? thumbCurl : fingerCurl;
        for (int k = 0; k < Joints; k++)
        {
            var spread = k == 0 ? Quaternion.AngleAxis(_spread[f] * _close, _backAxis[f]) : Quaternion.identity;
            _bones[f, k].localRotation = _bind[f, k] * spread * Quaternion.AngleAxis(c[f, k] * max[k], _axis[f, k]);
        }
    }

    /// <summary>바인드 자세 첫 마디 방향(손바닥 면에 투영, 월드).</summary>
    Vector3 Dir(int f, Vector3 back) => Vector3.ProjectOnPlane(_bones[f, 1].position - _bones[f, 0].position, back);

    static Transform Deep(Transform t, string name)
    {
        if (t.name == name) return t;
        foreach (Transform c in t)
        {
            var found = Deep(c, name);
            if (found) return found;
        }
        return null;
    }
}
