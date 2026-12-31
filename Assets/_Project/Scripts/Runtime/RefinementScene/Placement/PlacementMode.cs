using UnityEngine;

/// <summary>설비 배치 모드: 조준한 바닥에 미리보기를 띄우고 휠로 돌려, 놓을 수 있는 자리에서만 확정한다. 확정하기 전에는 실제 설비도 저장값도 바꾸지 않는다.
/// 입력 장치는 모르고 DesktopControls가 Drive로 넘긴다. 판정·이동·저장은 RoomLayout.</summary>
public class PlacementMode : MonoBehaviour
{
    [SerializeField] RoomLayout layout;
    [SerializeField] WorkMode work;
    [SerializeField] ForgingController forging;
    [Tooltip("미리보기 재질(숫돌 폭 편집과 같은 파란 반투명)")]
    [SerializeField] Material previewMaterial;
    [Tooltip("놓을 수 없는 자리의 미리보기 색")]
    [SerializeField] Color blockedColor = new Color(1f, 0.25f, 0.2f, 0.45f);
    [Tooltip("미리보기를 놓을 수 있는 가장 먼 거리(m)")]
    [SerializeField, Min(0.5f)] float maxDistance = 4f;
    [Tooltip("휠 한 칸에 도는 각도(도)")]
    [SerializeField, Range(1f, 90f)] float turnStep = 15f;
    [Tooltip("확정한 자리에서 나는 소리(환경설정 볼륨은 SfxVolume이 곱함)")]
    [SerializeField] AudioSource sfx;
    [SerializeField] AudioClip thud;
    [SerializeField, Range(0f, 1f)] float thudVolume = 0.9f;
    [Tooltip("휠로 돌릴 때(숫돌 폭 조절과 같은 눈금 소리)")]
    [SerializeField] AudioClip tick;
    [SerializeField, Range(0f, 1f)] float tickVolume = 0.5f;

    const float RecheckSeconds = 0.2f;   // 가만히 있어도 조수가 걸어 들어올 수 있음
    PlacementGhost _ghost;
    PlaceableProp _prop;
    Pose _pose;
    float _yaw, _recheck;
    bool _ok;

    public bool Active => _prop;

    void Awake() => _ghost = new PlacementGhost(previewMaterial, blockedColor);
    void OnDestroy() => _ghost.Dispose();

    /// <summary>조준한 설비를 지금 옮길 수 있으면 그 설비(아니면 null).</summary>
    public PlaceableProp Candidate(AimSelector aim)
    {
        var prop = Active || work.Working || work.Busy || forging.InFire ? null : layout.Find(aim.Nearest, aim.Ray, aim.NearestDistance);
        return prop && !prop.InUse ? prop : null;
    }

    public void Begin(PlaceableProp prop)
    {
        _prop = prop;
        _pose = prop.Pose;
        _yaw = _pose.rotation.eulerAngles.y;
        _recheck = 0f;
        _ghost.Show(prop);
    }

    /// <summary>배치 중 매 프레임: ray = 화면 중앙, notches = 휠 칸(+ = 위). 놓을 수 없는 자리에서 확정하려 했으면 false.</summary>
    public bool Drive(Ray ray, float notches, bool confirm, bool cancel)
    {
        if (cancel) { End(); return true; }
        float yaw = Mathf.Repeat(_yaw + notches * turnStep, 360f);
        bool turned = yaw != _yaw;
        _yaw = yaw;
        var pose = new Pose(Floor(ray), Quaternion.Euler(0f, _yaw, 0f));
        _recheck -= Time.deltaTime;
        if (_recheck <= 0f || pose != _pose)
        {
            _pose = pose;
            _ok = layout.CanPlace(_prop, pose);
            _recheck = RecheckSeconds;
            _ghost.Set(pose, _ok);
        }
        if (!confirm)
        {
            if (turned) Play(tick, tickVolume);
            return true;
        }
        if (!layout.Place(_prop, _pose)) return false;
        Play(thud, thudVolume);
        End();
        return true;
    }

    void Play(AudioClip clip, float volume)
    {
        sfx.transform.position = _pose.position;
        sfx.PlayOneShot(clip, volume);
    }

    void End()
    {
        _prop = null;
        _ghost.Hide();
    }

    /// <summary>광선이 닿는 바닥 점. 너무 멀거나 바닥을 보지 않으면 그 방향으로 가장 먼 자리.</summary>
    Vector3 Floor(Ray ray)
    {
        float y = _prop.Pose.position.y;
        var flat = new Vector3(ray.direction.x, 0f, ray.direction.z);
        float reach = maxDistance;
        if (ray.direction.y < -1e-4f) reach = Mathf.Min(reach, (y - ray.origin.y) / ray.direction.y * flat.magnitude);
        var p = ray.origin + flat.normalized * reach;
        p.y = y;
        return p;
    }
}
