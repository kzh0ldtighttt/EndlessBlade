using UnityEngine;

/// <summary>타격마다 원석 표면에서 칼날 텍스처로 보간한다. 원석 텍스처가 있으면 원석 UV(UV0)를 그대로 두고 칼날 텍스처를 원석 UV로 한 번 구워 섞고,
/// 없으면 원석 UV를 가장 가까운 칼날 UV로 바꿔 칼날 텍스처 위에 회색 알갱이를 덮는다. 칼날 노멀 맵은 원석 표면 기준으로 바꿔 구운 것(OreNormalBake)을 같은 진행도로 평평한 노멀에서 섞는다.
/// 광맥 금속성·거칠기 맵(은·금)도 같은 진행도로 칼날 쪽(맵 없음 = 흰색, 계수만)으로 섞어 마지막 교체 때 광맥 반사가 한 번에 사라지지 않게 한다.</summary>
public sealed class OreSurfaceBlend
{
    static readonly int BaseTexture = Shader.PropertyToID("baseColorTexture");
    static readonly int Progress = Shader.PropertyToID("_Progress");
    static readonly int BladeTex = Shader.PropertyToID("_BladeTex");
    static readonly int UseOre = Shader.PropertyToID("_UseOre");
    static readonly int NormalTexture = Shader.PropertyToID("normalTexture");
    const int BlendPass = 0, BakePass = 1, DilatePass = 2, DilateSteps = 6;
    readonly Material _blend, _ormBlend;
    readonly Texture _oreOrm;
    readonly RenderTexture _orm;
    readonly Texture _bladeTexture;
    readonly RenderTexture _surface, _bladeInOre;
    readonly Texture _oreTexture;
    readonly Mesh _rock;
    readonly Vector2[] _uv;
    readonly Texture _normalMap;
    Renderer _renderer;
    readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();
    OreNormalBake _normal;
    float _shown = -1f;

    /// <summary>광맥 맵을 진행도만큼 칼날 쪽으로 섞은 결과(원석 UV). oreOrm을 안 넘겼으면 null.</summary>
    public Texture Orm => _orm;

    /// <summary>색 텍스처를 굽는다(보이는 원석에는 Bind 때 붙음).</summary>
    /// <param name="map">미리 계산한 Map(null = 지금 계산)</param>
    public OreSurfaceBlend(Material bladeMaterial, Mesh rock, DesignShape shape, ushort[] map, Texture oreTexture, Texture oreOrm)
    {
        _rock = rock;
        _bladeTexture = bladeMaterial.GetTexture(BaseTexture);
        _normalMap = bladeMaterial.GetTexture(NormalTexture);
        var shader = Resources.Load<Shader>("ForgingSurfaceBlend");
        var bladeUV = shape.Blade.uv;
        if (!shader || !_bladeTexture || bladeUV.Length != shape.Points.Length) return;

        map ??= Map(shape.Final, shape.Points);
        var uv = _uv = new Vector2[map.Length];
        for (int i = 0; i < uv.Length; i++) uv[i] = bladeUV[map[i]];
        _blend = new Material(shader);
        _oreTexture = oreTexture;
        var source = oreTexture ? oreTexture : _bladeTexture;
        int width = Mathf.Min(512, source.width);
        int height = Mathf.Min(512, source.height);
        if (oreTexture)
        {
            rock.SetUVs(1, uv);
            _bladeInOre = Bake(_blend, BakePass, rock, _bladeTexture, width, height, RenderTextureReadWrite.Default, "Blade in ore UV");
            _blend.SetTexture(BladeTex, _bladeInOre);
            _blend.SetFloat(UseOre, 1f);
        }
        _surface = Target("Forging surface", width, height, RenderTextureReadWrite.Default);
        if (!oreOrm) return;
        _oreOrm = oreOrm;
        _ormBlend = new Material(shader);
        _ormBlend.SetTexture(BladeTex, Texture2D.whiteTexture);   // shortcut: 칼날 재질에 ORM 텍스처가 없어 흰색(계수만), 생기면 기본색처럼 원석 UV로 구울 것
        _ormBlend.SetFloat(UseOre, 1f);
        _orm = Target("Forging metal roughness", width, height, RenderTextureReadWrite.Linear);
    }

