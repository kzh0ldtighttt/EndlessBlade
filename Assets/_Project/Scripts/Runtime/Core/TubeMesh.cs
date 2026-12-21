using UnityEngine;

/// <summary>축 = 로컬 z, 길이 0~1인 두꺼운 관(바깥 반지름 outer, 안쪽 반지름 inner) 메시. 숫돌 돌 원판 미리보기용(축봉·허브 자리는 비움).</summary>
public static class TubeMesh
{
    public static Mesh Build(float outer, float inner, int segments = 32)
    {
        int n = segments + 1;
        var v = new Vector3[n * 8];
        var nr = new Vector3[v.Length];
        var tris = new int[segments * 24];
        int t = 0;
        // 면 4개: 바깥 벽, 안쪽 벽, 앞 뚜껑(z=0), 뒤 뚜껑(z=1). 각 면 = 링 두 개
        for (int f = 0; f < 4; f++)
        {
            for (int i = 0; i < n; i++)
            {
                float a = i * Mathf.PI * 2f / segments;
                var d = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                int b = f * n * 2 + i;
                switch (f)
                {
                    case 0: v[b] = d * outer; v[b + n] = d * outer + Vector3.forward; nr[b] = nr[b + n] = d; break;
                    case 1: v[b] = d * inner; v[b + n] = d * inner + Vector3.forward; nr[b] = nr[b + n] = -d; break;
                    case 2: v[b] = d * inner; v[b + n] = d * outer; nr[b] = nr[b + n] = Vector3.back; break;
                    default: v[b] = d * inner + Vector3.forward; v[b + n] = d * outer + Vector3.forward; nr[b] = nr[b + n] = Vector3.forward; break;
                }
            }
            bool flip = f == 0 || f == 2;   // 바깥 벽·앞 뚜껑은 반대로 감아 바깥을 향하게
            for (int i = 0; i < segments; i++)
            {
                int a0 = f * n * 2 + i, a1 = a0 + 1, b0 = a0 + n, b1 = b0 + 1;
                if (flip) { tris[t++] = a0; tris[t++] = b1; tris[t++] = b0; tris[t++] = a0; tris[t++] = a1; tris[t++] = b1; }
                else { tris[t++] = a0; tris[t++] = b0; tris[t++] = b1; tris[t++] = a0; tris[t++] = b1; tris[t++] = a1; }
            }
        }
        var mesh = new Mesh { name = "WheelWidthPreview" };
        mesh.vertices = v;
        mesh.normals = nr;
        mesh.triangles = tris;
        mesh.RecalculateBounds();
        return mesh;
    }
}
