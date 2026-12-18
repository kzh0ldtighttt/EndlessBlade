using UnityEngine;

/// <summary>조수 메롱: 배회 중 서 있을 때 checkInterval마다 한 번, 플레이어가 안 보고 있으면 chance 확률로 플레이어 쪽을 보고 메롱한다.
/// 보인 순간부터 2~5초(안 보이면 unseenSeconds) 뒤 끝나고(TeaseTimer), 플레이어에게서 멀어지는 쪽 NavMesh 위 지점으로 기본 속도의 fleeSpeed배로 짧게 달아났다가 배회로 돌아간다.
/// 보임 = 표정 판이 카메라 시야각 안, 앞면이 카메라 쪽, 사이에 가리는 물체 없음. 구경·볼 꼬집기 중엔 하지 않고 하던 메롱도 접는다.</summary>
public class AssistantTease : MonoBehaviour
{
    [SerializeField] AssistantWalker walker;
    [SerializeField] AssistantFace face;
    [SerializeField] AssistantWatch watch;
    [SerializeField] AssistantPinch pinch;
    [Tooltip("1인칭 카메라")]
    [SerializeField] Camera view;
    [SerializeField] Texture2D tongue;
    [Tooltip("메롱을 할지 판정하는 간격(초, 배회 중 서 있을 때만)")]
    [SerializeField, Min(0.2f)] float checkInterval = 3f;
    [Tooltip("판정마다 메롱을 시작할 확률")]
    [SerializeField, Range(0f, 1f)] float chance = 0.15f;
    [Tooltip("보인 뒤 유지 시간(초, 최소·최대)")]
    [SerializeField] Vector2 seenHold = new Vector2(2f, 5f);
    [Tooltip("아무도 안 볼 때 메롱이 끝나는 시간(초)")]
    [SerializeField, Min(0.5f)] float unseenSeconds = 4f;
    [Tooltip("이 각도(도, 화면 가운데 기준) 안에 얼굴이 있으면 보고 있는 것")]
    [SerializeField, Range(5f, 60f)] float viewAngle = 28f;
    [Tooltip("달아나는 거리(m)·속도 배율")]
    [SerializeField, Min(0.2f)] float fleeDistance = 1f;
    [SerializeField, Min(1f)] float fleeSpeed = 1.3f;

    readonly System.Random _rng = new System.Random();
    TeaseTimer _timer;
    float _next;
    bool _fleeing;

    public bool Teasing => _timer.Active;
    public bool Fleeing => _fleeing;
    public TeaseTimer Timer => _timer;

    void Awake()
    {
        _timer = new TeaseTimer(seenHold, unseenSeconds, _rng);
        _next = checkInterval;
    }

    void Update()
    {
        if (watch.Watching || pinch.Running)
        {
            if (_timer.Active) { _timer.Cancel(); face.ClearOverride(); }
            _fleeing = false;
            return;
        }
        if (_timer.Active) { if (_timer.Tick(Time.deltaTime, Visible())) End(); return; }
        if (_fleeing) { if (!walker.Traveling) { _fleeing = false; walker.Resume(); } return; }
        if (!walker.Idle) { _next = checkInterval; return; }
        if ((_next -= Time.deltaTime) > 0f) return;
        _next = checkInterval;
        if (Looking() || _rng.NextDouble() >= chance) return;   // 등을 보이고 있어도 쳐다보고 있으면 시작하지 않음
        walker.Hold(view.transform.position);
        face.Override(tongue, face.Size, Vector2.zero);
        _timer.Begin();
    }

    void End()
    {
        face.ClearOverride();
        _fleeing = Flee();
        if (!_fleeing) walker.Resume();
    }

    /// <summary>플레이어 반대쪽부터 좌우로 넓혀 가며 막힘 없이 갈 수 있는 지점을 찾아 달아난다.</summary>
    bool Flee()
    {
        var away = walker.Feet - view.transform.position;
        away.y = 0f;
        if (away.sqrMagnitude < 1e-4f) away = -view.transform.forward;
        away.Normalize();
        for (int i = 0; i < 7; i++)
        {
            float angle = (i + 1) / 2 * 30f * (i % 2 == 0 ? 1f : -1f);
            var target = walker.Feet + Quaternion.Euler(0f, angle, 0f) * away * fleeDistance;
            if (!UnityEngine.AI.NavMesh.Raycast(walker.Feet, target, out _, UnityEngine.AI.NavMesh.AllAreas) && walker.TravelTo(target, fleeSpeed, null)) return true;
        }
        return false;
    }

    /// <summary>메롱을 발견함: 쳐다보고 있고 앞면(-z)이 카메라 쪽이라 얼굴이 보임.</summary>
    bool Visible() => Looking() && Vector3.Dot(-walker.Card.forward, view.transform.position - face.Center) > 0f;

    /// <summary>조수 쪽을 쳐다봄: 얼굴이 시야각 안이고 사이에 가리는 물체가 없음(판 방향과 무관).</summary>
    bool Looking()
    {
        var eye = view.transform.position;
        var at = face.Center;
        if (Vector3.Angle(view.transform.forward, at - eye) > viewAngle) return false;
        return !Physics.Linecast(eye, at, out var hit, ~0, QueryTriggerInteraction.Ignore) || hit.transform.IsChildOf(walker.transform);
    }
}