    /// <summary>원석 꼭짓점(마지막 형태)마다 가장 가까운 칼날 꼭짓점.</summary>
    public static ushort[] Map(Vector3[] target, Vector3[] blade)
    {
        var map = new ushort[target.Length];
        for (int i = 0; i < map.Length; i++)
        {
            float nearest = float.PositiveInfinity;
            for (int j = 0; j < blade.Length; j++)
            {
                float distance = (blade[j] - target[i]).sqrMagnitude;
                if (distance >= nearest) continue;
                nearest = distance;
                map[i] = (ushort)j;
            }
        }
        return map;
    }

    /// <summary>칼날 노멀 맵을 원석 표면 기준으로 굽는다. map = 미리 계산한 OreNormalBake.Map(null = 지금 계산).</summary>
    public void BakeNormal(DesignShape shape, ushort[] map)
    {
        int n = shape.Points.Length;
        if (!_blend || !_oreTexture || !_normalMap || shape.Blade.normals.Length != n || shape.Blade.tangents.Length != n) return;
        _normal = new OreNormalBake(_blend.shader, _rock, shape, map, _normalMap, _surface.width, _surface.height);
    }

    /// <summary>준비한 텍스처를 보이는 원석에 붙인다. 바로 뒤에 Apply를 부를 것.</summary>
    public void Bind(Renderer renderer)
    {
        _renderer = renderer;
        _shown = -1f;
        if (!_blend) return;
        if (!_oreTexture) { _rock.uv = _uv; return; }
        renderer.GetPropertyBlock(_block);
        _block.SetTexture(NormalTexture, _normal != null ? _normal.Texture : Texture2D.normalTexture);
        renderer.SetPropertyBlock(_block);
    }

    internal static RenderTexture Target(string name, int width, int height, RenderTextureReadWrite space) => new RenderTexture(width, height, 0, RenderTextureFormat.ARGB32, space)
    {
        name = name,
        filterMode = FilterMode.Trilinear,
        useMipMap = true,
        autoGenerateMips = true
    };

    public void Apply(float progress)
    {
        if (!_blend || progress == _shown) return;   // 한 타 변화(1/목표 타수)도 바로 보이게, 변형 중에만 불림
        _shown = progress;
        _renderer.GetPropertyBlock(_block);
        if (progress >= 1f && !_oreTexture) _block.SetTexture(BaseTexture, _bladeTexture);
        else
        {
            _blend.SetFloat(Progress, progress);
            var active = RenderTexture.active;
            Graphics.Blit(_oreTexture ? _oreTexture : _bladeTexture, _surface, _blend, BlendPass);
            if (_orm)
            {
                _ormBlend.SetFloat(Progress, progress);
                Graphics.Blit(_oreOrm, _orm, _ormBlend, BlendPass);
            }
            RenderTexture.active = active;
            _normal?.Apply(progress);
            _block.SetTexture(BaseTexture, _surface);
        }
        _renderer.SetPropertyBlock(_block);
    }

    /// <summary>원석 메시를 UV0 공간에 pass로 그려 source(칼날 UV1)를 원석 UV로 굽고 빈 곳을 채운다(시작 때 한 번).</summary>
    internal static RenderTexture Bake(Material material, int pass, Mesh rock, Texture source, int width, int height, RenderTextureReadWrite space, string name)
    {
        var rt = new RenderTexture(width, height, 0, RenderTextureFormat.ARGB32, space) { name = name, filterMode = FilterMode.Bilinear };
        var tmp = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32, space);
        var active = RenderTexture.active;
        Graphics.SetRenderTarget(rt);
        GL.Clear(true, true, Color.clear);
        material.SetTexture("_MainTex", source);
        material.SetPass(pass);
        Graphics.DrawMeshNow(rock, Matrix4x4.identity);
        for (int i = 0; i < DilateSteps; i++)
        {
            Graphics.Blit(rt, tmp, material, DilatePass);
            Graphics.Blit(tmp, rt, material, DilatePass);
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
        if (_orm)
        {
            _orm.Release();
            Object.Destroy(_orm);
        }
        _normal?.Dispose();
        if (_blend) Object.Destroy(_blend);
        if (_ormBlend) Object.Destroy(_ormBlend);
    }
}
