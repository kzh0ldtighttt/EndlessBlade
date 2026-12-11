using UnityEngine;

/// <summary>바닥 안개(자식 "Fog*" 렌더러) 농도를 인스펙터 슬라이더로 조절한다. 편집 모드에서도 바로 반영된다.</summary>
[ExecuteAlways]
public class StageFogControl : MonoBehaviour
{
    [Tooltip("0 = 안개 없음, 0.45 = 기본, 높을수록 짙다")]
    [SerializeField, Range(0f, 2f)] float density = 0.45f;

    static readonly int DensityId = Shader.PropertyToID("_Density");
    MaterialPropertyBlock _mpb;
    float _applied = -1f;

    void OnEnable() { _applied = -1f; }
    void OnValidate() { _applied = -1f; }

    void LateUpdate()
    {
        if (Mathf.Approximately(_applied, density)) return;
        _applied = density;
        _mpb ??= new MaterialPropertyBlock();
        foreach (var r in GetComponentsInChildren<Renderer>(true))
        {
            if (!r.name.StartsWith("Fog")) continue;
            r.GetPropertyBlock(_mpb);
            _mpb.SetFloat(DensityId, density);
            r.SetPropertyBlock(_mpb);
        }
    }
}
