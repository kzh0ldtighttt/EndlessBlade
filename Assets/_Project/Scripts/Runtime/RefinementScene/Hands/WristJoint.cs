using UnityEngine;

/// <summary>장갑 소매(cuff 뼈)를 손목에서 꺾어 팔꿈치 쪽으로 잇는다. 손은 손잡이를 쥔 그대로 두고 팔뚝만 돌며, 사람 손목이 꺾이는 범위를 넘지 않는다.</summary>
public sealed class WristJoint
{
    readonly Transform _cuff;
    readonly Quaternion _rest;
    readonly Vector3 _armLocal;   // 편 손목에서 손목 → 팔꿈치 방향(cuff 부모 로컬)

    public WristJoint(Transform glove, Vector3 armLocal)
    {
        _cuff = FingerChain.Deep(glove, "cuff");
        _rest = _cuff.localRotation;
        _armLocal = _cuff.parent.InverseTransformDirection(glove.TransformDirection(armLocal));
    }

    /// <summary>소매를 elbow(월드) 쪽으로 최대 maxAngle(도)까지 꺾는다. weight 0 = 편 손목.</summary>
    public void Aim(Vector3 elbow, float maxAngle, float weight)
    {
        var to = _cuff.parent.InverseTransformDirection(elbow - _cuff.position);
        var bend = Quaternion.FromToRotation(_armLocal, to);
        _cuff.localRotation = Quaternion.RotateTowards(Quaternion.identity, bend, maxAngle * weight) * _rest;
    }
}
