using UnityEngine;

/// <summary>손에 쥔 검의 기본 자세(이 오브젝트 = 손잡이, 카메라의 자식). 화면 비율·화면에 보이는 각도로 정해서 화면 비가 달라도 보이는 자리가 같다.
/// 에디터에서는 값을 바꾸면 바로 적용되고, 플레이 중에는 SwordSwing이 이 자세를 기준으로 움직인다.</summary>
[ExecuteAlways]
public class SwordRestPose : MonoBehaviour
{
    [SerializeField] Camera cam;
    [Tooltip("손잡이 중앙의 화면 위치 비율 (0,0 = 왼쪽 아래, 1,1 = 오른쪽 위)")]
    [SerializeField] Vector2 handleOnScreen = new Vector2(0.75f, 0.1f);
    [Tooltip("카메라에서 손잡이까지 거리(m)")]
    [SerializeField, Min(0.1f)] float depth = 0.9f;
    [Tooltip("화면에 보이는 검 기울기(도). 0 = 세로, + = / 방향, - = \\ 방향")]
    [SerializeField, Range(-80f, 80f)] float screenTilt = 30f;
    [Tooltip("칼끝을 정면에서 위로 든 각도(도). 클수록 곧게 서고, 작을수록 화면 안쪽을 향한다")]
    [SerializeField, Range(5f, 85f)] float lift = 37f;
    [Tooltip("칼날 축 기준 회전(도). 0 = 검 면이 화면을 향함, 90 = 날이 위(검 면은 옆)")]
    [SerializeField, Range(-180f, 180f)] float rollAngle = 95f;

    public float Roll => rollAngle;

    /// <summary>손잡이 위치(카메라 로컬).</summary>
    public Vector3 Position
    {
        get
        {
            float h = depth * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            return new Vector3((handleOnScreen.x - 0.5f) * 2f * h * cam.aspect, (handleOnScreen.y - 0.5f) * 2f * h, depth);
        }
    }

    public Vector3 BladeDir => SwingMath.ScreenTiltDir(Position, screenTilt, lift);
    public Quaternion Rotation => SwingMath.Orient(BladeDir, rollAngle);

    public void Apply()
    {
        transform.localPosition = Position;
        transform.localRotation = Rotation;
    }

    void Update()
    {
        if (!Application.isPlaying && cam) Apply();   // 게임 화면 비가 바뀌어도 에디터에서 맞춰 보이게
    }

#if UNITY_EDITOR
    // 인스펙터 값을 바꾸면 바로 적용(OnValidate 안에서 Transform을 바꾸면 경고가 날 수 있어 한 틱 미룬다)
    void OnValidate() => UnityEditor.EditorApplication.delayCall += () => { if (this && cam && !Application.isPlaying) Apply(); };
#endif
}
