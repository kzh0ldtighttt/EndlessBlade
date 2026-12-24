using UnityEngine;

/// <summary>망치가 닿은 점에서 불똥을 한 번 튀긴다. 이펙트는 시작할 때 한 번만 만들고 타격마다 처음부터 다시 재생한다.
/// 방출 위치·방향은 닿은 점 근처에서 조금씩, 입자 수·크기·퍼지는 범위는 강도와 무작위로 매번 다르게 한다.</summary>
public class StrikeSparks : MonoBehaviour
{
    [Tooltip("불똥 파티클 프리팹(기존 Hovl Sparks 등)")]
    [SerializeField] ParticleSystem prefab;
    [Tooltip("불똥 입자 크기 배율")]
    [SerializeField, Min(0.01f)] float sizeScale = 0.3f;
    [Tooltip("불똥이 사는 시간 배율(짧게 퍼지도록)")]
    [SerializeField, Min(0.01f)] float lifetimeScale = 0.35f;
    [Tooltip("불똥 속도 배율(퍼지는 범위)")]
    [SerializeField, Min(0.01f)] float speedScale = 0.6f;
    [Tooltip("방출 위치가 닿은 점에서 흩어지는 반경(m)")]
    [SerializeField, Min(0f)] float positionJitter = 0.012f;
    [Tooltip("방출 방향(위)이 기우는 최대 각도(도)")]
    [SerializeField, Range(0f, 60f)] float tiltJitter = 25f;
    [Tooltip("가장 약하게(x)·세게(y) 칠 때 입자 수")]
    [SerializeField] Vector2 count = new Vector2(12f, 40f);
    [Tooltip("입자 수·크기·퍼지는 범위에 곱할 무작위 배율(최소, 최대)")]
    [SerializeField] Vector2 variation = new Vector2(0.7f, 1.3f);

    ParticleSystem _fx;
    float _size, _speed;
    ParticleSystem.MinMaxGradient _color;   // 프리팹 원래 시작 색

    void Awake()
    {
        _fx = Instantiate(prefab, transform);
        var main = _fx.main;
        main.startSizeMultiplier *= sizeScale;
        main.loop = false;   // 원본은 반복 재생 → 타격마다 한 번만
        main.startLifetimeMultiplier *= lifetimeScale;
        main.startSpeedMultiplier *= speedScale;
        _size = main.startSizeMultiplier;
        _speed = main.startSpeedMultiplier;
        _color = main.startColor;
        var shape = _fx.shape;
        shape.shapeType = ParticleSystemShapeType.Hemisphere;   // 소재 위쪽(+z)으로만
        var collision = _fx.collision;
        collision.enabled = false;   // 터치 판정 상자에 튕기지 않게
        _fx.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
    }

    /// <summary>at(망치가 닿은 점)에서 강도(0~1)만큼 한 번 튀긴다. boost = 입자 수 배율, color = 이번 불똥의 시작 색(없으면 프리팹 원래 색).</summary>
    public void Play(Vector3 at, float strength, float boost = 1f, Color? color = null)
    {
        var up = Quaternion.Euler(Random.Range(-tiltJitter, tiltJitter), 0f, Random.Range(-tiltJitter, tiltJitter)) * Vector3.up;
        var offset = Random.insideUnitSphere * positionJitter;
        offset.y = Mathf.Abs(offset.y) * 0.3f;
        _fx.transform.SetPositionAndRotation(at + offset, Quaternion.LookRotation(up, Vector3.forward));
        var main = _fx.main;
        main.startColor = color ?? _color;
        main.startSizeMultiplier = _size * Random.Range(variation.x, variation.y);
        main.startSpeedMultiplier = _speed * Random.Range(variation.x, variation.y) * Mathf.Lerp(0.8f, 1.2f, strength);
        int n = Mathf.RoundToInt(Mathf.Lerp(count.x, count.y, strength) * boost * Random.Range(variation.x, variation.y));
        _fx.emission.SetBurst(0, new ParticleSystem.Burst(0f, (short)Mathf.Max(1, n)));
        _fx.Clear(true);
        _fx.Play(true);
        LastCount = n;
    }

    /// <summary>마지막 타격에 뿌린 입자 수(검증용).</summary>
    public int LastCount { get; private set; }
}
