using UnityEditor;
using UnityEngine;

/// <summary>메뉴 EndlessBlade/크랭크 감각 비교: 씬 GrindingStation 설정으로 v0.43.0(최대 가속 0.8→2.0, 잡는 동안 마찰 고정)과 지금을 같은 입력(60fps)으로 돌려 콘솔에 남긴다.
/// ① 균일: 좌클릭을 누른 채 초당 화면 높이만큼 흔듦 → 최고 속도 25·50·95%·최고 도달 시간, 손 뗀 뒤 정지 시간
/// ② 짧은 드래그 1회: 0.2초 동안 화면 높이 0.3만큼 끌고 뗌 → 최고 속도 비율, 멈출 때까지 돈 각도
/// ③ 진입 직후 큰 입력: 멈춘 상태에서 한 프레임에 화면 높이 0.5 → 그 프레임 뒤 속도 비율
/// ④ 약한 드래그: 1초 동안 화면 높이 0.1만큼 천천히 끌고 뗌 → 속도 비율, 멈출 때까지 돈 각도</summary>
static class CrankFeelCompare
{
    const float Dt = 1f / 60f;

    [MenuItem("EndlessBlade/크랭크 감각 비교")]
    static void Menu()
    {
        var station = Object.FindAnyObjectByType<GrindingStation>();
        if (!station) { Debug.LogWarning("[크랭크 감각] GrindingStation 없음(RefinementScene을 열 것)"); return; }
        Debug.Log("[크랭크 감각]\n" + Row("v0.43.0", station.NewSpin(false), station.NewSpin(false), station.NewSpin(false), station.NewSpin(false))
            + "\n" + Row("지금", station.NewSpin(true), station.NewSpin(true), station.NewSpin(true), station.NewSpin(true)));
    }

    static string Row(string label, CrankSpin uniform, CrankSpin drag, CrankSpin big, CrankSpin weak)
    {
        float t = 0f, t25 = -1f, t50 = -1f, t95 = -1f;
        while (t < 60f && uniform.Ratio < 0.9999f)
        {
            uniform.Tick(Dt, Dt, true);
            t += Dt;
            if (t25 < 0f && uniform.Ratio >= 0.25f) t25 = t;
            if (t50 < 0f && uniform.Ratio >= 0.5f) t50 = t;
            if (t95 < 0f && uniform.Ratio >= 0.95f) t95 = t;
        }
        float stop = 0f;
        while (stop < 60f && uniform.Speed > 0f) { uniform.Tick(Dt, 0f, false); stop += Dt; }

        float peak = 0f, turned = 0f;
        int frames = Mathf.RoundToInt(0.2f / Dt);
        for (int i = 0; i < frames; i++) { drag.Tick(Dt, 0.3f / frames, true); peak = Mathf.Max(peak, drag.Ratio); turned += drag.Speed * 360f * Dt; }
        while (drag.Speed > 0f) { drag.Tick(Dt, 0f, false); turned += drag.Speed * 360f * Dt; }

        big.Tick(Dt, 0.5f, true);
        float weakTurn = 0f;
        for (int i = 0; i < 60; i++) { weak.Tick(Dt, 0.1f * Dt, true); weakTurn += weak.Speed * 360f * Dt; }
        float weakRatio = weak.Ratio;
        while (weak.Speed > 0f) { weak.Tick(Dt, 0f, false); weakTurn += weak.Speed * 360f * Dt; }
        return $"{label}: ① 25% {Fmt(t25)}, 50% {Fmt(t50)}, 95% {Fmt(t95)}, 최고 {Fmt(uniform.Ratio >= 0.9999f || t < 60f ? t : -1f)} / 손 뗀 뒤 정지 {stop:F2}초"
            + $" ② 최고 {peak * 100f:F1}%, {turned:F0}도 돌고 멈춤 ③ 한 프레임 뒤 {big.Ratio * 100f:F1}% ④ {weakRatio * 100f:F1}%, {weakTurn:F0}도";
    }

    static string Fmt(float s) => s < 0f ? "도달 못 함" : $"{s:F2}초";
}
