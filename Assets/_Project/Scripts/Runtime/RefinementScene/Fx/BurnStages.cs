using System;
using UnityEngine;

/// <summary>장작이 탄 정도(0~1)에 따른 모습의 단계표와 갈아 끼우기. 단계를 넘을 때만 모델을 바꾸고, 모델은 모두 길이축과 아랫면 가운데가 같아 자리가 튀지 않는다.
/// 납작해지는 단계(flatFrom부터)는 장작이 어떻게 굴러 있든 아랫면이 아래를 보게 하고, 마지막에는 재가 폭삭 주저앉은 뒤 사라진다.</summary>
[Serializable]
public sealed class BurnStages
{
    [Serializable]
    public struct Stage
    {
        public Mesh mesh;
        public Material material;
        [Tooltip("탄 정도가 이 값부터")]
        [Range(0f, 1f)] public float from;
        [Tooltip("모델 높이(새 장작 지름 대비). 위에 얹힌 장작이 이만큼 내려앉음")]
        [Range(0.05f, 1f)] public float thickness;
    }

    [Tooltip("생장작 → 그을림 → 갈라진 숯 → 무너진 숯 → 재(from이 커지는 순서)")]
    [SerializeField] Stage[] stages;
    [Tooltip("이 단계(0부터)부터 아랫면을 항상 아래로")]
    [SerializeField, Min(0)] int flatFrom = 3;
    [Tooltip("탄 정도가 이 값부터 재가 주저앉기 시작")]
    [SerializeField, Range(0.8f, 1f)] float crumbleFrom = 0.97f;
    [Tooltip("다 주저앉았을 때 남은 높이(마지막 모델 대비)")]
    [SerializeField, Range(0.02f, 1f)] float crumbled = 0.1f;

    static readonly Quaternion AlongZ = Quaternion.Euler(0f, 90f, 0f);   // 모델의 길이 = x, 장작의 길이 = z

    public int Of(float burnt)
    {
        int stage = 0;
        while (stage + 1 < stages.Length && burnt >= stages[stage + 1].from) stage++;
        return stage;
    }

    public float Thickness(int stage) => stages[stage].thickness;

    public void Swap(Renderer wood, int stage)
    {
        wood.GetComponent<MeshFilter>().sharedMesh = stages[stage].mesh;
        wood.sharedMaterial = stages[stage].material;
    }

    /// <summary>장작(log, 원점 = 가운데) 안에서 모델이 놓일 자세. 원점에서 radius만큼 떨어진 아랫면이 고정점이다.</summary>
    public void Pose(Transform log, Transform wood, int stage, float burnt, float radius)
    {
        var roll = Quaternion.identity;
        if (stage >= flatFrom)
        {
            var up = Quaternion.Inverse(log.rotation) * Vector3.up;
            roll = Quaternion.AngleAxis(Mathf.Atan2(-up.x, up.y) * Mathf.Rad2Deg, Vector3.forward);
        }
        wood.localPosition = roll * Vector3.down * radius;
        wood.localRotation = roll * AlongZ;
        wood.localScale = new Vector3(1f, Mathf.Lerp(1f, crumbled, Mathf.InverseLerp(crumbleFrom, 1f, burnt)), 1f);
    }
}
