using UnityEditor;
using UnityEngine;

/// <summary>메뉴 EndlessBlade/크랭크 감각 비교: 씬 GrindingStation 설정으로 변경 전(직선 가속, 떼도 같은 감속)과 지금(곡선 가속, 떼면 releaseDrag)을
/// 같은 입력(좌클릭을 누른 채 초당 화면 높이만큼 위아래로 흔듦, 60fps)으로 돌려 최고 속도 25%·50%·95%·99%까지 걸린 시간과 최고 속도에서 손을 뗀 뒤 멈추는 시간을 콘솔에 남긴다.</summary>
static class CrankFeelCompare
{
    const float Dt = 1f / 60f, PushPerSecond = 1f;

    [MenuItem("EndlessBlade/크랭크 감각 비교")]
    static void Menu()
    {
        var station = Object.FindFirstObjectByType<GrindingStation>();
        if (!station) { Debug.LogWarning("[크랭크 감각] GrindingStation 없음(RefinementScene을 열 것)"); return; }
        Debug.Log("[크랭크 감각] 입력 = 초당 화면 높이 1배 흔들기\n" + Row("변경 전", station.NewSpin(false)) + "\n" + Row("지금", station.NewSpin(true)));
    }

    static string Row(string label, CrankSpin spin)
    {
        float t = 0f, t25 = -1f, t50 = -1f, t95 = -1f, t99 = -1f;
        while (t < 60f && spin.Ratio < 0.9999f)
        {
            spin.Tick(Dt, PushPerSecond * Dt, true);
            t += Dt;
            if (t25 < 0f && spin.Ratio >= 0.25f) t25 = t;
            if (t50 < 0f && spin.Ratio >= 0.5f) t50 = t;
            if (t95 < 0f && spin.Ratio >= 0.95f) t95 = t;
            if (t99 < 0f && spin.Ratio >= 0.99f) t99 = t;
        }
        float stop = 0f;
        while (stop < 60f && spin.Speed > 0f) { spin.Tick(Dt, 0f, false); stop += Dt; }
        return $"{label}: 25% {Fmt(t25)}, 50% {Fmt(t50)}, 95% {Fmt(t95)}, 99% {Fmt(t99)}, 최고 {Fmt(spin.Ratio >= 0.9999f || t < 60f ? t : -1f)} / 손 뗀 뒤 정지 {stop:F2}초";
    }

    static string Fmt(float s) => s < 0f ? "도달 못 함" : $"{s:F2}초";
}
