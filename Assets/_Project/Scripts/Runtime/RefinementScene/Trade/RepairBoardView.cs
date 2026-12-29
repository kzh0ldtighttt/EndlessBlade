using System;
using UnityEngine;
using UnityEngine.UI;

/// <summary>게시판 양피지 화면(완제품 미리보기, 난이도는 봉랍 수로만): 의뢰 세 장을 보이고, 한 장을 고른 뒤 수락 버튼을 누르면 Picked를 부른다. 고르기만 해서는 아무 일도 없다. 배치·그림은 프리팹이 정한다.</summary>
public class RepairBoardView : MonoBehaviour
{
    [Serializable]
    public class Slip
    {
        public Button button;
        public GameObject frame;
        public RawImage design;
        public GameObject[] seals;
        public Text request, needs, pay;
    }

    [SerializeField] GameObject root;
    [SerializeField] Slip[] slips;
    [SerializeField] Button accept;

    RepairOffer[] _offers;
    int _picked = -1;
    RenderTexture[] _portraits;

    public bool Open => root.activeSelf;
    /// <summary>수락 버튼을 누름(고른 의뢰 번호).</summary>
    public event Action<int> Picked;

    /// <summary>플레이어가 의뢰 한 장을 고름(열 때의 초기화에는 부르지 않음).</summary>
    public event Action Selected;

    void Awake()
    {
        root.SetActive(false);
        for (int i = 0; i < slips.Length; i++) { int n = i; slips[i].button.onClick.AddListener(() => { Pick(n); Selected?.Invoke(); }); }
        accept.onClick.AddListener(() => { if (_picked >= 0) Picked?.Invoke(_picked); });
    }

    void OnEnable() => GameSettings.LanguageChanged += Write;
    void OnDisable() => GameSettings.LanguageChanged -= Write;

    void OnDestroy()
    {
        if (_portraits != null) foreach (var p in _portraits) if (p) { p.Release(); Destroy(p); }
    }

    public void Show(RepairOffer[] offers)
    {
        _offers = offers;
        root.SetActive(true);
        _portraits ??= new RenderTexture[slips.Length];
        for (int i = 0; i < slips.Length; i++)
        {
            if (!_portraits[i]) slips[i].design.texture = _portraits[i] = SwordPortrait.NewTarget(slips[i].design.rectTransform.rect.size);
            SwordPortrait.Render(offers[i].sword, _portraits[i]);
            for (int s = 0; s < slips[i].seals.Length; s++) slips[i].seals[s].SetActive(s < offers[i].job.seals);
        }
        Write();
        Pick(-1);
    }

    public void Close() => root.SetActive(false);

    void Pick(int index)
    {
        _picked = index;
        for (int i = 0; i < slips.Length; i++) slips[i].frame.SetActive(i == index);
        accept.interactable = index >= 0;
    }

    void Write()
    {
        if (!Open) return;
        for (int i = 0; i < slips.Length; i++)
        {
            var job = _offers[i].job;
            slips[i].request.text = Loc.Get(job.requestKey);
            slips[i].needs.text = Needs(job);
            slips[i].pay.text = job.pay.ToString();
        }
    }

    static string Needs(in RepairJob job) =>
        (job.hits > 0 ? Loc.Get("repair.hits", job.hits) + "\n" : "") + (job.quenches > 0 ? Loc.Get("repair.quenches", job.quenches) + "\n" : "") + Loc.Get("repair.grind", job.minGrind);
}
