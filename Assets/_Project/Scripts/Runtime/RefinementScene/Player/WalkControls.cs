using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>걷기 전용 PC 입력: WASD 이동, 마우스 시점. 단조 요소가 없는 바닥 비교 씬에서 쓴다(재련 씬은 DesktopControls).</summary>
[DefaultExecutionOrder(-50)]
public class WalkControls : MonoBehaviour
{
    [SerializeField] PlayerRig player;
    [Tooltip("마우스 1픽셀에 도는 각도(도)")]
    [SerializeField, Min(0.01f)] float degreesPerPixel = 0.1f;

    bool _locked;

    void OnDisable() => Cursor.lockState = CursorLockMode.None;

    void Update()
    {
        bool locked = !GamePause.IsPaused, relocked = locked && !_locked;
        if (locked != _locked) Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
        _locked = locked;
        var keyboard = Keyboard.current;
        var mouse = Mouse.current;
        if (keyboard == null || mouse == null || GamePause.BlocksInput) return;
        if (!relocked) player.Turn(mouse.delta.ReadValue() * degreesPerPixel);   // 커서를 잠근 프레임의 튐은 버림
        player.Move(new Vector2(
            keyboard.dKey.ReadValue() - keyboard.aKey.ReadValue(),
            keyboard.wKey.ReadValue() - keyboard.sKey.ReadValue()));
    }
}
