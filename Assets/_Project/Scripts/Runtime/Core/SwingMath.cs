using UnityEngine;

/// <summary>1인칭 검 휘두르기·찌르기 자세 계산. 방향은 모두 카메라 로컬, 검 로컬 +y = 칼끝, +x = 날.</summary>
public static class SwingMath
{
    /// <summary>기본 칼날 방향을 움직임 방향으로 기울인다. 빠를수록 많이, fullSpeed에서 lean만큼.</summary>
    public static Vector3 BladeDir(Vector3 rest, Vector3 velocity, float lean, float fullSpeed)
    {
        float speed = velocity.magnitude;
        if (speed < 1e-4f) return rest.normalized;
        return (rest.normalized + velocity / speed * (lean * Mathf.Clamp01(speed / fullSpeed))).normalized;
    }

    /// <summary>칼끝(+y)이 bladeDir을 향하고, 칼날 축으로 roll도만큼 돌린 회전.
    /// roll 0 = 검 면이 화면을 향함(날은 좌우), 90 = 날이 위(검 면은 옆).
    /// 날을 움직임 방향으로 돌리면 칼날 축 방향 스와이프에서 검이 갑자기 돌아 보여서 쓰지 않는다.</summary>
    public static Quaternion Orient(Vector3 bladeDir, float roll)
    {
        var r = Vector3.ProjectOnPlane(Vector3.right, bladeDir);
        if (r.sqrMagnitude < 1e-6f) r = Vector3.ProjectOnPlane(Vector3.forward, bladeDir);
        r = Quaternion.AngleAxis(roll, bladeDir) * r.normalized;
        return Quaternion.LookRotation(Vector3.Cross(r, bladeDir), bladeDir);
    }

    /// <summary>찌르기 진행도(0~1) → 뻗은 정도(0→1→0). 앞쪽 peak 구간에 빠르게 뻗고 나머지 동안 부드럽게 돌아온다.</summary>
    /// <summary>카메라 로컬 grip에서 시작해 화면에 tilt도(세로 기준, + = 칼끝이 오른쪽 "/") 기울어 보이는 칼날 방향. lift = 칼끝을 정면에서 위로 든 각도.
    /// 화면 픽셀은 가로·세로 배율이 같아서, 투영한 칼날 선의 화면 방향은 (dx·gz − gx·dz, dy·gz − gy·dz)에 비례한다(dz = 1).</summary>
    public static Vector3 ScreenTiltDir(Vector3 grip, float tilt, float lift)
    {
        float dy = Mathf.Tan(lift * Mathf.Deg2Rad);
        float dx = (Mathf.Tan(tilt * Mathf.Deg2Rad) * (dy * grip.z - grip.y) + grip.x) / Mathf.Max(1e-4f, grip.z);
        return new Vector3(dx, dy, 1f).normalized;
    }

    public static float Thrust(float t, float peak = 0.3f)
    {
        t = Mathf.Clamp01(t);
        if (t < peak) { float a = t / peak; return 1f - (1f - a) * (1f - a); }
        float b = (t - peak) / (1f - peak);
        return 1f - b * b * (3f - 2f * b);
    }
}
