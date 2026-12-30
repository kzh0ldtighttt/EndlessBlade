using UnityEngine;

/// <summary>손에서 놓여 남이 대신 치울 수 있는 도구(집게·망치). 조수가 Lend로 가져가 Stow(거치대)나 Drop(다른 자리)으로 끝낸다.</summary>
public interface IHandTool
{
    Transform transform { get; }
    Collider Touch { get; }
    /// <summary>손에서 떨어져 바닥이나 설비 위에 있음(거치대, 잠시 세워 둔 것은 아님).</summary>
    bool Dropped { get; }
    /// <summary>거치대의 원래 자리(거치대를 옮기면 함께 바뀜).</summary>
    Vector3 RestPosition { get; }
    void Lend();
    void Stow();
    void Drop();
}
