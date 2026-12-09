using UnityEngine;

/// <summary>미리보기 시점 상태 (순수 로직). 기울기는 고정 범위 안에서만 쓰고, 입력은 검 축 회전(Spin)과 줌만 바꾼다.</summary>
public class OrbitState
{
    public float Spin;                       // 검 축 기준 회전(도)
    public float Zoom = 1f;                  // 화면에 적용되는 값(목표를 향해 부드럽게 따라감)
    public float ZoomTarget = 1f;
    public Vector2 Pan;                      // 검 위치 이동(리그 로컬 단위, 화면 평면)
    public float MinTilt = 30f, MaxTilt = 40f;
    public const float DefaultTilt = 35f, DefaultSpin = -30f;
    public float Tilt = DefaultTilt;                 // 시안 기준 고정 기울기 (MinTilt~MaxTilt)
    public float MinZoom = 1f, MaxZoom = 4f;   // 기본이 가장 먼 상태: 상자 앞면이 화면 테두리에 맞는다

    public OrbitState() { Reset(); }

    bool _rotReset, _panReset;               // 부드럽게 원위치로 돌아가는 중
    Vector2 _panGoal;

    public void RotateSpin(float deltaDeg) { _rotReset = false; Spin += deltaDeg; }
    public void PanBy(Vector2 d) { _panReset = false; Pan += d; }

    public void ZoomBy(float ratio) => ZoomTarget = Mathf.Clamp(ZoomTarget * ratio, MinZoom, MaxZoom);

    public void SmoothStep(float dt, float speed, float resetSpeed = 5f)
    {
        Zoom = Mathf.Lerp(Zoom, ZoomTarget, 1f - Mathf.Exp(-speed * dt));
        float k = 1f - Mathf.Exp(-resetSpeed * dt);
        if (_rotReset)
        {
            Spin += Mathf.DeltaAngle(Spin, DefaultSpin) * k;      // 가장 가까운 방향으로 회전
            Tilt = Mathf.Lerp(Tilt, DefaultTilt, k);
            if (Mathf.Abs(Mathf.DeltaAngle(Spin, DefaultSpin)) < 0.1f && Mathf.Abs(Tilt - DefaultTilt) < 0.05f) { Spin = DefaultSpin; Tilt = DefaultTilt; _rotReset = false; }
        }
        if (_panReset)
        {
            Pan = Vector2.Lerp(Pan, _panGoal, k);
            if ((Pan - _panGoal).sqrMagnitude < 1e-6f) { Pan = _panGoal; _panReset = false; }
        }
    }

    /// <summary>회전(축/기울기)만 부드럽게 기본값으로 돌린다. 사용자가 다시 돌리면 중단.</summary>
    public void ResetRotationSmooth() { _rotReset = true; }

    /// <summary>회전/이동/줌을 모두 부드럽게 기본값으로 돌린다.</summary>
    public void ResetAllSmooth(Vector2 panGoal) { _rotReset = _panReset = true; _panGoal = panGoal; ZoomTarget = 1f; }

    public void ResetRotation() { Spin = DefaultSpin; Tilt = DefaultTilt; }   // 줌은 유지

    public void Reset() { Pan = Vector2.zero; Spin = DefaultSpin; Zoom = ZoomTarget = 1f; Tilt = DefaultTilt; }
}
