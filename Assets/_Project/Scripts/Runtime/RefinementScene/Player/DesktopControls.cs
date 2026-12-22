using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>재련 씬 PC 입력: WASD 이동, 마우스 시점, E 상호작용, 휠 감상, 연마대 조작(작업 모드), 작업·화로 가열 중 우클릭 드래그 둘러보기, 조립대는 마우스 시점(상판 범위 안) + 화면 중앙 조준, 숫돌 조준 Q = 숫돌 폭 편집(휠 = 폭, E = 확정). 지금 모드(감상 > 작업 > 자유)는 각 컴포넌트 상태에서 읽어
/// 일시 정지를 풀면 직전 모드로 그대로 이어진다. 모바일에서는 꺼져 ForgingController의 터치 흐름이 그대로 쓰인다.</summary>
[DefaultExecutionOrder(-50)]
public class DesktopControls : MonoBehaviour
{
    enum Scheme { Auto, Desktop, Touch }

    [Tooltip("Auto = 모바일 기기(모바일 브라우저 포함)면 터치, 아니면 PC 조작")]
    [SerializeField] Scheme scheme = Scheme.Auto;
    [SerializeField] ForgingController forging;
    [SerializeField] PlayerRig player;
    [SerializeField] WorkMode work;
    [SerializeField] AimSelector aim;
    [SerializeField] InspectView inspect;
    [SerializeField] InteractionHud hud;
    [Tooltip("연마대(작업 모드에서 칼날이 올라가 있으면 크랭크·칼날 조작을 넘김)")]
    [SerializeField] GrindingStation grinder;
    [Tooltip("숫돌 폭 편집(자유 이동 중 숫돌을 조준하고 Q)")]
    [SerializeField] WheelWidthEdit widthEdit;
    [Tooltip("도안서(양피지를 조준하면 왼쪽 위에 지금 도안 아이콘)")]
    [SerializeField] DesignLectern lectern;
    [Tooltip("수주·납품 창구(조준하면 작업 모드 대신 창구 안내·E). 비우면 없음")]
    [SerializeField] TradeCounter trade;
    [Tooltip("마우스 1픽셀에 도는 각도(도)")]
    [SerializeField, Min(0.01f)] float degreesPerPixel = 0.1f;
    [Tooltip("조립대에서 우클릭 둘러보기를 놓은 뒤 이만큼(픽셀) 움직여야 일반 시점 이동으로 봄(버튼을 떼거나 클릭할 때의 손떨림 무시)")]
    [SerializeField, Min(0f)] float resumePixels = 6f;

    bool _leaving, _locked, _inspecting, _waitRelease;   // _waitRelease: 감상 중 누른 좌·우 버튼을 뗄 때까지 연마 입력 무시
    // 둘러본 시점에서 들어온 작업 입력: 시점을 작업 구도로 되돌린 뒤 한 번만 실행
    bool _pendingPress, _pendingUse, _pendingRoll;
    bool _muteWS;   // 감상 중 누른 W/S를 뗄 때까지 이동·연마로 넘기지 않음
    Ray _pendingRay;
    bool _lookedFree;   // 조립대: 우클릭으로 둘러본 뒤 아직 일반 이동을 시작하지 않음(이때 좌클릭은 복귀 후 처리)
    Vector2 _resumed;

    void Awake()
    {
        bool desktop = scheme == Scheme.Desktop || (scheme == Scheme.Auto && !Application.isMobilePlatform);
        hud.gameObject.SetActive(desktop);
        enabled = desktop;
        if (desktop) forging.TouchInput = false;
    }

    void OnDisable() => Cursor.lockState = CursorLockMode.None;

    void Update()
    {
        var keyboard = Keyboard.current;
        var mouse = Mouse.current;
        bool relocked = UpdateCursor();
        if (_inspecting && GamePause.IsPaused) hud.Clear();   // 풀면 Inspect가 다시 띄운다
        if (GamePause.IsPaused) hud.ShowDesign(null);      // 일시 정지 화면 뒤에 도안 아이콘이 남지 않게
        if (keyboard == null || mouse == null || GamePause.BlocksInput) return;
        bool use = keyboard.eKey.wasPressedThisFrame;
        _muteWS &= keyboard.wKey.isPressed || keyboard.sKey.isPressed;
        if (widthEdit && widthEdit.Editing)
        {
            if (widthEdit.Ready) hud.ShowWidthEdit(widthEdit.PreviewCost); else hud.Clear();
            widthEdit.Drive(Notches(mouse), use);
            return;
        }   // 휠 = 폭, E = 확정만(이동·시점·감상 없음)
        if (_inspecting) { Inspect(keyboard, mouse); return; }
        if (work.Working) { Work(keyboard, mouse, use, relocked); return; }
        _leaving = false;
        if (work.Busy) { hud.Clear(); return; }
        Roam(keyboard, mouse, use, relocked);
    }

