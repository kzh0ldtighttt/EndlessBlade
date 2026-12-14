using UnityEngine;

/// <summary>원석 메시에도 완성 칼날의 UV를 대응시켜 타격마다 원석 표면에서 칼날 텍스처로 보간한다.</summary>
public sealed class OreSurfaceBlend
{
    static readonly int BaseTexture = Shader.PropertyToID("baseColorTexture");
    static readonly int Progress = Shader.PropertyToID("_Progress");
    readonly Material _blend;
    readonly Texture _bladeTexture;
    readonly RenderTexture _surface;
    readonly Renderer _renderer;
    readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();
    float _shown = -1f;

    public OreSurfaceBlend(Renderer renderer, Mesh rock, Vector3[] target, Vector3[] blade, Vector2[] bladeUV)
    {
        _renderer = renderer;
        _bladeTexture = renderer.sharedMaterial.GetTexture(BaseTexture);
        var shader = Resources.Load<Shader>("ForgingSurfaceBlend");
        if (!shader || !_bladeTexture || bladeUV.Length != blade.Length) return;

        var uv = new Vector2[target.Length];
        for (int i = 0; i < uv.Length; i++)
        {
            float nearest = float.PositiveInfinity;
            for (int j = 0; j < blade.Length; j++)
            {
                float distance = (blade[j] - target[i]).sqrMagnitude;
                if (distance >= nearest) continue;
                nearest = distance;
                uv[i] = bladeUV[j];
            }
        }
        rock.uv = uv;
        _blend = new Material(shader);
        int width = Mathf.Min(512, _bladeTexture.width);
        int height = Mathf.Min(512, _bladeTexture.height);
        _surface = new RenderTexture(width, height, 0, RenderTextureFormat.ARGB32)
        {
            name = "Forging surface",
            filterMode = FilterMode.Trilinear,
            useMipMap = true,
            autoGenerateMips = true
        };
    }

    public void Apply(float progress)
    {
        if (!_blend || progress == _shown || (progress < 1f && progress - _shown < 0.02f)) return;
        _shown = progress;
        _renderer.GetPropertyBlock(_block);
        if (progress >= 1f) _block.SetTexture(BaseTexture, _bladeTexture);
        else
        {
            _blend.SetFloat(Progress, progress);
            var active = RenderTexture.active;
            Graphics.Blit(_bladeTexture, _surface, _blend);
            RenderTexture.active = active;
            _block.SetTexture(BaseTexture, _surface);
        }
        _renderer.SetPropertyBlock(_block);
    }

    public void Dispose()
    {
        if (_surface)
        {
            _surface.Release();
            Object.Destroy(_surface);
        }
        if (_blend) Object.Destroy(_blend);
    }
}
