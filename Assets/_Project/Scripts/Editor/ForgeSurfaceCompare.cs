using UnityEditor;
using UnityEngine;

/// <summary>재사용 비교 도구(재련 씬 플레이 중): 지금 광석을 마지막 두 타 전·한 타 전·메시 교체 직전(원석)·직후(칼날) 상태로 바로 두고 일시 정지한다.
/// 시점은 그대로, 열량은 처음 누른 순간 값 유지(ForgingSession.TestHoldHeat), 조명은 화로 깜빡임(LightFlicker)을 꺼 최대 밝기로 고정 → 단계만 바꿔 같은 조건으로 비교.
/// 세션 타수는 바꾸지 않으니 비교 뒤 계속 단조하려면 테스트 키 1(원석 복귀). 끝나면 "비교 끝"으로 깜빡임·재생 복구.</summary>
static class ForgeSurfaceCompare
{
    const string Root = "EndlessBlade/단조 표면 비교/";

    [MenuItem(Root + "1. 마지막 두 타 전 (T-2)")] static void TwoLeft() => Show(2, false);
    [MenuItem(Root + "2. 마지막 타 전 (T-1)")] static void OneLeft() => Show(1, false);
    [MenuItem(Root + "3. 교체 직전 (원석, T)")] static void RockDone() => Show(0, false);
    [MenuItem(Root + "4. 교체 직후 (칼날)")] static void BladeDone() => Show(0, true);

    [MenuItem(Root + "5. 비교 끝 (깜빡임·재생 복구)")]
    static void End()
    {
        if (!EditorApplication.isPlaying) return;
        foreach (var flicker in Object.FindObjectsByType<LightFlicker>(FindObjectsInactive.Include)) flicker.enabled = true;
        EditorApplication.isPaused = false;
    }

    static void Show(int hitsLeft, bool blade)
    {
        var forging = Object.FindAnyObjectByType<ForgingController>();
        var set = Object.FindAnyObjectByType<OreSet>();
        if (!EditorApplication.isPlaying || !forging || !set || forging.Session == null)
        {
            Debug.LogWarning("단조 표면 비교: 재련 씬 플레이 중에만 쓸 수 있음");
            return;
        }
        var session = forging.Session;
        var ore = set.Current;
        int target = session.TargetHits, hits = Mathf.Max(0, target - hitsLeft);
        float form = session.FormAt(hits), blend = (float)hits / target;
        session.TestHoldHeat();
        foreach (var flicker in Object.FindObjectsByType<LightFlicker>(FindObjectsInactive.Exclude)) flicker.enabled = false;   // OnDisable = 최대 밝기
        ore.ShowStage(form, blend, blade);
        ore.SetSurface(session.Heat, session.TemperLevel);   // 일시 정지 중에도 색·반사 계수 반영
        var tongs = Object.FindAnyObjectByType<TongsRig>();
        if (tongs) tongs.Rebite();
        EditorApplication.isPaused = true;
        UnityEditorInternal.InternalEditorUtility.RepaintAllViews();
        Debug.Log($"단조 표면 비교: {ore.name} {hits}/{target}타 blend {blend:F3} form {form:F3} {(blade ? "칼날" : "원석")} 열량 {session.Heat:F2}");
    }
}
