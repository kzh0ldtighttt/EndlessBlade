using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>타이틀에서 화면 아무 곳이나 누르면 효과음을 내고, 잠시 뒤 화면을 어둡게·BGM을 줄이며 다음 씬으로 넘어간다.</summary>
[RequireComponent(typeof(AudioSource))]
public class TitleStart : MonoBehaviour
{
    [SerializeField] string nextScene = "CustomizeScene";
    [SerializeField] AudioClip startSfx;
    [SerializeField] AudioSource bgm;
    [SerializeField] ScreenFader fader;
    [Tooltip("효과음이 나온 뒤 어두워지기 시작할 때까지(초)")]
    [SerializeField, Min(0f)] float delayAfterSfx = 0.3f;
    [Tooltip("어두워지는 시간(초). BGM도 같은 시간 동안 줄어든다")]
    [SerializeField, Min(0.01f)] float fadeOutTime = 0.7f;
    [Tooltip("다음 씬이 밝아지는 시간(초)")]
    [SerializeField, Min(0.01f)] float fadeInTime = 0.5f;

    bool _started;

    void Update()
    {
        if (_started || GamePause.BlocksInput || Pointer.current == null || !Pointer.current.press.wasPressedThisFrame || !SceneTransition.TryBegin()) return;
        _started = true;
        StartCoroutine(Run());
    }

    IEnumerator Run()
    {
        GetComponent<AudioSource>().PlayOneShot(startSfx);
        yield return new WaitForSecondsRealtime(delayAfterSfx);
        fader.FadeToScene(nextScene, fadeOutTime, fadeInTime);
        float start = bgm.volume;
        for (float t = 0f; t < fadeOutTime; t += Time.unscaledDeltaTime)
        {
            bgm.volume = Mathf.Lerp(start, 0f, t / fadeOutTime);
            yield return null;
        }
        bgm.volume = 0f;
    }
}
