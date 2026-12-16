using UnityEngine;

/// <summary>집게 팔 하나의 손잡이 대(리벳 뒤쪽)를 휘게 한다. 턱·리벳 쪽은 팔 각도 그대로 통짜로 돌고,
/// 손이 쥐는 끝은 따로 정한 작은 각도에 머물러, 두꺼운 소재를 물어도 손잡이가 손이 쥘 수 있는 간격을 넘지 않는다.</summary>
public sealed class TongsReins
{
    readonly Transform _arm;
    readonly Quaternion _rest;
    readonly Mesh _mesh;
    readonly Vector3[] _source, _sourceNormals, _vertices, _normals;
    readonly float[] _weights;   // 0 = 팔 각도 그대로, 1 = 손잡이 각도

    /// <param name="bend">휘기 시작하는 거리(x)와 끝나는 거리(y), 리벳에서 손잡이 쪽으로(m)</param>
    public TongsReins(Transform arm, Vector2 bend)
    {
        _arm = arm;
        _rest = arm.localRotation;
        _mesh = arm.GetComponent<MeshFilter>().mesh;
        _mesh.MarkDynamic();
        _source = _mesh.vertices;
        _vertices = _mesh.vertices;
        _sourceNormals = _mesh.normals;
        _normals = _mesh.normals;
        _weights = new float[_source.Length];
        for (int i = 0; i < _source.Length; i++)
            _weights[i] = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-bend.x, -bend.y, (_rest * Vector3.Scale(_source[i], arm.localScale)).z));
    }

    /// <summary>팔을 리벳 축(모델 로컬 y)으로 jaw(도) 돌리고, 손잡이 끝은 handle(도)만 돈 자리에 둔다.</summary>
    public void Set(float jaw, float handle)
    {
        _arm.localRotation = Quaternion.AngleAxis(jaw, Vector3.up) * _rest;
        var scale = Matrix4x4.Scale(_arm.localScale);
        var delta = scale.inverse * Matrix4x4.Rotate(Quaternion.Inverse(_rest) * Quaternion.AngleAxis(handle - jaw, Vector3.up) * _rest) * scale;
        var normal = delta.inverse.transpose;
        for (int i = 0; i < _source.Length; i++)
        {
            float w = _weights[i];
            if (w <= 0f) continue;
            _vertices[i] = Vector3.Lerp(_source[i], delta.MultiplyVector(_source[i]), w);
            _normals[i] = Vector3.Lerp(_sourceNormals[i], normal.MultiplyVector(_sourceNormals[i]), w).normalized;
        }
        _mesh.vertices = _vertices;
        _mesh.normals = _normals;
        _mesh.RecalculateBounds();
    }

    public void Dispose() => Object.Destroy(_mesh);
}
