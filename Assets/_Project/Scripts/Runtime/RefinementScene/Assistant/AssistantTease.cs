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
    [Tooltip("시킨 일(보충·정리)이 있으면 메롱을 새로 시작하지 않음")]
    [SerializeField] AssistantRestock restock;
    [Tooltip("1인칭 카메라")]
    [SerializeField] Camera view;
    [SerializeField] Texture2D tongue;
    [Tooltip("메롱을 들킨 뒤 유지 시간이 끝나면 보일 놀란 표정과 유지 시간(초, 최소·최대 사이 무작위). 끝나면 등을 돌려 달아남")]
    [SerializeField] Texture2D surprised;
    [SerializeField] Vector2 surprisedSeconds = new Vector2(3f, 5f);
    [SerializeField] AssistantVoice voice;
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
    bool _fleeing, _startled;   // _startled: 들킨 메롱 뒤 놀란 표정 중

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
        if (walker.IsJwg)
        {
            if (_timer.Active || _startled || _fleeing) walker.Resume();
            _timer.Cancel();
            _startled = _fleeing = false;
            enabled = false;
            return;
        }
        if (watch.Watching || pinch.Running)
        {
            if (_timer.Active || _startled) { _timer.Cancel(); _startled = false; face.ClearOverride(); }
            _fleeing = false;
            return;
        }
        if (_timer.Active) { if (_timer.Tick(Time.deltaTime, Visible())) End(); return; }
        if (_startled) { if (!face.Overridden) { _startled = false; RunAway(); } return; }   // 놀란 표정 시간은 AssistantFace가 잼
        if (_fleeing) { if (!walker.Traveling) { _fleeing = false; walker.Resume(); } return; }
        if (!walker.Idle || face.Overridden || restock.AnyOrder) { _next = checkInterval; return; }   // 화난 얼굴 등이 떠 있는 동안은 시작 안 함
        if ((_next -= Time.deltaTime) > 0f) return;
        _next = checkInterval;
        if (Looking() || _rng.NextDouble() >= chance) return;   // 등을 보이고 있어도 쳐다보고 있으면 시작하지 않음
        walker.Hold(view.transform.position);
        face.Override(tongue, face.Size, Vector2.zero);
        _timer.Begin();
    }

    void End()
    {
        if (_timer.Seen && surprised) { face.OverrideFor(surprised, Random.Range(surprisedSeconds.x, surprisedSeconds.y)); _startled = true; if (voice) voice.Startled(); return; }   // 들킴: 플레이어를 본 채 놀람
        face.ClearOverride();
        RunAway();
    }

    void RunAway()
    {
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
        return !Physics.Linecast(eye, at, out var hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) || hit.transform.IsChildOf(walker.transform);
    }
}
