using System;
using System.Collections;
using UnityEngine;

/// <summary>조립대: 연마를 마친 칼날을 받침에 눕혀 두고 가드·핸들·보석을 붙인다. 트레이의 파츠를 눌러 고르면 맞는 소켓 근처에서 반투명 고스트가 보이고,
/// 그 상태로 누르면 붙는다(보석은 가드를 붙인 뒤에만 고를 수 있음). 붙인 파츠는 칼날(광석)의 자식 SwordAssembly에 남아 다시 집거나 진열해도 따라간다.
/// W = 칼날을 길이 축으로 180도 뒤집어 가드 반대 면을 위로. 입력 장치는 모르고, 진입·종료는 WorkMode가 부른다.</summary>
public class AssemblyBench : MonoBehaviour
{
    [Serializable] public class Pick { public PartDefinition part; public Collider touch; }

    [SerializeField] WorkStation station;
    [Tooltip("받침 위 칼날 자리(칼날 피벗 = 바닥 가운데, +z = 칼끝. 칼끝은 플레이어 오른쪽으로 맞춤)")]
    [SerializeField] Transform cradle;
    [Tooltip("작업 모드에서 바라볼 점(칼날 뿌리와 트레이 사이)")]
    [SerializeField] Transform look;
    [Tooltip("트레이·상판에 놓인 고를 수 있는 파츠")]
    [SerializeField] Pick[] picks;
    [Tooltip("붙이면 하나씩 줄어드는 파츠(여기 없는 파츠는 무한 공급)")]
    [SerializeField] SupplyTable supply;
    [Tooltip("조립하는 동안 집게·망치를 세워 둘 자세(각 도구 루트)")]
    [SerializeField] Transform tongsRest;
    [SerializeField] Transform hammerRest;
    [Tooltip("부착 위치 미리보기 재질(조립 씬과 같은 반투명 재질)")]
    [SerializeField] Material ghostMaterial;
    [SerializeField] Color ghostTint = new Color(0.7f, 1f, 0.9f, 0.5f);
    [SerializeField, Min(0f)] float ghostFade = 0.15f;
    [Tooltip("고른 파츠를 트레이에서 띄우는 높이(m)")]
    [SerializeField, Min(0f)] float selectLift = 0.03f;
    [Tooltip("뒤집기 시간(초)과 그동안 들어 올리는 높이(m, 가드가 상판을 지나지 않게)")]
    [SerializeField, Min(0.05f)] float flipSeconds = 0.45f;
    [SerializeField, Min(0f)] float flipLift = 0.2f;

    [Tooltip("붙이거나 바꿔 끼운 순간의 이펙트·효과음(조립 씬과 같은 것). 비우면 없음")]
    [SerializeField] AttachFx attachFx;
    [SerializeField] AttachSound attachSound;
    [Tooltip("파츠를 집어 소켓까지 옮기는 손")]
    [SerializeField] PartHand partHand;

    OreView _ore;
    SwordAssembly _fit;
    int _selected = -1;
    GameObject _ghost;
    GhostFade _ghostFade;
    Vector3[] _homes;

    public WorkStation Station => station;
    public Transform Cradle => cradle;
    public Vector3 LookPoint => look.position;
    public Transform TongsRest => tongsRest;
    public Transform HammerRest => hammerRest;
    /// <summary>트레이 재고. 붙인 순간 줄고, 채우는 것은 조수(AssistantRestock)가 한다.</summary>
    public PartShelf Shelf { get; private set; }
    public bool Active => _ore;
    public bool Busy { get; private set; }

    void OnDestroy() => PartVisuals.DestroyGhost(_ghost);   // 고른 채로 씬이 내려갈 때 고스트 전용 재질

    void Awake()
    {
        Shelf = new PartShelf(supply);
        Shelf.Changed += ShowStock;
        _homes = new Vector3[picks.Length];
        for (int i = 0; i < picks.Length; i++)
        {
            _homes[i] = picks[i].touch.transform.localPosition;
            PartVisuals.ApplyGloss(picks[i].touch.gameObject, picks[i].part);   // 붙였을 때와 같은 색·광택
        }
    }

    /// <summary>재고가 없는 파츠는 트레이에서 감춘다(집을 수도 없음).</summary>
    void ShowStock()
    {
        foreach (var p in picks) p.touch.gameObject.SetActive(Shelf.Has(p.part));
    }

    /// <summary>받침에 놓인 칼날로 조립을 시작한다.</summary>
    public void Begin(OreView ore)
    {
        _ore = ore;
        _fit = FittingsOf(ore);
        _fit.ScalePlug = true;   // 핸들처럼 플러그가 0이 아닌 파츠도 줄인 칼날 비율대로
    }

    public void End()
    {
        Select(-1);
        _ore = null;
        _fit = null;
    }

    /// <summary>칼날(광석)에 붙은 파츠 묶음. 처음이면 완성 칼날 메시를 루트로 삼아 만든다(조립 씬의 칼날과 같은 비율이 되게 크기를 맞춤).</summary>
    static SwordAssembly FittingsOf(OreView ore)
    {
        var fit = ore.GetComponentInChildren<SwordAssembly>(true);
        if (fit) return fit;
        var blade = ore.FinishedBlade;
        var def = ore.FinishedPart;
        var go = new GameObject("Fittings") { layer = ore.gameObject.layer };
        var t = go.transform;
        t.SetParent(blade.parent, false);
        t.localPosition = blade.localPosition;
        t.localRotation = blade.localRotation;
        t.localScale = Vector3.one * (blade.localScale.y / def.scale.y);
        fit = go.AddComponent<SwordAssembly>();
        fit.AdoptRoot(def, blade.gameObject);
        return fit;
    }

