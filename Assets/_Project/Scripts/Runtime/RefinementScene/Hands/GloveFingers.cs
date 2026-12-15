using UnityEngine;

/// <summary>장갑 손가락(뼈 이름: thumb/index/middle/ring/pinky + 1~3, 끝점 _tip). 굽힘 0 = 편 손, 1 = 마디별 최대 각도.
/// Grip: 손잡이 원기둥(축 위 한 점·축 방향·반지름)을 뿌리 마디부터 차례로 굽혀 감싼다(각 마디는 그 마디부터 끝까지가 손잡이에 닿으면 멈춤). 한 번 계산하고 closeSeconds 동안 오므린다.
/// 굽힘 축은 바인드 자세의 손등 방향 × 마디 방향으로 구한다(블렌더 뼈 roll과 무관, 양수 = 손바닥 쪽).</summary>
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
    [Tooltip("펴거나 오므리는 시간(초)")]
    [SerializeField, Min(0.01f)] float closeSeconds = 0.15f;

    readonly Transform[,] _bones = new Transform[Fingers, Joints + 1];
    readonly Quaternion[,] _bind = new Quaternion[Fingers, Joints];
    readonly Vector3[,] _axis = new Vector3[Fingers, Joints];
    readonly float[,] _curl = new float[Fingers, Joints], _target = new float[Fingers, Joints];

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
        }
        PalmLocal = palm;
        ThumbLocal = Vector3.right * Mathf.Sign(transform.InverseTransformPoint(_bones[0, 0].position).x);
        FingerLocal = Vector3.ProjectOnPlane(Vector3.ProjectOnPlane(palm - transform.InverseTransformPoint(Deep(transform, "hand").position), BackLocal), ThumbLocal).normalized;
    }

    public void Open()
    {
        System.Array.Clear(_target, 0, _target.Length);
        Moving = true;
    }

    /// <summary>축이 axis이고 point를 지나는 반지름 radius 원기둥을 감싸 쥔다.</summary>
    public void Grip(Vector3 point, Vector3 axis, float radius)
    {
        axis.Normalize();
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
        Moving = true;
    }

    void Update()
    {
        if (!Moving) return;
        bool moving = false;
        float step = Time.deltaTime / closeSeconds;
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
        for (int k = 0; k < Joints; k++) _bones[f, k].localRotation = _bind[f, k] * Quaternion.AngleAxis(c[f, k] * max[k], _axis[f, k]);
    }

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
