using System.Collections;
using UnityEngine;

/// <summary>Ok: 완성한 검을 넘기고 test 씬으로 간다. 조작을 막고, 바닥을 검에서 떼어 내리며,
/// 위·아래 UI를 화면 밖으로 밀어낸 뒤 페이드로 전환한다.</summary>
public class CustomizeExit : MonoBehaviour
{
    [SerializeField] SwordAssembly assembly;
    [SerializeField] PartPlacementController placement;
    [SerializeField] SwordPreviewView view;
    [Tooltip("Ok 뒤에 끌 조작(UI 입력 GraphicRaycaster, 파츠 집기 등)")]
    [SerializeField] Behaviour[] disableOnExit;
    [Tooltip("함께 재생할 밀려나기 연출(상단 UI·하단 UI·바닥)")]
    [SerializeField] SlideAway[] slides;
    [SerializeField] ScreenFader faderPrefab;
    [SerializeField] string nextScene = "RefinementScene";
    [Tooltip("밀려나기가 끝난 뒤 어두워지기 시작할 때까지(초)")]
    [SerializeField, Min(0f)] float holdAfterSlide = 0.15f;
    [SerializeField, Min(0.01f)] float fadeOutTime = 0.5f;
    [SerializeField, Min(0.01f)] float fadeInTime = 0.5f;

    bool _started;

    public void Play()
    {
        if (_started || !SceneTransition.TryBegin()) return;   // 일시 정지 중이면 전환하지 않는다
        _started = true;
        SwordLoadout.Current = SwordLoadout.From(assembly, placement.StartPart);
        foreach (var b in disableOnExit) if (b) b.enabled = false;
        view.FloorFollows = false;   // 바닥이 검의 이동·줌을 더 이상 따라가지 않는다
        float end = 0f;
        foreach (var s in slides)
        {
            s.Play();
            end = Mathf.Max(end, s.EndTime);
        }
        StartCoroutine(Next(end + holdAfterSlide));
    }

    IEnumerator Next(float wait)
    {
        yield return new WaitForSecondsRealtime(wait);
        Instantiate(faderPrefab).FadeToScene(nextScene, fadeOutTime, fadeInTime);
    }
}
