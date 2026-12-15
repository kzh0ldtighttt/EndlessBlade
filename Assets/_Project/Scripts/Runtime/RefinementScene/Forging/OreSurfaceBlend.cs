using UnityEngine;

/// <summary>타격마다 원석 표면에서 칼날 텍스처로 보간한다. 원석 텍스처가 있으면 원석 UV(UV0)를 그대로 두고 칼날 텍스처를 원석 UV로 한 번 구워 섞고,
/// 없으면 원석 UV를 가장 가까운 칼날 UV로 바꿔 칼날 텍스처 위에 회색 알갱이를 덮는다. 노멀 맵은 원석에서 쓰지 않는다(UV가 칼날과 달라서).</summary>
public sealed class OreSurfaceBlend
{
    static readonly int BaseTexture = Shader.PropertyToID("baseColorTexture");
    static readonly int Progress = Shader.PropertyToID("_Progress");
    static readonly int BladeTex = Shader.PropertyToID("_BladeTex");
    static readonly int UseOre = Shader.PropertyToID("_UseOre");
    static readonly int NormalTexture = Shader.PropertyToID("normalTexture");
    const int BlendPass = 0, BakePass = 1, DilatePass = 2, DilateSteps = 6;
    readonly Material _blend;
    readonly Texture _bladeTexture;
    readonly RenderTexture _surface, _bladeInOre;
    readonly Texture _oreTexture;
    readonly Renderer _renderer;
    readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();
    float _shown = -1f;

    public OreSurfaceBlend(Renderer renderer, Mesh rock, Vector3[] target, Vector3[] blade, Vector2[] bladeUV, Texture oreTexture = null)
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
        _blend = new Material(shader);
        _oreTexture = oreTexture;
        var source = oreTexture ? oreTexture : _bladeTexture;
        int width = Mathf.Min(512, source.width);
        int height = Mathf.Min(512, source.height);
        if (oreTexture)
        {
            rock.SetUVs(1, uv);
            _bladeInOre = Bake(rock, width, height);
            _blend.SetTexture(BladeTex, _bladeInOre);
            _blend.SetFloat(UseOre, 1f);
            renderer.GetPropertyBlock(_block);
            _block.SetTexture(NormalTexture, Texture2D.normalTexture);
            renderer.SetPropertyBlock(_block);
        }
        else rock.uv = uv;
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
        if (progress >= 1f && !_oreTexture) _block.SetTexture(BaseTexture, _bladeTexture);
        else
        {
            _blend.SetFloat(Progress, progress);
            var active = RenderTexture.active;
            Graphics.Blit(_oreTexture ? _oreTexture : _bladeTexture, _surface, _blend, BlendPass);
            RenderTexture.active = active;
            _block.SetTexture(BaseTexture, _surface);
        }
        _renderer.SetPropertyBlock(_block);
    }

    /// <summary>원석 메시를 UV0 공간에 그려 칼날 텍스처(UV1)를 원석 UV로 굽고 빈 곳을 채운다(시작 때 한 번).</summary>
    RenderTexture Bake(Mesh rock, int width, int height)
    {
        var rt = new RenderTexture(width, height, 0, RenderTextureFormat.ARGB32) { name = "Blade in ore UV", filterMode = FilterMode.Bilinear };
        var tmp = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32);
        var active = RenderTexture.active;
        Graphics.SetRenderTarget(rt);
        GL.Clear(true, true, Color.clear);
        _blend.SetTexture("_MainTex", _bladeTexture);
        _blend.SetPass(BakePass);
        Graphics.DrawMeshNow(rock, Matrix4x4.identity);
        for (int i = 0; i < DilateSteps; i++)
        {
            Graphics.Blit(rt, tmp, _blend, DilatePass);
            Graphics.Blit(tmp, rt, _blend, DilatePass);
        }
        RenderTexture.ReleaseTemporary(tmp);
        RenderTexture.active = active;
        return rt;
    }

    public void Dispose()
    {
        if (_bladeInOre)
        {
            _bladeInOre.Release();
            Object.Destroy(_bladeInOre);
        }
        if (_surface)
        {
            _surface.Release();
            Object.Destroy(_surface);
        }
        if (_blend) Object.Destroy(_blend);
    }
}
