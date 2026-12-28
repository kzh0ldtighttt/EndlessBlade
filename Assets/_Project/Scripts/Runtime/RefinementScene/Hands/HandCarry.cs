using System.Collections;
using UnityEngine;

/// <summary>빈손(오른손)으로 식은 광석·칼날을 집어 들고 다닌다. 집게에 물린 재료는 TongsRig가 맡는다.
/// 손목은 무엇을 들든 같은 자리(카메라 기준)이고, 쥔 뒤에는 손과 재료가 한 몸으로 움직인다.
/// 긴 소재·칼날은 몸(수평 방향) 기준 각도로 세워 고개를 숙여도 바닥·소품을 찌르지 않는다.</summary>
[DefaultExecutionOrder(100)]
public class HandCarry : MonoBehaviour
{
    [SerializeField] HandReach hand;
    [Tooltip("1인칭 카메라")]
    [SerializeField] Transform viewer;
    [Tooltip("재료를 들고 다닐 때 손목의 카메라 기준 위치(m). 광석·긴 소재·칼날 모두 같음")]
    [SerializeField] Vector3 wristPosition = new Vector3(0.212f, -0.169f, 0.422f);
    [Tooltip("광석을 쥐는 위치(m): 0 = 광석 중앙, + = 손이 엄지 쪽으로. 플레이 중에 바꿔도 바로 반영됨")]
    [SerializeField] float oreGripShift;
    [Tooltip("긴 소재·칼날을 쥐는 손 각도를 정하는 쥔 점(몸 기준, m). 이 자리에서 손목이 팔꿈치를 향하는 각도로 쥠. 실제로 드는 위치는 wristPosition")]
    [SerializeField] Vector3 bladePosition = new Vector3(0.28f, -0.35f, 0.5f);
    [Tooltip("긴 소재·칼날을 들 때 몸 기준 회전(도, +z = 칼끝)")]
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
        bool compact = !ore.IsLong;
        _grip.SetLocalPositionAndRotation(GripLocal(ore), Quaternion.identity);
        // 덩어리는 폭과 두께를 가로질러 비스듬히 감싼다.
        float radius = compact ? (ore.Width + ore.HoldThickness) * 0.25f : ore.HoldThickness * 0.5f;
        if (ore.TryHandle(out var def, out var handle)) radius = def.gripRadius * handle.lossyScale.x;   // 손잡이 굵기대로 감쌈
        yield return hand.Grab(_grip, Mathf.Clamp(radius, gripRadius.x, gripRadius.y), compact ? (Pose?)null : new Pose(bladePosition, Quaternion.Euler(bladeEuler)));
        _from = new Pose(_grip.position, ore.transform.rotation);
        _blend = 0f;
        _lifted = true;
        while (_blend < 1f) yield return null;
    }

    /// <summary>손이 쥐는 점(재료 로컬). 손잡이가 달린 검은 손잡이의 쥐는 부분(집을 때·들고 다닐 때·닿는 거리 모두 같은 점).</summary>
    public Vector3 GripLocal(OreView ore) => ore.TryHandle(out var def, out var handle) ? ore.transform.InverseTransformPoint(handle.TransformPoint(def.grip))
        : ore.IsLong ? ore.HoldLocal(holdInset) : ore.HoldLocal(ore.Length * 0.5f) + Vector3.forward * oreGripShift;

    /// <summary>지정한 자리에 내려놓고 손을 뗀다.</summary>
    public IEnumerator Put(Pose rest)
    {
        _lifted = false;
        yield return PoseTween.Move(_ore.transform, rest.position, rest.rotation, moveSeconds, 0.1f);
        yield return hand.Release();
        _ore = null;
    }

    /// <summary>든 재료를 그 자리에 둔 채 손만 뗀다(집게가 이미 문 뒤 넘겨줄 때).</summary>
    public IEnumerator LetGo()
    {
        _lifted = false;
        _ore = null;
        yield return hand.Release();
    }

    /// <summary>손을 펴서 든 재료를 놓는다. 손은 그 자리에서 빈손으로 돌아오고, 재료가 떨어지는 움직임은 부르는 쪽이 맡는다.</summary>
    public IEnumerator Drop()
    {
        _lifted = false;
        _ore = null;
        yield return hand.Release(still: true);
    }

    void LateUpdate()
    {
        if (!_lifted) return;
        var rotation = _ore.IsLong ? Quaternion.Euler(0f, viewer.eulerAngles.y, 0f) * Quaternion.Euler(bladeEuler) : hand.OreRotation * Quaternion.Inverse(hand.InHand);
        var point = viewer.TransformPoint(wristPosition) + hand.WristToGrip(rotation * hand.InHand);
        _grip.localPosition = GripLocal(_ore);
        if (_blend < 1f)
        {
            _blend = Mathf.Min(1f, _blend + Time.deltaTime / moveSeconds);
            float s = _blend * _blend * (3f - 2f * _blend);
            point = Vector3.Lerp(_from.position, point, s);
            rotation = Quaternion.Slerp(_from.rotation, rotation, s);
        }
        // 회전하는 메시 원점 대신 손이 닿은 점을 직선으로 옮긴다.
        var t = _ore.transform;
        t.SetPositionAndRotation(point - rotation * Vector3.Scale(_grip.localPosition, t.lossyScale), rotation);
    }
}
