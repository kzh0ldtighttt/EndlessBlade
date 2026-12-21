using System.Collections;
using UnityEngine;

/// <summary>작업 모드 화면. 작업 대상을 바라보며 화각만 좁혀 확대한다. 설 자리(spot)를 주면 그 자리·방향으로 짧게 옮겨 서며 함께 맞춘다.
/// 끝나면 들어오기 전 시선·화각으로 되돌린다(선 자리는 그대로).</summary>
public class WorkFraming : MonoBehaviour
{
    [SerializeField] Camera view;
    [SerializeField] PlayerRig player;
    [SerializeField, Min(0.05f)] float seconds = 0.45f;

    /// <summary>마지막 Enter가 자리로 옮기는 도중 조수에 막혀 취소됨(시선·화각은 그 자리에서 멈춤, 호출한 쪽이 Exit로 되돌림).</summary>
    public bool Cancelled { get; private set; }
    /// <summary>마지막 Enter가 옮겨 설 자리(발 위치, 없으면 선 자리 그대로라 null). 조수 구경 자리 계산이 쓴다.</summary>
    public Vector3? Destination { get; private set; }

    Vector2 _freeGaze;
    float _freeFov;

    /// <param name="spot">옮겨 설 자리와 몸 방향(없으면 선 자리 그대로)</param>
    public IEnumerator Enter(Vector3 target, float fov, Pose? spot = null)
    {
        Cancelled = false;
        Destination = spot?.position;
        _freeGaze = player.Gaze;
        _freeFov = view.fieldOfView;
        if (spot is Pose s)
        {
            var gaze = player.GazeFrom(s.position, target);
            gaze.x = s.rotation.eulerAngles.y;   // 몸 방향은 자리에서 정한 대로, 위아래만 대상을 봄
            return Blend(gaze, fov, s.position);
        }
        return Blend(player.GazeAt(target), fov, null);
    }

    public IEnumerator Exit()
    {
        player.RecenterLook();   // 작업 중 둘러본 시점도 함께 되돌림
        return Blend(_freeGaze, _freeFov, null);
    }

    IEnumerator Blend(Vector2 gaze, float fov, Vector3? feet)
    {
        var fromGaze = player.Gaze;
        float fromFov = view.fieldOfView;
        var fromFeet = player.transform.position;
        for (float t = 0f; t < 1f;)
        {
            t = Mathf.Min(1f, t + Time.deltaTime / seconds);
            float s = t * t * (3f - 2f * t);
            if (feet is Vector3 to)
            {
                var next = Vector3.Lerp(fromFeet, to, s);
                if (player.Blocked(player.transform.position, next)) { Cancelled = true; yield break; }   // 조수를 통과하지 않고 진입 취소
                player.transform.position = next;
            }
            player.Face(new Vector2(Mathf.LerpAngle(fromGaze.x, gaze.x, s), Mathf.Lerp(fromGaze.y, gaze.y, s)));
            view.fieldOfView = Mathf.Lerp(fromFov, fov, s);
            if (t < 1f) yield return null;
        }
    }
}
