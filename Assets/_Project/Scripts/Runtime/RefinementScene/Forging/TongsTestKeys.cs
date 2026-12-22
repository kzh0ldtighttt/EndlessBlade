using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>테스트 단축키. ` 키(숫자 1 왼쪽)로 테스트 모드를 켜고 끄며(화면 가운데에 잠깐 표시), 켜져 있고 집게가 재료를 물고 있을 때만 숫자열 1~4가 동작한다(일반 화면·감상 모두, 누른 순간 한 번).
/// 1 = 같은 광석의 처음 상태, 2 = 1차 형태 완성 칼날(담금질·연마 0), 3 = 담금질 횟수 +1(0 → 1 → 2 → 3 → 0), 4 = 연마율 +50%p(100% 뒤 0%, 앞·뒷면 모든 칸 같은 값).
/// 3·4는 완성 칼날에만. 연마대 위에서는 형상이 바뀌는 1번(칼날 → 원석)과 원석에 누른 2번을 무시한다. 감상 중이면 복제본도 새 형상으로 바꾼다.</summary>
[DefaultExecutionOrder(-100)]
public class TongsTestKeys : MonoBehaviour
{
    [Tooltip("테스트 모드(기본 꺼짐, 플레이 중 ` 키로 전환)")]
    [SerializeField] bool testMode;
    [SerializeField] ForgingController forging;
    [SerializeField] OreSet ores;
    [SerializeField] TongsRig tongs;
    [SerializeField] InspectView inspect;
    [SerializeField] AssistantJwgSwitch jwg;
    [Tooltip("4번 한 번에 더할 연마율")]
    [SerializeField, Range(0.05f, 1f)] float grindStep = 0.5f;
    [Tooltip("전환 안내(화면 가운데)")]
    [SerializeField] Text notice;
    [SerializeField] string onText = "테스트 모드 ON";
    [SerializeField] string offText = "테스트 모드 OFF";
    [SerializeField, Min(0.1f)] float noticeSeconds = 1.2f;

    float _noticeLeft;

    void Awake() { if (notice) notice.text = ""; }

    void Update()
    {
        if (_noticeLeft > 0f && (_noticeLeft -= Time.unscaledDeltaTime) <= 0f && notice) notice.text = "";
        var keyboard = Keyboard.current;
        if (keyboard == null || GamePause.BlocksInput) return;
        if (keyboard.backquoteKey.wasPressedThisFrame)
        {
            testMode = !testMode;
            if (notice) { notice.text = testMode ? onText : offText; _noticeLeft = noticeSeconds; }
        }
        if (testMode && jwg && (keyboard.digit5Key.wasPressedThisFrame || keyboard.numpad5Key.wasPressedThisFrame) && jwg.Open()) return;
        if (!testMode || !tongs.Holding || forging.Busy) return;
        int key = keyboard.digit1Key.wasPressedThisFrame ? 1 : keyboard.digit2Key.wasPressedThisFrame ? 2
                : keyboard.digit3Key.wasPressedThisFrame ? 3 : keyboard.digit4Key.wasPressedThisFrame ? 4 : 0;
        if (key == 0) return;
        var s = forging.Session;
        var ore = ores.Current;
        if (key <= 2)
        {
            if (s.OnGrinder && (key == 1 || !ore.IsFinished)) return;   // 연마 자세는 칼날 형상을 전제
            if (key == 1) s.TestRestart(); else s.TestShaped();
            ore.ResetShape(key == 2);
            if (ore.Gloss) ore.Gloss.Clear();
            tongs.Rebite();
            if (inspect.Active) inspect.Refresh();
            return;
        }
        if (!s.IsShaped || !ore.IsFinished) return;
        if (key == 3) { s.TestQuench(); return; }
        if (!ore.Gloss || !ore.Gloss.Ready) return;
        float now = ore.Gloss.Progress;
        float next = now >= 0.9995f ? 0f : Mathf.Min(1f, now + grindStep);
        ore.Gloss.SetLevel(next);
        s.TestGrind(next);
    }
}
