using System.Collections.Generic;
using UnityEngine;

/// <summary>연마대 숫돌 홈(씬 연결): 숫돌을 크랭크 반대쪽(연마대 로컬 -x)으로 넓힌 만큼 홈을 길게 판다.
/// 기본 폭(grow 0)은 원래 연마대 그대로 두고 바닥만 깐다. 넓히면 연마대 메시 복사본에서 새 홈 자리(상자) 안을 잘라 내고(Core/SlotCut, 상판이 접히지 않음)
/// 그 자리에 옆벽 2개·끝벽·바닥을 세운다(연마대 재질의 벽 색 한 점). 좌표는 모두 이 오브젝트(연마대 루트) 로컬.</summary>
public class GrindSlot : MonoBehaviour
{
    [SerializeField] MeshFilter station;

    [Header("홈(로컬)")]
    [Tooltip("기본 폭일 때 크랭크 반대쪽 벽 x(숫돌 면에서 약 15mm 바깥)")]
    [SerializeField] float wallX = 0.623f;
    [Tooltip("잘라 내는 상자의 숫돌 쪽 끝 x(원래 벽 안쪽까지)")]
    [SerializeField] float cutEndX = 0.645f;
    [Tooltip("새 옆벽이 이어지는 숫돌 쪽 끝 x(기둥 시작)")]
    [SerializeField] float wallEndX = 0.657f;
    [Tooltip("홈 반폭 |z|(숫돌이 상판 높이에서 차지하는 반폭 0.171 + 여유)")]
    [SerializeField] float halfZ = 0.195f;
    [SerializeField] float floorY = 0.445f;
    [Tooltip("새 벽 윗변(상판 높이)")]
    [SerializeField] float topY = 0.608f;
    [Tooltip("잘라 내는 상자 윗변(상판 위 울퉁불퉁한 곳까지)")]
    [SerializeField] float cutTopY = 0.64f;
    [Tooltip("크랭크 쪽 벽 x(바닥 끝)")]
    [SerializeField] float floorFarX = 0.726f;
    [Tooltip("바닥 반폭 |z|")]
    [SerializeField] float floorHalfZ = 0.21f;

    Mesh _source, _cut, _liner;
    Vector2 _wallUv;
    readonly List<Vector3> _pos = new List<Vector3>(), _nrm = new List<Vector3>();
    readonly List<Vector2> _uv = new List<Vector2>();
    readonly List<Vector4> _tan = new List<Vector4>();
    readonly List<int> _tris = new List<int>();

    void Awake()
    {
        _source = station.sharedMesh;
        var verts = _source.vertices;
        var probe = new Vector3(wallX + 0.005f, floorY, 0f);
        int nearest = 0;
        for (int i = 1; i < verts.Length; i++) if ((verts[i] - probe).sqrMagnitude < (verts[nearest] - probe).sqrMagnitude) nearest = i;
        var uvs = _source.uv;
        _wallUv = nearest < uvs.Length ? uvs[nearest] : Vector2.zero;   // 원래 홈 벽 아래쪽 색으로 새 벽·바닥을 칠함
        _liner = new Mesh { name = "GrindSlotLiner" };
        var liner = new GameObject("GrindSlotLiner");
        liner.transform.SetParent(transform, false);
        liner.AddComponent<MeshFilter>().sharedMesh = _liner;
        liner.AddComponent<MeshRenderer>().sharedMaterial = station.GetComponent<Renderer>().sharedMaterial;
        Apply(0f);
    }

    void OnDestroy()
    {
        if (_cut) Destroy(_cut);
        Destroy(_liner);
    }

    /// <summary>홈을 기본에서 grow(m)만큼 크랭크 반대쪽으로 늘린 모양으로 바꾼다(0 = 원래 연마대 + 바닥).</summary>
    public void Apply(float grow)
    {
        float near = wallX - grow;
        if (grow <= 0f) station.sharedMesh = _source;
        else
        {
            var box = new Bounds();
            box.SetMinMax(new Vector3(near, floorY - 0.002f, -halfZ), new Vector3(cutEndX, cutTopY, halfZ));
            SlotCut.Cut(_source.vertices, _source.normals, _source.uv, _source.tangents, _source.triangles, box, _pos, _nrm, _uv, _tan, _tris);
            if (!_cut) _cut = new Mesh { name = _source.name + " (홈 조절)" };
            _cut.Clear();
            _cut.SetVertices(_pos);
            if (_nrm.Count == _pos.Count) _cut.SetNormals(_nrm);
            if (_uv.Count == _pos.Count) _cut.SetUVs(0, _uv);
            if (_tan.Count == _pos.Count) _cut.SetTangents(_tan);
            _cut.SetTriangles(_tris, 0);
            _cut.RecalculateBounds();
            station.sharedMesh = _cut;
        }
        BuildLiner(near, grow > 0f);
    }

    void BuildLiner(float near, bool walls)
    {
        _pos.Clear(); _nrm.Clear(); _uv.Clear(); _tris.Clear();
        Quad(new Vector3(near, floorY, -floorHalfZ), new Vector3(near, floorY, floorHalfZ), new Vector3(floorFarX, floorY, floorHalfZ), new Vector3(floorFarX, floorY, -floorHalfZ), Vector3.up);
        if (walls)
        {
            Quad(new Vector3(near, floorY, halfZ), new Vector3(near, topY, halfZ), new Vector3(wallEndX, topY, halfZ), new Vector3(wallEndX, floorY, halfZ), Vector3.back);
            Quad(new Vector3(near, floorY, -halfZ), new Vector3(near, topY, -halfZ), new Vector3(wallEndX, topY, -halfZ), new Vector3(wallEndX, floorY, -halfZ), Vector3.forward);
            Quad(new Vector3(near, floorY, -halfZ), new Vector3(near, topY, -halfZ), new Vector3(near, topY, halfZ), new Vector3(near, floorY, halfZ), Vector3.right);
        }
        _liner.Clear();
        _liner.SetVertices(_pos);
        _liner.SetNormals(_nrm);
        _liner.SetUVs(0, _uv);
        _liner.SetTriangles(_tris, 0);
        _liner.RecalculateBounds();
    }

    /// <summary>네 점 사각형, normal 쪽에서 보이게 감음.</summary>
    void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal)
    {
        if (Vector3.Dot(Vector3.Cross(b - a, c - a), normal) < 0f) (b, d) = (d, b);
        int s = _pos.Count;
        _pos.Add(a); _pos.Add(b); _pos.Add(c); _pos.Add(d);
        for (int i = 0; i < 4; i++) { _nrm.Add(normal); _uv.Add(_wallUv); }
        _tris.Add(s); _tris.Add(s + 1); _tris.Add(s + 2); _tris.Add(s); _tris.Add(s + 2); _tris.Add(s + 3);
    }
}
