using UnityEngine;

/// <summary>조수 판(등신대)의 그림 교체(바뀐 것만 MaterialPropertyBlock으로). 앞면 그림·뒷면 그림, 그 사이 흰 두께 층(양면)에는 보이는 쪽 그림의 실루엣을 쓴다.
/// 뒷면 그림 Quad는 y180으로 돌아 있어 뒤에서 보면 그림 좌우가 판 로컬 x와 반대다 → 뒤에서 볼 때 두께 층 실루엣을 좌우 반전(_BaseMap_ST)해 뒷모습과 겹친다.</summary>
public sealed class AssistantSprites
{
    static readonly int BaseMap = Shader.PropertyToID("_BaseMap"), BaseMapST = Shader.PropertyToID("_BaseMap_ST");
    static readonly Vector4 Plain = new Vector4(1f, 1f, 0f, 0f), Mirrored = new Vector4(-1f, 1f, 1f, 0f);

    readonly MeshRenderer _front, _back;
    readonly MeshRenderer[] _edges;
    readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();
    Texture2D _shownFront, _shownBack, _shownEdge;
    bool _mirrored, _edgesOn = true;

    public AssistantSprites(MeshRenderer front, MeshRenderer back, MeshRenderer[] edges)
    {
        _front = front;
        _back = back;
        _edges = edges;
    }

    /// <summary>edge = 두께 층 실루엣(null이면 두께 층을 숨김), mirrorEdge = 뒤에서 보는 중(실루엣 좌우 반전).</summary>
    public void Show(Texture2D front, Texture2D back, Texture2D edge, bool mirrorEdge)
    {
        if (front != _shownFront) Set(_front, _shownFront = front);
        if (back != _shownBack) Set(_back, _shownBack = back);
        bool on = edge;
        if (on != _edgesOn)
        {
            _edgesOn = on;
            foreach (var e in _edges) e.enabled = on;
        }
        if (!on || (edge == _shownEdge && mirrorEdge == _mirrored)) return;
        _shownEdge = edge;
        _mirrored = mirrorEdge;
        _block.Clear();
        _block.SetTexture(BaseMap, edge);
        _block.SetVector(BaseMapST, mirrorEdge ? Mirrored : Plain);
        foreach (var e in _edges) e.SetPropertyBlock(_block);
    }

    void Set(MeshRenderer renderer, Texture2D texture)
    {
        _block.Clear();
        _block.SetTexture(BaseMap, texture);
        renderer.SetPropertyBlock(_block);
    }
}
