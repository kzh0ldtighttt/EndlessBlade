using System;
using UnityEngine;

/// <summary>장작이 탄 정도(0~1)에 따른 모습의 단계표와 그 사이 잇기. 모델 하나의 블렌드 셰이프와 셰이더의 단계 섞기로 이웃한 두 단계 사이를 끊김 없이 지나간다. 단계 자리(stage)는 0 = 생장작 … 4 = 재이고 소수는 그 사이다.
/// 모델은 단계마다 길이축과 아랫면 가운데가 같아 자리가 튀지 않는다. 납작해지기 전에 아랫면이 서서히 아래로 돌고, 마지막에는 재가 폭삭 주저앉은 뒤 사라진다.</summary>
[Serializable]
public sealed class BurnStages
{
    [Serializable]
    public struct Stage
    {
        [Tooltip("탄 정도가 이 값일 때 이 단계의 모습(그 사이는 섞임)")]
        [Range(0f, 1f)] public float from;
        [Tooltip("모델 높이(새 장작 지름 대비). 위에 얹힌 장작이 이만큼 내려앉음")]
        [Range(0.05f, 1f)] public float thickness;
    }

    [Tooltip("생장작 → 그을림 → 갈라진 숯 → 무너진 숯 → 재(from이 커지는 순서, 모델의 블렌드 셰이프·텍스처 층과 같은 순서)")]
    [SerializeField] Stage[] stages;
    [Tooltip("아랫면이 아래로 도는 구간(단계 자리, 시작~끝). 위가 패인 단계(2)까지 끝나야 함")]
    [SerializeField] Vector2 turn = new Vector2(0.5f, 2f);
    [Tooltip("탄 정도가 이 값부터 재가 주저앉기 시작")]
    [SerializeField, Range(0.8f, 1f)] float crumbleFrom = 0.97f;
    [Tooltip("다 주저앉았을 때 남은 높이(마지막 모델 대비)")]
    [SerializeField, Range(0.02f, 1f)] float crumbled = 0.1f;

    static readonly Quaternion AlongZ = Quaternion.Euler(0f, 90f, 0f);   // 모델의 길이 = x, 장작의 길이 = z

    /// <summary>탄 정도 burnt의 단계 자리(0~마지막 단계, 소수).</summary>
    public float At(float burnt)
    {
        int i = 0;
        while (i + 2 < stages.Length && burnt >= stages[i + 1].from) i++;
        return i + Mathf.InverseLerp(stages[i].from, stages[i + 1].from, burnt);
    }

    /// <summary>남은 두께(새 장작 = 1). 재가 주저앉는 만큼까지.</summary>
    public float Thickness(float burnt)
    {
        float stage = At(burnt);
        int i = Mathf.Min((int)stage, stages.Length - 2);
        return Mathf.Lerp(stages[i].thickness, stages[i + 1].thickness, stage - i) * Height(burnt);
    }

    float Height(float burnt) => Mathf.Lerp(1f, crumbled, Mathf.InverseLerp(crumbleFrom, 1f, burnt));

    /// <summary>모델의 형태를 단계 자리에 맞춘다(셰이프 0 = 단계 1).</summary>
    public void Shape(SkinnedMeshRenderer wood, float stage)
    {
        for (int i = 1; i < stages.Length; i++) wood.SetBlendShapeWeight(i - 1, Mathf.Max(0f, 1f - Mathf.Abs(stage - i)));
    }

    /// <summary>장작(log, 원점 = 가운데) 안에서 모델이 놓일 자세. 원점에서 radius만큼 떨어진 아랫면이 고정점이다.</summary>
    /// <param name="down">아랫면이 아래를 보려면 돌아야 할 각도(도). 장작마다 이어서 넘겨, 반 바퀴 근처에서 반대로 튀지 않게 한다</param>
    public void Pose(Transform log, Transform wood, float burnt, float radius, ref float down)
    {
        float share = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(turn.x, turn.y, At(burnt)));
        if (share > 0f)
        {
            var up = Quaternion.Inverse(log.rotation) * Vector3.up;
            down += Mathf.DeltaAngle(down, Mathf.Atan2(-up.x, up.y) * Mathf.Rad2Deg);
        }
        else down = 0f;
        var roll = Quaternion.AngleAxis(down * share, Vector3.forward);
        wood.localPosition = roll * Vector3.down * radius;
        wood.localRotation = roll * AlongZ;
        wood.localScale = new Vector3(1f, Height(burnt), 1f);
    }
}
