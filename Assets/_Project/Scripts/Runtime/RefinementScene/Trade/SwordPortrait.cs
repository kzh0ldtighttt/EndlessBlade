using UnityEngine;

/// <summary>완제품 미리보기: 조립 정보(SwordLoadout)대로 실제 파츠 모델을 잠깐 조립해 투명 배경으로 한 장 찍는다.
/// 칼끝은 항상 오른쪽이고 칼끝~손잡이 끝이 그림 폭에 맞아, 어떤 검이든 방향과 크기가 같다.</summary>
public static class SwordPortrait
{
    const float Margin = 1.04f;       // 칼끝·손잡이 끝 여백
    const float PixelsPerUnit = 3f;   // UI 1칸당 픽셀(기준 해상도보다 큰 화면에서도 선명하게)
    static readonly Quaternion TipRight = Quaternion.Euler(20f, 0f, 0f) * Quaternion.Euler(0f, 0f, -90f);   // 칼날 +y → 오른쪽, 가드 앞면(보석)이 보이게 살짝 기울임

    public static RenderTexture NewTarget(Vector2 size) =>
        new RenderTexture(Mathf.RoundToInt(size.x * PixelsPerUnit), Mathf.RoundToInt(size.y * PixelsPerUnit), 24, RenderTextureFormat.ARGB32) { name = "SwordPortrait", antiAliasing = 4 };

    public static void Render(SwordLoadout sword, RenderTexture target)
    {
        int layer = LayerMask.NameToLayer("Inspect");   // 메인 카메라가 그리지 않는 레이어
        var rig = new GameObject("SwordPortrait") { layer = layer };
        try
        {
            rig.transform.position = new Vector3(0f, -3000f, 0f);
            var content = new GameObject("Sword") { layer = layer }.transform;
            content.SetParent(rig.transform, false);
            sword.BuildInto(content.gameObject.AddComponent<SwordAssembly>());
            if (!PreviewMath.LocalBounds(content, content, out var bounds)) return;
            content.localRotation = TipRight;

            var light = new GameObject("Light").AddComponent<Light>();
            light.transform.SetParent(rig.transform, false);
            light.transform.rotation = Quaternion.Euler(40f, -30f, 0f);
            light.type = LightType.Directional;
            light.cullingMask = 1 << layer;

            var cam = PartThumbnailRenderer.AddCamera(rig.transform, layer);
            cam.orthographic = true;
            cam.targetTexture = target;   // 화면 비율이 그림 비율이 됨
            cam.orthographicSize = Mathf.Max(bounds.size.y / cam.aspect, bounds.size.x) * 0.5f * Margin;
            cam.transform.position = content.TransformPoint(bounds.center) + Vector3.back * 5f;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 10f;
            cam.Render();
            cam.targetTexture = null;
        }
        finally
        {
            rig.SetActive(false);   // Destroy는 프레임 끝이라 다음 장에 겹치지 않게 바로 끈다
            Object.Destroy(rig);
        }
    }
}
