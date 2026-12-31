using UnityEngine;

/// <summary>손가락 하나의 뼈 사슬(마디 3개 + 끝점). 뿌리는 장갑 기준 회전(벌림·맞섬)으로, 각 마디는 경첩 축 하나로만 굽는다.
/// 축은 바인드 자세에서 구해 마디를 따라가므로, 엄지는 뿌리가 손바닥 아래로 돌면 나머지 마디가 저절로 손잡이를 가로질러 굽는다.</summary>
public sealed class FingerChain
{
    public const int Joints = 3;
    const int Steps = 18, Refine = 5;

    readonly Transform _root;
    readonly Transform[] _bones = new Transform[Joints + 1];
    readonly Quaternion[] _bind = new Quaternion[Joints];
    readonly Vector3[] _hinge = new Vector3[Joints];
    readonly Quaternion _rest;   // 첫 마디의 바인드 회전(장갑 로컬)
    readonly Vector3 _max;
    readonly float _radius;

    /// <summary>마디 시작점(장갑 로컬).</summary>
    public Vector3 Point(int joint) => _root.InverseTransformPoint(_bones[joint].position);

    /// <param name="hinge">굽힘 축(장갑 로컬). 0이면 손등 방향 × 마디 방향(손바닥 쪽으로 굽음)</param>
    public FingerChain(Transform root, string name, Vector3 back, Vector3 hinge, Vector3 max, float radius)
    {
        _root = root;
        _max = max;
        _radius = radius;
        for (int k = 0; k <= Joints; k++) _bones[k] = Deep(root, k < Joints ? name + (k + 1) : name + "_tip");
        for (int k = 0; k < Joints; k++)
        {
            _bind[k] = _bones[k].localRotation;
            var axis = hinge == Vector3.zero ? Vector3.Cross(back, Point(k + 1) - Point(k)).normalized : hinge;
            _hinge[k] = Quaternion.Inverse(_bones[k].rotation) * root.TransformDirection(axis);
        }
        _rest = Quaternion.Inverse(root.rotation) * _bones[0].rotation;
    }

    /// <summary>뿌리를 turn(장갑 로컬)만큼 돌리고 마디를 curl(0 = 폄, 1 = 최대 각도)만큼 굽힌다.</summary>
    public void Pose(Quaternion turn, Vector3 curl)
    {
        for (int k = 0; k < Joints; k++)
        {
            var bend = Quaternion.AngleAxis(curl[k] * _max[k], _hinge[k]);
            _bones[k].localRotation = k == 0 ? _bind[0] * Quaternion.Inverse(_rest) * turn * _rest * bend : _bind[k] * bend;
        }
    }

    /// <summary>뿌리 쪽 마디부터 차례로, 그 마디부터 손끝까지가 손잡이에 닿을 때까지 굽힌 값.</summary>
    public Vector3 Wrap(in HandleRods rods, Quaternion turn)
    {
        var curl = Vector3.zero;
        for (int k = 0; k < Joints; k++)
        {
            if (_max[k] <= 0f) continue;
            float free = 0f, hit = -1f;
            for (int i = 0; i <= Steps && hit < 0f; i++)
            {
                curl[k] = i / (float)Steps;
                if (Touches(rods, turn, curl, k)) hit = curl[k]; else free = curl[k];
            }
            for (int i = 0; i < Refine && hit > 0f; i++)   // 손잡이 간격이 조금씩 변할 때 손가락이 끊겨 움직이지 않게
            {
                curl[k] = (free + hit) * 0.5f;
                if (Touches(rods, turn, curl, k)) hit = curl[k]; else free = curl[k];
            }
            curl[k] = free;
        }
        return curl;
    }

    /// <summary>이 자세에서 손끝과 point(장갑 로컬) 사이의 거리.</summary>
    public float TipGap(Quaternion turn, Vector3 curl, Vector3 point)
    {
        Pose(turn, curl);
        return (Point(Joints) - point).magnitude;
    }

    bool Touches(in HandleRods rods, Quaternion turn, Vector3 curl, int from)
    {
        Pose(turn, curl);
        for (int k = from; k < Joints; k++)
        {
            Vector3 a = Point(k), b = Point(k + 1);
            for (float s = 0.5f; s <= 1f; s += 0.25f)
                if (rods.Touches(Vector3.Lerp(a, b, s), _radius)) return true;
        }
        return false;
    }

    public static Transform Deep(Transform t, string name)
    {
        if (t.name == name) return t;
        foreach (Transform c in t)
        {
            var found = Deep(c, name);
            if (found) return found;
        }
        return null;
    }
}