    void Roam(Keyboard keyboard, Mouse mouse, bool use, bool relocked)
    {
        var delta = mouse.delta.ReadValue();
        var move = new Vector2(Axis(keyboard.dKey, keyboard.aKey), _muteWS ? 0f : Axis(keyboard.wKey, keyboard.sKey));
        if (mouse.rightButton.isPressed && forging.InFire) { player.LookAround(delta); return; }   // 화로 가열 중 우클릭 드래그 = 둘러보기(집게·재료는 불 속 그대로)
        if (player.LookingAround)   // 놓은 뒤엔 그 각도 유지, 다음 조작(시선·이동·E)이 들어오면 작업 시점으로 되돌린 뒤 이어서
        {
            _pendingUse |= use;
            if (delta != Vector2.zero || move != Vector2.zero || use) player.RecenterLook();
            hud.Clear();
            return;
        }
        if (_pendingUse) { use = true; _pendingUse = false; }
        if (!relocked) player.Turn(delta * degreesPerPixel);   // 커서를 잠근 프레임의 튐은 버림
        player.Move(move);
        float wheel = Notches(mouse);
        var item = work.HeldItem;
        if (wheel != 0f && item)
        {
            _inspecting = true;
            inspect.Begin(item);
            inspect.Rotate(wheel);
            hud.ShowInspect(true);
            return;
        }
        var aimed = aim.Find(out var station, out var aimedOre);
        hud.ShowDesign(lectern && aimed == AimKind.Station && station == lectern.Station && lectern.Faces(aim.Ray) ? lectern.ShownIcon : null);   // 양피지 조준 중에만(바꿀 수 없어도)
        if (trade && aimed == AimKind.Station && trade.Owns(station)) { trade.Aim(station, use); return; }
        bool canEdit = widthEdit && aimed == AimKind.Station && station == widthEdit.Station && widthEdit.Aimed() && widthEdit.CanBegin();
        if (canEdit && keyboard.qKey.wasPressedThisFrame && widthEdit.Begin()) { hud.Clear(); return; }
        var action = work.Decide(aimed, station, aimedOre);
        hud.ShowAim(action, action == AimAction.Use || action == AimAction.PutDown ? station : null, canEdit);
        if (!use || action == AimAction.None) return;
        if (action == AimAction.Use) work.Enter(station);
        else work.Handle(action, station, aimedOre);
    }

    void Work(Keyboard keyboard, Mouse mouse, bool use, bool relocked)
    {
        _leaving |= use;   // 동작 중에 누르면 끝난 뒤 종료
        hud.ShowWork(!work.Busy, !work.Grinding);
        // 우클릭을 누른 채 끄는 동안만 둘러보기(시점만, 크랭크·타격으로 넘기지 않음). 떼면 그 각도 유지, 작업 입력이 오면 작업 구도로 되돌린 뒤 실행
        bool looking = mouse.rightButton.isPressed;
        bool engaged = grinder && grinder.Active && (keyboard.sKey.isPressed || mouse.leftButton.isPressed);   // 연마 동작 중엔 시점 고정
        if (looking && !work.Busy && !engaged && !_pendingPress) player.LookAround(mouse.delta.ReadValue());
        if (work.Assembling && work.Assembly.Active && !_leaving && !_pendingPress && !relocked) AssemblyLook(mouse.delta.ReadValue(), looking);
        if (_pendingPress && !player.LookingAround && !work.Busy && !_leaving) { _pendingPress = false; work.Press(_pendingRay); }
        if (work.Busy) return;
        if (work.Assembling && !_leaving)   // 조립대: 고스트(복귀 중엔 누른 광선 자리에 유지), W = 칼날 뒤집기, 클릭은 아래 Press로
        {
            if (keyboard.wKey.wasPressedThisFrame && !_pendingPress) work.Assembly.Flip();
            work.Assembly.Hover(_pendingPress ? _pendingRay : aim.Ray);
        }
        if (_leaving) { _pendingPress = _pendingRoll = _lookedFree = false; work.Leave(); }
        else if (grinder && grinder.Active && Notches(mouse) > 0f && work.HeldItem)   // 휠 업 = 집게에 문 칼날 감상(그동안 연마 입력은 뗀 상태)
        {
            grinder.Halt();
            _inspecting = true;
            inspect.Begin(work.HeldItem);
            hud.ShowInspect(true);
        }
        else if (grinder && grinder.Active && (_waitRelease &= mouse.leftButton.isPressed)) grinder.Halt();
        else if (grinder && grinder.Active)   // 연마: 좌클릭을 누른 채 위아래로 움직여 크랭크를 돌림, A/D 칼날 좌우, W 앞·뒷면 뒤집기(닿지 않을 때), S 누르는 동안 숫돌에 댐
        {
            _pendingRoll |= keyboard.wKey.wasPressedThisFrame;
            if (player.LookingAround && !looking)
            {
                if (engaged || _pendingRoll || Axis(keyboard.dKey, keyboard.aKey) != 0f) player.RecenterLook();
                grinder.Halt();   // 작업 구도로 돌아오는 동안은 입력을 쌓아 두고(뒤집기) 계속 누른 입력은 복귀 뒤 이어 받음
            }
            else if (!looking)
            {
                grinder.Drive(Axis(keyboard.dKey, keyboard.aKey), _pendingRoll ? 1 : 0, keyboard.sKey.isPressed && !_muteWS, mouse.leftButton.isPressed, mouse.delta.ReadValue().y);
                _pendingRoll = false;
            }
            else grinder.Halt();
        }
        else if (!looking && !_pendingPress && !work.Busy && mouse.leftButton.wasPressedThisFrame)
        {
            var ray = work.Assembling ? aim.Ray : forging.RayAt(mouse.position.ReadValue());   // 조립대 = 화면 중앙 조준점
            if (work.Assembling ? _lookedFree : player.LookingAround) { _pendingRay = ray; _pendingPress = true; _lookedFree = false; player.RecenterLook(); }   // 누른 곳(월드 광선)은 그대로 두고 시점만 먼저 복귀
            else work.Press(ray);
        }
    }

