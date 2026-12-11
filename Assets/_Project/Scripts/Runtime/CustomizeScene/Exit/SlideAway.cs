using System.Collections;
using UnityEngine;

/// <summary>신호를 받으면 offset만큼 점점 빠르게 밀려나 화면 밖으로 사라진다. UI는 캔버스 단위, 3D는 부모 로컬 단위.</summary>
public class SlideAway : MonoBehaviour
{
    [Tooltip("밀려날 거리와 방향(로컬). 예: 하단 UI (0,-700,0), 상단 UI (0,200,0)")]
    [SerializeField] Vector3 offset = new Vector3(0f, -700f, 0f);
    [SerializeField, Min(0f)] float delay;
    [SerializeField, Min(0.01f)] float duration = 0.5f;

    public float EndTime => delay + duration;

    public void Play() => StartCoroutine(Run());

    IEnumerator Run()
    {
        if (delay > 0f) yield return new WaitForSecondsRealtime(delay);
        var from = transform.localPosition;
        var to = from + offset;
        for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
        {
            float k = t / duration;
            transform.localPosition = Vector3.LerpUnclamped(from, to, k * k);   // 처음엔 천천히, 점점 빠르게 밀려남
            yield return null;
        }
        transform.localPosition = to;
    }
}
