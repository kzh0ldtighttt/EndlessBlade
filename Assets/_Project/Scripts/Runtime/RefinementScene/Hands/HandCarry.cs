using System.Collections;
using UnityEngine;

/// <summary>빈손(오른손)으로 식은 광석·칼날을 집어 들고 다닌다. 집게에 물린 재료는 TongsRig가 맡는다.
/// 짧은 광석은 카메라 기준, 긴 소재·칼날은 몸(수평 방향) 기준 자세로 들어 고개를 숙여도 바닥·소품을 찌르지 않는다.</summary>
[DefaultExecutionOrder(100)]
public class HandCarry : MonoBehaviour
{
    [SerializeField] HandReach hand;
    [Tooltip("1인칭 카메라")]
    [SerializeField] Transform viewer;
    [Tooltip("광석을 들 때 쥔 점의 카메라 기준 위치(m)·회전(도)")]
    [SerializeField] Vector3 orePosition = new Vector3(0.16f, -0.2f, 0.5f);
    [SerializeField] Vector3 oreEuler = new Vector3(-50f, -80f, 0f);
    [Tooltip("긴 소재·칼날을 들 때 쥔 점의 몸 기준 위치(m)·회전(도, +z = 칼끝)")]
    [SerializeField] Vector3 bladePosition = new Vector3(0.28f, -0.35f, 0.5f);
    [SerializeField] Vector3 bladeEuler = new Vector3(-50f, -25f, 0f);
    [Tooltip("긴 소재에서 뿌리 쪽 끝부터 쥐는 점까지(m)")]
    [SerializeField, Min(0f)] float holdInset = 0.08f;
    [Tooltip("손가락으로 감싸는 재료 반지름 범위(m)")]
    [SerializeField] Vector2 gripRadius = new Vector2(0.012f, 0.045f);
    [SerializeField, Min(0.05f)] float moveSeconds = 0.5f;

    OreView _ore;
    Transform _grip;   // 재료 위의 쥐는 점
    Pose _from;
    float _blend;
    bool _lifted;

    public bool Holding => _ore;

    public IEnumerator Take(OreView ore)
    {
        _ore = ore;
        if (!_grip) _grip = new GameObject("HandGrip").transform;
        _grip.SetParent(ore.transform, false);
        _grip.localPosition = ore.HoldLocal(holdInset);
        yield return hand.Grab(_grip, Vector3.forward, Mathf.Clamp(ore.HoldThickness * 0.5f, gripRadius.x, gripRadius.y));
        _from = new Pose(ore.transform.position, ore.transform.rotation);
        _blend = 0f;
        _lifted = true;
        while (_blend < 1f) yield return null;
    }

    /// <summary>지정한 자리에 내려놓고 손을 뗀다.</summary>
    public IEnumerator Put(Pose rest)
    {
        _lifted = false;
        yield return PoseTween.Move(_ore.transform, rest.position, rest.rotation, moveSeconds, 0.1f);
        yield return hand.Release();
        _ore = null;
    }

    void LateUpdate()
    {
        if (!_lifted) return;
        bool isLong = _ore.Length > 0.3f;
        var basis = isLong ? Quaternion.Euler(0f, viewer.eulerAngles.y, 0f) : viewer.rotation;
        var rotation = basis * Quaternion.Euler(isLong ? bladeEuler : oreEuler);
        var t = _ore.transform;
        var position = viewer.position + basis * (isLong ? bladePosition : orePosition) - rotation * Vector3.Scale(_grip.localPosition, t.lossyScale);
        if (_blend < 1f)
        {
            _blend = Mathf.Min(1f, _blend + Time.deltaTime / moveSeconds);
            float s = _blend * _blend * (3f - 2f * _blend);
            position = Vector3.Lerp(_from.position, position, s);
            rotation = Quaternion.Slerp(_from.rotation, rotation, s);
        }
        t.SetPositionAndRotation(position, rotation);
    }

    /// <summary>감상하는 동안 손과 재료를 따라 움직이지 않게 멈춘다.</summary>
    public void Freeze(bool frozen)
    {
        enabled = !frozen;
        hand.enabled = !frozen;
    }
}