    /// <summary>조립대: 평소엔 마우스 이동 = 상판 범위 안에서 시점 회전(되돌리지 않음). 우클릭 드래그(free)는 Work의 둘러보기가 돌리고, 놓은 뒤 다시 움직이면 범위 안으로 돌아온다.</summary>
    void AssemblyLook(Vector2 delta, bool free)
    {
        if (delta == Vector2.zero) return;
        if (free) { _lookedFree = true; _resumed = Vector2.zero; return; }
        if (_lookedFree && (_resumed += delta).magnitude < resumePixels) return;
        _lookedFree = false;
        player.LookWithin(delta * degreesPerPixel, work.Assembly.AimArea(player.transform.position + player.EyeOffset));
    }

    void Inspect(Keyboard keyboard, Mouse mouse)
    {
        if (!inspect.Active) { _inspecting = false; _waitRelease = _muteWS = true; return; }
        if (mouse.middleButton.wasPressedThisFrame) inspect.End();
        else
        {
            inspect.Rotate(Notches(mouse));
            if (keyboard.wKey.wasPressedThisFrame) inspect.StepLamp(1);   // 감상 대상만 비추는 조명 단계
            if (keyboard.sKey.wasPressedThisFrame) inspect.StepLamp(-1);
            var delta = mouse.delta.ReadValue();   // 감상 중 드래그는 감상 대상에만(연마·크랭크는 Halt 상태로 받지 않음)
            if (mouse.leftButton.isPressed) inspect.Zoom(delta.y);
            if (mouse.rightButton.isPressed) inspect.Pan(delta);
        }
        hud.ShowInspect(!inspect.Closing);
        if (!inspect.Closing) hud.ShowStats(forging.Durability, forging.MaxQuenches, Mathf.RoundToInt(forging.Grind * 100f));
    }

    /// <summary>작업 모드(조립대 제외)·일시 정지에서는 커서를 풀고, 그 밖에는 화면 중앙에 잠근다. 이번 프레임에 잠갔으면 true.</summary>
    bool UpdateCursor()
    {
        // 창 전환·브라우저 Esc 등으로 잠금만 풀린 경우(Esc가 게임에 오지 않을 수 있음) 일시 정지로 본다
        if (_locked && _wasLocked && Cursor.lockState != CursorLockMode.Locked && !GamePause.BlocksInput) GamePause.Request();
        _wasLocked = Cursor.lockState == CursorLockMode.Locked;
        bool locked = !GamePause.IsPaused && (!work.Working || work.Assembling);
        if (locked == _locked) return false;
        _locked = locked;
        Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
        return locked;
    }
    bool _wasLocked;

    void OnApplicationFocus(bool focused)
    {
        if (!focused && enabled) GamePause.Request();   // 창 전환: 잠금이 풀리기 전에 포커스부터 잃는 플랫폼
    }

    static float Axis(UnityEngine.InputSystem.Controls.KeyControl plus, UnityEngine.InputSystem.Controls.KeyControl minus)
        => (plus.isPressed ? 1f : 0f) - (minus.isPressed ? 1f : 0f);

    /// <summary>휠 칸 수. 기기에 따라 한 칸이 1이나 120으로 들어온다.</summary>
    static float Notches(Mouse mouse)
    {
        float y = mouse.scroll.ReadValue().y;
        return Mathf.Abs(y) >= 60f ? y / 120f : y;
    }
}
