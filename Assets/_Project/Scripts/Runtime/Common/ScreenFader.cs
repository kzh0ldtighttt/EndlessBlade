using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>화면 전체를 검게 덮은 뒤 다음 씬을 불러오고 다시 밝힌다. 씬이 바뀌어도 살아 있다가 다 밝아지면 스스로 사라진다.</summary>
[RequireComponent(typeof(CanvasGroup))]
public class ScreenFader : MonoBehaviour
{
    const float MaxStep = 1f / 30f;   // 씬 로딩처럼 긴 프레임이 끼어도 페이드가 한 번에 건너뛰지 않게
    CanvasGroup _group;

    void Awake() { _group = GetComponent<CanvasGroup>(); _group.alpha = 0f; }

    public void FadeToScene(string scene, float fadeOut, float fadeIn) { StartCoroutine(Run(scene, fadeOut, fadeIn)); }

    IEnumerator Run(string scene, float fadeOut, float fadeIn)
    {
        DontDestroyOnLoad(gameObject);
        yield return Fade(0f, 1f, fadeOut);
        yield return SceneManager.LoadSceneAsync(scene);
        yield return Fade(1f, 0f, fadeIn);
        Destroy(gameObject);
    }

    IEnumerator Fade(float from, float to, float time)
    {
        for (float t = 0f; t < time; t += Mathf.Min(Time.unscaledDeltaTime, MaxStep))
        {
            _group.alpha = Mathf.Lerp(from, to, t / time);
            yield return null;
        }
        _group.alpha = to;
    }
}
