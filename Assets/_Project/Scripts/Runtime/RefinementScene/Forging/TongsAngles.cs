using UnityEngine;

/// <summary>집게 각도 계산(상태 없음): 다가가는 각도, 들고 다니는 각도, 턱이 소재 두께를 무는 회전.</summary>
public static class TongsAngles
{
    /// <summary>시선 sight의 수평 방향보다 오른쪽으로 yaw, 아래로 pitch(도)만큼 향한 각도(카메라 왼쪽 아래에서 뻗어 나옴).</summary>
    public static Quaternion Aim(Vector3 sight, float yaw, float pitch)
    {
        sight.y = 0f;
        if (sight.sqrMagnitude < 1e-6f) sight = Vector3.forward;
        return Quaternion.LookRotation(Quaternion.AngleAxis(yaw, Vector3.up) * sight, Vector3.up) * Quaternion.Euler(pitch, 0f, 0f);
    }

    /// <summary>위에서 볼 때 from에서 to까지 시계 방향 각도(도).</summary>
    public static float Between(Vector3 from, Vector3 to) => Mathf.DeltaAngle(Yaw(from), Yaw(to));

    /// <summary>들고 다닐 집게 각도(몸 기준): 문 순간의 level 그대로. 긴 소재는 끝이 longYaw(도)를 향하게 집게째 수평으로 돌리되 집게가 정면에서 turn 넘게 벗어나지 않게 한다.</summary>
    public static Quaternion Heading(Quaternion level, Quaternion grasp, bool isLong, float longYaw, float turn)
    {
        if (!isLong) return level;
        float tongs = Yaw(level * Vector3.forward), skew = Yaw(level * grasp * Vector3.forward) - tongs;
        float to = Mathf.Clamp(Mathf.DeltaAngle(skew, longYaw), -turn, turn);
        return Quaternion.AngleAxis(Mathf.DeltaAngle(tongs, to), Vector3.up) * level;
    }

    /// <summary>소재 두께 방향(up)이 집게 위쪽에서 길이 축으로 돌아간 각도(도). 턱은 180도 돌려 물어도 같으므로 current에 가장 가까운 쪽을 골라 손이 뒤집히지 않게 한다.
    /// 처음 물 때 기준은 -45(손등이 위·바깥을 보는 범위의 가운데).</summary>
    public static float BiteRoll(Vector3 tongsUp, Vector3 up, Vector3 axis, float current)
    {
        float a = Vector3.SignedAngle(Vector3.ProjectOnPlane(tongsUp, axis), Vector3.ProjectOnPlane(up, axis), axis);
        return Mathf.Round(a + 180f * Mathf.Round((current - a) / 180f));   // 매 프레임 미세 변화로 턱이 계속 깨어나지 않게
    }

    static float Yaw(Vector3 v) => Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg;
}
