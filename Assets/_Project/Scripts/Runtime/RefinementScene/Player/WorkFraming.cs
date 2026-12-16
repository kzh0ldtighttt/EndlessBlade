using System.Collections;
using UnityEngine;

/// <summary>작업 모드 화면. 플레이어는 선 자리에 두고 작업 대상을 바라보며 화각만 좁혀 확대한다.
/// 끝나면 들어오기 전 시선·화각으로 되돌린다.</summary>
public class WorkFraming : MonoBehaviour
{
    [SerializeField] Camera view;
    [SerializeField] PlayerRig player;
    [SerializeField, Min(0.05f)] float seconds = 0.45f;

    Vector2 _freeGaze;
    float _freeFov;

    public IEnumerator Enter(Vector3 target, float fov)
    {
        _freeGaze = player.Gaze;
        _freeFov = view.fieldOfView;
        return Blend(player.GazeAt(target), fov);
    }

    public IEnumerator Exit() => Blend(_freeGaze, _freeFov);

    IEnumerator Blend(Vector2 gaze, float fov)
    {
        var fromGaze = player.Gaze;
        float fromFov = view.fieldOfView;
        for (float t = 0f; t < 1f;)
        {
            t = Mathf.Min(1f, t + Time.deltaTime / seconds);
            float s = t * t * (3f - 2f * t);
            player.Face(new Vector2(Mathf.LerpAngle(fromGaze.x, gaze.x, s), Mathf.Lerp(fromGaze.y, gaze.y, s)));
            view.fieldOfView = Mathf.Lerp(fromFov, fov, s);
            if (t < 1f) yield return null;
        }
    }
}