    /// <summary>매 프레임: 고른 파츠가 ray 근처의 맞는 소켓에 붙을 자리를 고스트로 보인다.</summary>
    public void Hover(Ray ray)
    {
        if (!_ghostFade) return;
        SocketHit hit = default;
        bool near = !Busy && Find(ray, out hit);
        if (near)
        {
            var def = picks[_selected].part;
            var pose = AttachMath.Place(hit.pose, def.plug, _fit.PlugScale(def));
            _ghost.transform.SetPositionAndRotation(pose.position, pose.rotation);
        }
        _ghostFade.Visible = near;
    }

    /// <summary>누름: 트레이 파츠면 고르기(다시 누르면 해제), 고른 파츠가 맞는 소켓 근처면 손으로 옮겨 부착, 그 밖은 해제.</summary>
    public void Click(Ray ray)
    {
        if (!Active || Busy) return;
        int picked = PickAt(ray);
        if (picked >= 0) { Select(picked == _selected ? -1 : picked); return; }
        if (_selected >= 0 && Find(ray, out var hit)) StartCoroutine(AttachRun(hit, ray.origin));
        else Select(-1);
    }

    /// <summary>손이 트레이 파츠를 소켓까지 옮겨 닿는 순간 붙인다. 손을 거둘 때까지 Busy라 중복 부착·뒤집기·종료를 받지 않는다.</summary>
    IEnumerator AttachRun(SocketHit hit, Vector3 eye)
    {
        Busy = true;
        if (_ghostFade) _ghostFade.Visible = false;
        var pick = picks[_selected];
        var part = pick.part;
        var size = _fit.PlugScale(part);
        yield return partHand.Place(pick.touch, AttachMath.Place(hit.pose, part.plug, size), size, () =>
        {
            if (!Shelf.Take(part)) return;   // 실제로 붙는 순간에만 재고를 씀
            _fit.Attach(part, hit);
            if (attachFx) attachFx.Play(part, hit.pose, eye);
            if (attachSound) attachSound.Play(part);
        });
        Select(-1);
        Busy = false;
    }

    /// <summary>칼날을 길이 축으로 180도 뒤집는다(가드 반대 면의 보석 소켓을 위로).</summary>
    public void Flip()
    {
        if (Active && !Busy) StartCoroutine(FlipRun());
    }

    bool Find(Ray ray, out SocketHit hit)
    {
        hit = default;
        return _selected >= 0 && _fit.TryFind(picks[_selected].part, ray.origin, ray.direction, out hit);
    }

    int PickAt(Ray ray)
    {
        int best = -1;
        float distance = float.MaxValue;
        for (int i = 0; i < picks.Length; i++)
            if (picks[i].touch.Raycast(ray, out var h, 5f) && h.distance < distance) { distance = h.distance; best = i; }
        return best;
    }

    void Select(int index)
    {
        if (index >= 0 && !Shelf.Has(picks[index].part)) return;
        if (index >= 0 && picks[index].part.slot == PartSlot.Blade) return;   // 칼날 루트(단조 칼날)는 교체하지 않음
        if (index >= 0 && picks[index].part.slot == PartSlot.Ornament && !_fit.IsAttached(PartSlot.Guard)) return;   // 보석은 가드를 붙인 뒤에만
        if (_selected >= 0) picks[_selected].touch.transform.localPosition = _homes[_selected];
        if (_ghost) { PartVisuals.DestroyGhost(_ghost); Destroy(_ghost); }
        _ghost = null;
        _ghostFade = null;
        _selected = index;
        if (index < 0) return;
        var pick = picks[index];
        pick.touch.transform.localPosition = _homes[index] + pick.touch.transform.parent.InverseTransformVector(Vector3.up * selectLift);
        _ghost = Instantiate(pick.part.prefab, _fit.transform);
        _ghost.transform.localScale = pick.part.scale;
        PartVisuals.SetLayer(_ghost, _fit.gameObject.layer);
        var tint = ghostTint * pick.part.tint;
        PartVisuals.MakeGhost(_ghost, ghostMaterial, tint);
        _ghostFade = _ghost.AddComponent<GhostFade>();
        _ghostFade.Init(tint, ghostFade);
    }

    IEnumerator FlipRun()
    {
        Busy = true;
        if (_ghostFade) _ghostFade.Visible = false;   // 뒤집는 동안 Hover가 안 불려 고스트가 칼날과 함께 돌지 않게
        var t = _ore.transform;
        Vector3 p0 = t.position, axis = t.forward, tip = _ore.TipLocal;
        var r0 = t.rotation;
        var center = t.TransformPoint(new Vector3(tip.x, tip.y, 0f));   // 칼날 두께 가운데를 지나는 길이 축
        for (float s = 0f; s < 1f;)
        {
            s = Mathf.Min(1f, s + Time.deltaTime / flipSeconds);
            var q = Quaternion.AngleAxis(180f * Mathf.SmoothStep(0f, 1f, s), axis);
            t.SetPositionAndRotation(center + q * (p0 - center) + Vector3.up * (Mathf.Sin(Mathf.PI * s) * flipLift), q * r0);
            yield return null;
        }
        Busy = false;
    }
}
