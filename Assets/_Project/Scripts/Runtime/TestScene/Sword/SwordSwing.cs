using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>1인칭 검 조작(이 오브젝트 = 손잡이, 카메라의 자식). 기본 자세는 SwordRestPose.
/// 스와이프: 칼날 위 한 점(bladePoint)이 손가락 경로를 지나고, 검은 움직이는 방향으로 기울며 휘둘러진다.
/// 탭: 그 점이 누른 곳으로 가며 찌르고 돌아온다. 손을 떼면 기본 자세로 돌아온다.</summary>
[RequireComponent(typeof(SwordRestPose))]
public class SwordSwing : MonoBehaviour
{
    [SerializeField] Camera cam;
    [SerializeField] HeldSword sword;
    [Tooltip("손가락 경로를 지나는 칼날 위 지점 (0 = 칼날 시작(가드 쪽), 1 = 칼끝)")]
    [SerializeField, Range(0f, 1f)] float bladePoint = 2f / 3f;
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
    Vector3 _target, _vel, _thrustFrom, _thrustPoint, _thrustDir;   // 찌르기: 출발점, 손잡이가 갈 곳, 뻗는 방향
    Vector3 _offset, _point;   // 손잡이 → 칼날 지점(손잡이 로컬), 휘두르는 중 칼날 지점 위치(카메라 로컬)
    Quaternion _thrustFromRot, _thrustRot;
    SwordRestPose _rest;

    void Start()
    {
        _rest = GetComponent<SwordRestPose>();
        _rest.Apply();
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
        _offset = sword ? sword.BladePoint(bladePoint) : Vector3.zero;
    }

    public void Drag(Vector2 screen)
    {
        if (_mode == Mode.Pending && (screen - _pressPos).sqrMagnitude > dragThreshold * dragThreshold)
        {
            _mode = Mode.Swing;
            _point = transform.localPosition + transform.localRotation * _offset;
            _vel = Vector3.zero;
        }
        if (_mode == Mode.Swing) _target = ToFingerPlane(screen);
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
        _thrustDir = thrustBladeDir.normalized;   // 칼날 지점은 누른 곳으로, 검은 칼날 방향으로 뻗는다
        _thrustRot = SwingMath.Orient(_thrustDir, _rest.Roll);
        _thrustPoint = ToFingerPlane(screen) - _thrustRot * _offset;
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
        if (swinging)
        {
            // 기울기는 칼날 지점(손가락)의 속도로 정한다. 손잡이 속도로 정하면 기울기↔손잡이 위치가 서로 키워 검이 날아간다.
            var prev = _point;
            _point = Vector3.Lerp(_point, _target, 1f - Mathf.Exp(-followSharpness * dt));
            if (dt > 0f) _vel = Vector3.Lerp(_vel, (_point - prev) / dt, 1f - Mathf.Exp(-rotateSharpness * dt));
        }
        // 휘두르는 중에만 움직임 방향으로 기울인다(손을 뗀 뒤 돌아올 때는 기울이지 않고 기본 자세로).
        var restDir = _rest.BladeDir;
        var dir = swinging ? SwingMath.BladeDir(restDir, _vel, lean, fullLeanSpeed) : restDir;
        var rot = Quaternion.Slerp(transform.localRotation, SwingMath.Orient(dir, _rest.Roll), 1f - Mathf.Exp(-rotateSharpness * dt));
        transform.localRotation = rot;
        transform.localPosition = swinging
            ? _point - rot * _offset   // 칼날 지점이 손가락 경로 위에 오도록 손잡이를 놓는다
            : Vector3.Lerp(transform.localPosition, _rest.Position, 1f - Mathf.Exp(-returnSharpness * dt));
    }

    // 화면 좌표 → 기본 자세에서 칼날 지점이 있는 깊이(카메라 로컬 z) 평면 위의 점
    Vector3 ToFingerPlane(Vector2 screen)
    {
        float z = _rest.Position.z + (_rest.Rotation * _offset).z;
        var ray = cam.ScreenPointToRay(screen);
        var o = cam.transform.InverseTransformPoint(ray.origin);
        var d = cam.transform.InverseTransformDirection(ray.direction);
        return o + d * ((z - o.z) / Mathf.Max(1e-4f, d.z));
    }
}
