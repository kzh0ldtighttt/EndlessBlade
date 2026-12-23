using System.Collections.Generic;
using UnityEngine;

/// <summary>파츠 프리팹을 투명 배경 RenderTexture로 렌더해 인벤토리 썸네일로 쓴다 (부착되는 모델과 같은 프리팹).</summary>
public class PartThumbnailRenderer : MonoBehaviour
{
    [SerializeField] SwordAssembly assembly;   // 레이어를 빌리기 위한 참조
    [SerializeField] int size = 256;
    [SerializeField] float padding = 1.25f;
    [SerializeField] float fov = 24f;
    [SerializeField] float elevation = 14f;   // 살짝 위에서 내려다봐 바닥이 보이게
    [SerializeField] Color niche = new Color(0.30f, 0.36f, 0.52f, 0.9f);   // 칸 안쪽 은은한 빛

    readonly Dictionary<PartDefinition, RenderTexture> _cache = new Dictionary<PartDefinition, RenderTexture>();
    Sprite _nicheSprite, _shadowSprite;   // 모든 썸네일이 함께 쓰고 OnDestroy에서 해제

    /// <summary>썸네일. 프리팹이나 렌더러가 없으면 null(빈 칸으로 표시). 실패도 캐시해 같은 파츠를 다시 렌더하지 않는다.</summary>
    public RenderTexture Get(PartDefinition def)
    {
        if (_cache.TryGetValue(def, out var rt)) return rt;
        rt = Render(def);
        _cache[def] = rt;
        return rt;
    }

    RenderTexture Render(PartDefinition def)
    {
        if (def.prefab == null) { Debug.LogWarning($"[PartThumbnailRenderer] {def.partId}: 프리팹 없음 — 빈 칸으로 표시", def); return null; }
        int layer = assembly.gameObject.layer;
        var rig = new GameObject("ThumbRig") { layer = layer };
        try { return RenderIn(rig, def, layer); }
        finally
        {
            rig.SetActive(false);   // Destroy는 프레임 끝에 일어나므로 다음 렌더에 겹치지 않게 즉시 끈다
            Destroy(rig);
        }
    }

    RenderTexture RenderIn(GameObject rig, PartDefinition def, int layer)
    {
        rig.transform.position = new Vector3(0, -3000, 0);
        var inst = Instantiate(def.prefab, rig.transform);
        inst.transform.localScale = def.scale;
        // 검 미리보기의 기본 자세(SwordPreviewView.LateUpdate와 같은 식)와 동일하게 맞춘다.
        inst.transform.rotation = Quaternion.Euler(0f, 0f, 180f - OrbitState.DefaultTilt) * Quaternion.Euler(0f, OrbitState.DefaultSpin, 0f);
        PartVisuals.SetLayer(rig, layer);
        PartVisuals.ApplyGloss(inst, def);

        var rs = inst.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) { Debug.LogWarning($"[PartThumbnailRenderer] {def.partId}: 렌더러 없음 — 빈 칸으로 표시", def); return null; }
        var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);

        var cam = AddCamera(rig.transform, layer);
        cam.fieldOfView = fov;
        float radius = Mathf.Max(b.extents.x, b.extents.y, b.extents.z) * padding;
        float dist = radius / Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad);
        cam.transform.position = b.center + Quaternion.Euler(elevation, 0, 0) * new Vector3(0, 0, -dist);
        cam.transform.rotation = Quaternion.LookRotation(b.center - cam.transform.position);
        cam.nearClipPlane = 0.05f; cam.farClipPlane = dist + radius * 6f;
        // 뒤 배경(은은한 빛)과 바닥 접지 그림자
        AddSprite(rig.transform, _nicheSprite ??= Radial(niche), cam.transform.position + cam.transform.forward * (dist + radius * 1.5f), cam.transform.rotation,
                  2f * (dist + radius * 1.5f) * Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad) * 1.15f, -10, layer);
        AddSprite(rig.transform, _shadowSprite ??= Radial(new Color(0, 0, 0, 0.75f)), new Vector3(b.center.x, b.min.y - 0.01f, b.center.z), Quaternion.Euler(90, 0, 0),
                  Mathf.Max(b.size.x, b.size.z) * 1.6f, -5, layer);
        var rt = new RenderTexture(size, size, 24, RenderTextureFormat.ARGB32) { name = "Thumb_" + def.partId };
        cam.targetTexture = rt;
        cam.Render();
        cam.targetTexture = null;
        return rt;
    }

    /// <summary>layer만 투명 배경으로 찍는 꺼진 카메라(Render()로 한 장씩). 완제품 미리보기(SwordPortrait)도 같이 쓴다.</summary>
    public static Camera AddCamera(Transform rig, int layer)
    {
        var go = new GameObject("ThumbCam") { layer = layer };
        go.transform.SetParent(rig, false);
        var cam = go.AddComponent<Camera>();
        cam.enabled = false;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0, 0, 0, 0);
        cam.cullingMask = 1 << layer;
        return cam;
    }

    static void AddSprite(Transform parent, Sprite s, Vector3 pos, Quaternion rot, float worldSize, int order, int layer)
    {
        var go = new GameObject("Deco") { layer = layer };
        go.transform.SetParent(parent, false);
        go.transform.SetPositionAndRotation(pos, rot);
        go.transform.localScale = Vector3.one * worldSize;   // 스프라이트는 1유닛 크기
        var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = s; sr.sortingOrder = order;
    }

    // 가운데가 진하고 가장자리로 갈수록 투명해지는 원형 스프라이트 (1유닛).
    static Sprite Radial(Color c)
    {
        const int N = 64;
        var t = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
        {
            float d = Vector2.Distance(new Vector2(x, y), new Vector2(N / 2f, N / 2f)) / (N / 2f);
            float a = Mathf.Pow(1f - Mathf.Clamp01(d), 1.6f);
            t.SetPixel(x, y, new Color(c.r, c.g, c.b, c.a * a));
        }
        t.Apply();
        return Sprite.Create(t, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), N);
    }

    void OnDestroy()
    {
        foreach (var rt in _cache.Values) if (rt) { rt.Release(); Destroy(rt); }
        foreach (var s in new[] { _nicheSprite, _shadowSprite }) if (s) { Destroy(s.texture); Destroy(s); }
    }
}
