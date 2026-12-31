using System.Collections.Generic;
using UnityEngine;

/// <summary>조수가 든 파츠(또는 장작 하나)를 조수 판 앞에 별도 그림판으로 겹쳐 보인다(실제 파츠는 드는 동안 숨김). 그림 1픽셀의 크기가 조수 그림과 같아 파츠가 실제 크기로 보인다.
/// 큰 것을 뒤·아래에 두고 조금씩 올려 포갠다. 판 앞면에만 있으므로 뒤에서 보면 보이지 않는다.</summary>
public class AssistantParts : MonoBehaviour
{
    [System.Serializable]
    struct Look
    {
        public PartDefinition part;
        public Texture2D picture;
    }

    static readonly int BaseMap = Shader.PropertyToID("_BaseMap");
    static readonly Vector2 Canvas = new Vector2(512f, 800f);

    [Tooltip("조수 앞면 그림(크기·재질·자리의 기준)")]
    [SerializeField] MeshRenderer body;
    [Tooltip("파츠별 그림(조수 그림과 같은 배율)")]
    [SerializeField] Look[] looks;
    [Tooltip("앞면 그림에서 첫 파츠까지, 파츠끼리의 앞뒤 간격(m)")]
    [SerializeField] Vector2 gaps = new Vector2(0.01f, 0.002f);
    [Tooltip("포갤 때 아래 파츠 높이의 이 비율만큼 올림")]
    [SerializeField, Range(0f, 1f)] float stackStep = 0.3f;
    [Tooltip("운반 그림이 없는 외형(JWG)에서 파츠를 둘 자리(그림의 왼쪽 위 기준 픽셀)")]
    [SerializeField] Vector2 plainHand = new Vector2(256f, 420f);

    readonly List<Texture> _pictures = new List<Texture>();
    MeshRenderer[] _plates;
    MaterialPropertyBlock _block;
    Vector2 _hand;

    public int Count { get; private set; }
    /// <summary>든 물건 그림의 가운데(월드).</summary>
    public Vector3 HeldPoint => _plates[0].transform.position;

    void Awake()
    {
        _block = new MaterialPropertyBlock();
        _hand = plainHand;
        _plates = new MeshRenderer[PartCarry.Max];
        var mesh = body.GetComponent<MeshFilter>().sharedMesh;
        for (int i = 0; i < _plates.Length; i++)
        {
            var plate = new GameObject("CarriedPart", typeof(MeshFilter), typeof(MeshRenderer)) { layer = body.gameObject.layer };
            plate.transform.SetParent(body.transform.parent, false);
            plate.GetComponent<MeshFilter>().sharedMesh = mesh;
            _plates[i] = plate.GetComponent<MeshRenderer>();
            _plates[i].sharedMaterial = body.sharedMaterial;
            _plates[i].enabled = false;
        }
    }

    public void Show(List<LoosePart> parts)
    {
        Count = parts.Count;
        _pictures.Clear();
        foreach (var p in parts)
        {
            var picture = Find(p.Part);
            if (!picture) continue;
            int at = 0;
            while (at < _pictures.Count && Area(_pictures[at]) >= Area(picture)) at++;
            _pictures.Insert(at, picture);
        }
        Display();
    }

    /// <summary>그림들을 든다(앞의 것이 맨 뒤, null은 건너뜀. 모두 null이면 빈손).</summary>
    public void Show(params Texture[] pictures)
    {
        _pictures.Clear();
        foreach (var p in pictures) if (p) _pictures.Add(p);
        Count = _pictures.Count;
        Display();
    }

    void Display()
    {
        for (int i = 0; i < _plates.Length; i++)
        {
            _plates[i].enabled = i < _pictures.Count;
            if (!_plates[i].enabled) continue;
            _block.SetTexture(BaseMap, _pictures[i]);
            _plates[i].SetPropertyBlock(_block);
        }
        Place();
    }

    /// <summary>지금 그림의 손 자리(왼쪽 위 기준 픽셀)로 옮긴다.</summary>
    public void Follow(Vector2 hand)
    {
        if (hand == _hand) return;
        _hand = hand;
        Place();
    }

    public void FollowPlain() => Follow(plainHand);

    void Place()
    {
        if (_pictures.Count == 0) return;
        Vector3 size = body.transform.localScale, center = body.transform.localPosition;
        float pixel = size.x / Canvas.x;
        float x = center.x + (_hand.x / Canvas.x - 0.5f) * size.x, y = center.y + (0.5f - _hand.y / Canvas.y) * size.y;
        float bottom = Mathf.Max(0f, y - _pictures[0].height * pixel * 0.5f);   // 바닥 밑으로 내려가지 않게
        for (int i = 0; i < _pictures.Count; i++)
        {
            float height = _pictures[i].height * pixel;
            _plates[i].transform.localPosition = new Vector3(x, bottom + height * 0.5f, center.z - gaps.x - gaps.y * i);
            _plates[i].transform.localScale = new Vector3(_pictures[i].width * pixel, height, 1f);
            bottom += height * stackStep;
        }
    }

    Texture2D Find(PartDefinition part)
    {
        foreach (var l in looks) if (l.part == part) return l.picture;
        return null;
    }

    static int Area(Texture t) => t.width * t.height;
}
