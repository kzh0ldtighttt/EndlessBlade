using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>1인칭 검 조작(이 오브젝트 = 손잡이, 카메라의 자식).
/// 스와이프: 손잡이가 손가락 경로를 따라가고, 검은 손잡이를 축으로 움직이는 방향으로 기울며 휘둘러진다.
/// 탭: 손잡이가 누른 곳으로 가며 그 방향으로 찌르고 돌아온다. 손을 떼면 기본 자세로 돌아온다.</summary>
public class SwordSwing : MonoBehaviour
{
    [SerializeField] Camera cam;
    [Header("기본 자세 (카메라 로컬)")]
    [Tooltip("손잡이 위치. 기본값은 1080x1920에서 칼끝이 화면 가로 75%(왼쪽:오른쪽 3:1)에 오도록 계산한 값")]
    [SerializeField] Vector3 restPosition = new Vector3(-0.136f, -0.42f, 0.9f);
    [Tooltip("칼끝 방향. x가 클수록 화면에서 / 로 더 눕는다")]
    [SerializeField] Vector3 restBladeDir = new Vector3(0.7f, 0.75f, 1f);
    [Tooltip("칼날 축 기준 회전(도). 0 = 검 면이 화면을 향함, 90 = 날이 위(검 면은 옆)")]
    [SerializeField, Range(-180f, 180f)] float rollAngle = 85f;
    [Header("입력")]
    [Tooltip("이만큼(px) 움직이면 스와이프, 그 전에 떼면 탭")]
    [SerializeField] float dragThreshold = 25f;
    [SerializeField] float tapMaxTime = 0.3f;
    [Header("휘두르기")]
    [Tooltip("손잡이가 손가락을 따라가는 빠르기")]
    [SerializeField] float followSharpness = 25f;
    [Tooltip("움직이는 방향으로 칼끝이 기우는 정도")]
    [SerializeField] float lean = 1.6f;
    [Tooltip("이 속도(카메라 로컬 m/s)에서 가장 많이 기움")]
    [SerializeField] float fullLeanSpeed = 2f;
    [SerializeField] float rotateSharpness = 16f;
    [Tooltip("손을 뗀 뒤 기본 자세로 돌아오는 빠르기")]
    [SerializeField] float returnSharpness = 7f;
    [Header("찌르기")]
    [Tooltip("찌를 때 칼날 방향(카메라 로컬). 정면(0,0,1)에 가까울수록 칼날이 시선과 겹쳐 짧게 보인다")]
    [SerializeField] Vector3 thrustBladeDir = new Vector3(0f, 0.35f, 1f);
    [Tooltip("칼날 방향으로 뻗는 거리")]
    [SerializeField] float thrustDistance = 0.7f;
    [SerializeField, Min(0.05f)] float thrustTime = 0.4f;

    enum Mode { Rest, Pending, Swing, Thrust }
    Mode _mode;
    Vector2 _pressPos;
    float _pressTime, _thrustT;
    Vector3 _target, _vel, _thrustFrom, _thrustPoint, _thrustDir;   // 찌르기: 출발점, 손잡이가 갈 곳(누른 곳), 뻗는 방향
    Quaternion _thrustFromRot, _thrustRot;

    void Start()
    {
        transform.localPosition = restPosition;
        transform.localRotation = SwingMath.Orient(restBladeDir.normalized, rollAngle);
    }

    void Update()
    {
        var p = Pointer.current;
        if (p != null)
        {
            var pos = p.position.ReadValue();
            if (p.press.wasPressedThisFrame) Press(pos);
            else if (p.press.isPressed) Drag(pos);
            if (p.press.wasReleasedThisFrame) Release();
        }
        Animate(Time.deltaTime);
    }

    public void Press(Vector2 screen)
    {
        if (_mode == Mode.Thrust) return;
        _mode = Mode.Pending;
        _pressPos = screen;
        _pressTime = Time.unscaledTime;
    }

    public void Drag(Vector2 screen)
    {
        if (_mode == Mode.Pending && (screen - _pressPos).sqrMagnitude > dragThreshold * dragThreshold) _mode = Mode.Swing;
        if (_mode == Mode.Swing) _target = ToGripPlane(screen);
    }

    public void Release()
    {
        if (_mode == Mode.Pending && Time.unscaledTime - _pressTime <= tapMaxTime) StartThrust(_pressPos);
        else if (_mode != Mode.Thrust) _mode = Mode.Rest;
    }

    void StartThrust(Vector2 screen)
    {
        _mode = Mode.Thrust;
        _thrustT = 0f;
        _thrustFrom = transform.localPosition;
        _thrustFromRot = transform.localRotation;
        _thrustPoint = ToGripPlane(screen);
        _thrustDir = thrustBladeDir.normalized;   // 손잡이는 누른 곳으로, 검은 칼날 방향으로 뻗는다
        _thrustRot = SwingMath.Orient(_thrustDir, rollAngle);
        _vel = Vector3.zero;
    }

    void Animate(float dt)
    {
        if (_mode == Mode.Thrust)
        {
            _thrustT += dt / thrustTime;
            float k = SwingMath.Thrust(_thrustT);
            transform.localPosition = Vector3.Lerp(_thrustFrom, _thrustPoint, k) + _thrustDir * (thrustDistance * k);
            transform.localRotation = Quaternion.Slerp(_thrustFromRot, _thrustRot, Mathf.Clamp01(k * 1.5f));
            if (_thrustT >= 1f) _mode = Mode.Rest;
            return;
        }
        bool swinging = _mode == Mode.Swing;
        var prev = transform.localPosition;
        var pos = Vector3.Lerp(prev, swinging ? _target : restPosition, 1f - Mathf.Exp(-(swinging ? followSharpness : returnSharpness) * dt));
        if (dt > 0f) _vel = Vector3.Lerp(_vel, (pos - prev) / dt, 1f - Mathf.Exp(-rotateSharpness * dt));
        transform.localPosition = pos;
        // 휘두르는 중에만 움직임 방향으로 기울인다(손을 뗀 뒤 돌아올 때는 기울이지 않고 기본 자세로).
        var dir = swinging ? SwingMath.BladeDir(restBladeDir, _vel, lean, fullLeanSpeed) : restBladeDir.normalized;
        var want = SwingMath.Orient(dir, rollAngle);
        transform.localRotation = Quaternion.Slerp(transform.localRotation, want, 1f - Mathf.Exp(-rotateSharpness * dt));
    }

    // 화면 좌표 → 손잡이 기본 깊이(카메라 로컬 z) 평면 위의 점
    Vector3 ToGripPlane(Vector2 screen)
    {
        var ray = cam.ScreenPointToRay(screen);
        var o = cam.transform.InverseTransformPoint(ray.origin);
        var d = cam.transform.InverseTransformDirection(ray.direction);
        return o + d * ((restPosition.z - o.z) / Mathf.Max(1e-4f, d.z));
    }
}
