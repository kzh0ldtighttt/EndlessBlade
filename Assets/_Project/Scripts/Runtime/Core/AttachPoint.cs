using System;
using UnityEngine;

/// <summary>
/// 부착 지점. 소켓(다른 파츠를 받는 자리)과 플러그(자신이 끼워지는 점) 모두에 쓴다.
/// position/euler는 파츠 모델의 로컬 공간, radius는 검 월드 단위(스냅 허용 범위).
/// </summary>
[Serializable]
public class AttachPoint
{
    public string id;
    public Vector3 position;
    public Vector3 euler;
    public float radius = 0.25f;
    public PartSlot accepts;   // 소켓일 때 받을 수 있는 파츠 종류
}
