using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>상점 화면: 분류 탭을 고르면 그 상품들이 그림·가격·보유 수로 보이고, 하나를 골라 구매 버튼을 누르면 Bought를 부른다. 재고가 가득이면 버튼이 꺼지고, 골드가 부족하면 눌리지만 사지 못한다(설명 없음). 배치·그림은 프리팹이 정한다.</summary>
public class ShopView : MonoBehaviour
{
    /// <summary>상품과 그 그림을 찍는 방법.</summary>
    public sealed class Entry
    {
        public readonly ShopItem Item;
        /// <summary>상품 이름의 번역 키(이름을 보이지 않는 상품은 null).</summary>
        public readonly string NameKey;
        readonly Action<RenderTexture> _shoot;
        public RenderTexture Picture { get; private set; }

        public Entry(ShopItem item, string nameKey, Action<RenderTexture> shoot)
        {
            Item = item;
            NameKey = nameKey;
            _shoot = shoot;
        }

        /// <summary>처음 보일 때 한 번만 찍는다.</summary>
        public Texture PictureFor(Vector2 size)
        {
            if (Picture) return Picture;
            Picture = SwordPortrait.NewTarget(size);
            _shoot(Picture);
            return Picture;
        }
    }

    [Serializable]
    public class Tab
    {
        public ShopKind kind;
        public Button button;
        public GameObject frame;
    }

    [Serializable]
    public class Card
    {
        public Button button;
        public GameObject frame;
        public RawImage picture;
        public Text price, count;
        [Tooltip("상품 이름(이름이 없는 상품은 숨김)")]
        public Text label;
    }

    [SerializeField] GameObject root;
    [SerializeField] Tab[] tabs;
    [Tooltip("상품 칸(한 분류의 상품 수 이상)")]
    [SerializeField] Card[] cards;
    [SerializeField] Button buy;

    readonly List<Entry> _shown = new List<Entry>();
    IReadOnlyList<Entry> _all;
    Purse _purse;
    ShopKind _kind;
    int _picked, _stamp;
    public bool IsOpen => root.activeSelf;
    /// <summary>구매 버튼을 누름(고른 상품).</summary>
    public event Action<ShopItem> Bought;
    /// <summary>탭·상품을 누름(구매 버튼은 Bought만).</summary>
    public event Action Clicked;

    void Awake()
    {
        root.SetActive(false);        foreach (var t in tabs) { var kind = t.kind; t.button.onClick.AddListener(() => { Clicked?.Invoke(); Open(kind); }); }
        for (int i = 0; i < cards.Length; i++) { int n = i; cards[i].button.onClick.AddListener(() => { Clicked?.Invoke(); Pick(n); }); }
        buy.onClick.AddListener(() =>
        {
            Bought?.Invoke(_shown[_picked].Item);
            Write();
        });
    }

    void OnDestroy()
    {
        if (_all != null) foreach (var e in _all) if (e.Picture) { e.Picture.Release(); Destroy(e.Picture); }
    }

    public void Show(IReadOnlyList<Entry> all, Purse purse)
    {
        _all = all;
        _purse = purse;
        root.SetActive(true);
        Open(_kind);
    }

    public void Close() => root.SetActive(false);

    void Update() { if (IsOpen && Stamp() != _stamp) Write(); }   // 보고 있는 동안 보조가 채우거나 돈이 바뀜

    void Open(ShopKind kind)
    {
        _kind = kind;
        foreach (var t in tabs) t.frame.SetActive(t.kind == kind);
        _shown.Clear();
        foreach (var e in _all) if (e.Item.Kind == kind && _shown.Count < cards.Length) _shown.Add(e);
        for (int i = 0; i < cards.Length; i++)
        {
            cards[i].button.gameObject.SetActive(i < _shown.Count);
            if (i >= _shown.Count) continue;
            cards[i].picture.texture = _shown[i].PictureFor(cards[i].picture.rectTransform.rect.size);
            var key = _shown[i].NameKey;
            cards[i].label.gameObject.SetActive(key != null);
            cards[i].label.text = Loc.Get(key);
        }
        Pick(0);
    }

    void Pick(int index)
    {
        _picked = index;
        for (int i = 0; i < cards.Length; i++) cards[i].frame.SetActive(i == index);
        Write();
    }

    void Write()
    {
        _stamp = Stamp();
        for (int i = 0; i < _shown.Count; i++)
        {
            var item = _shown[i].Item;
            cards[i].price.text = item.Price.ToString();
            cards[i].count.text = item.Count + " / " + item.Max;
        }
        buy.interactable = _picked < _shown.Count && _shown[_picked].Item.HasRoom;
    }

    int Stamp()
    {
        int stamp = _purse.Money;
        foreach (var e in _shown) stamp = stamp * 31 + e.Item.Count;
        return stamp;
    }
}
