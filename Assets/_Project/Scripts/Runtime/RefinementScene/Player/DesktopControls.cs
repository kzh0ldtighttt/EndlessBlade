using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>재련 씬 PC 입력: WASD 이동, 마우스 시점, E 상호작용, 휠 감상, 연마대 조작(작업 모드), 작업·화로 가열 중 우클릭 드래그 둘러보기, 조립대에서는 우클릭 없이 시점 회전 + 화면 중앙 조준, 숫돌 조준 R = 숫돌 폭 편집(휠 = 폭, E = 확정), 그 밖의 금속 소품 조준 R = 재질 단계(MetalStages), 염색대·보조·상점 화면은 마우스로 고름, 설비 조준 휠 클릭 = 배치(휠 = 회전, E = 확정, Q = 취소, 걸으며 조준 가능), Q = 두 손에 든 것을 모두 보는 쪽 바닥에 던져 놓기(정착할 때까지 이동·시점만 됨). 지금 모드(감상 > 작업 > 자유)는 각 컴포넌트 상태에서 읽어
/// 일시 정지를 풀면 직전 모드로 그대로 이어진다.</summary>
[DefaultExecutionOrder(-50)]
public class DesktopControls : MonoBehaviour
{
    [SerializeField] ForgingController forging;
    [SerializeField] PlayerRig player;
    [SerializeField] WorkMode work;
    [SerializeField] AimSelector aim;
    [SerializeField] InspectView inspect;
    [SerializeField] InteractionHud hud;
    [Tooltip("연마대(작업 모드에서 칼날이 올라가 있으면 크랭크·칼날 조작을 넘김)")]
    [SerializeField] GrindingStation grinder;
    [Tooltip("숫돌 폭 편집(자유 이동 중 숫돌을 조준하고 R)")]
    [SerializeField] WheelWidthEdit widthEdit;
    [Tooltip("설비 배치(자유 이동 중 옮길 설비를 조준하고 휠 클릭)")]
    [SerializeField] PlacementMode placement;
    [Tooltip("도안서(양피지를 조준하면 왼쪽 위에 지금 도안 아이콘)")]
    [SerializeField] DesignLectern lectern;
    [Tooltip("수주·납품 창구(조준하면 작업 모드 대신 창구 안내·E). 비우면 없음")]
    [SerializeField] TradeCounter trade;
    [Tooltip("상점 창구. 비우면 없음")]
    [SerializeField] ShopCounter shop;
    [Tooltip("보조에게 일을 시키는 화면")]
    [SerializeField] AssistantMenu assistantMenu;
    [Tooltip("종에 손이 닿는지")]
    [SerializeField] ArmReach reach;
    [Tooltip("할 수 없는 입력이 들어온 순간의 동작 불가음")]
    [SerializeField] UiSound sound;
    [Tooltip("판정 콜라이더가 없어 보이는 범위로 조준하는 금속 소품(매달린 사슬)")]
    [SerializeField] MetalStages[] hanging = new MetalStages[0];
    [Tooltip("마우스 1픽셀에 도는 각도(도)")]
    [SerializeField, Min(0.01f)] float degreesPerPixel = 0.1f;

    bool _leaving, _locked, _inspecting, _waitRelease;   // _waitRelease: 감상 중 누른 좌·우 버튼을 뗄 때까지 연마 입력 무시
    // 둘러본 시점에서 들어온 작업 입력: 시점을 작업 구도로 되돌린 뒤 한 번만 실행
    bool _pendingPress, _pendingUse, _pendingRoll;
    bool _muteWS;   // 감상 중 누른 W/S를 뗄 때까지 이동·연마로 넘기지 않음
    Ray _pendingRay;

    /// <summary>마우스로 고르는 화면(게시판·상점·보조)이 떠 있음.</summary>
    bool PickingScreen => (trade && trade.BoardOpen) || (shop && shop.IsOpen) || (assistantMenu && assistantMenu.IsOpen);

    void OnEnable() => work.AnvilRefused += sound.Cannot;

    void OnDisable()
    {
        work.AnvilRefused -= sound.Cannot;
        Cursor.lockState = CursorLockMode.None;
    }

    void Update()
    {
        var keyboard = Keyboard.current;
        var mouse = Mouse.current;
        bool relocked = UpdateCursor();
        if (_inspecting && GamePause.IsPaused) hud.Clear();   // 풀면 Inspect가 다시 띄운다
        if (GamePause.IsPaused) hud.ShowDesign(null);      // 일시 정지 화면 뒤에 도안 아이콘이 남지 않게
        if (keyboard == null || mouse == null || GamePause.BlocksInput) return;
        hud.MoveCrosshair(work.AtAnvil ? mouse.position.ReadValue() : (Vector2?)null);   // 모루는 마우스 위치를 침(커서는 숨김)
        bool use = keyboard[PlayKeys.Use].wasPressedThisFrame;
        _muteWS &= keyboard.wKey.isPressed || keyboard.sKey.isPressed;
        if (widthEdit && widthEdit.Editing)
        {
            if (widthEdit.Ready) hud.ShowWidthEdit(widthEdit.PreviewCost); else hud.Clear();
            if (!widthEdit.Drive(Notches(mouse), use)) sound.Cannot();
            return;
        }   // 휠 = 폭, E = 확정만(이동·시점·감상 없음)
        if (trade && trade.BoardOpen)   // 게시판 화면: 마우스로 고르고 E로 닫음(이동·시점 없음)
        {
            if (use) trade.CloseBoard(); else hud.ShowScreen();
            return;
        }
        if (shop && shop.IsOpen)   // 상점 화면: 게시판과 같은 방식
        {
            if (use) shop.Close(); else hud.ShowScreen();
            return;
        }
        if (assistantMenu && assistantMenu.IsOpen)   // 보조 화면: 게시판과 같은 방식
        {
            if (use) assistantMenu.Close(); else hud.ShowScreen();
            return;
        }
        if (trade && trade.ResultOpen)   // 정산 결과: E로 확인할 때까지 이동·시점만 됨(E는 확인에만 쓰임)
        {
            hud.ShowScreen("corner.confirm");
            if (use) trade.ConfirmResult();
            if (!work.Busy) Walk(keyboard, mouse, relocked);
            return;
        }
        if (_inspecting) { Inspect(keyboard, mouse); return; }
        if (work.Working) { Work(keyboard, mouse, use, relocked); return; }
        _leaving = false;
        if (work.Busy) { hud.Clear(); return; }
        Roam(keyboard, mouse, use, relocked);
    }

    void Roam(Keyboard keyboard, Mouse mouse, bool use, bool relocked)
    {
        var delta = mouse.delta.ReadValue();
        var move = MoveInput(keyboard);
        if (mouse.rightButton.isPressed && forging.InFire) { player.LookAround(delta); return; }   // 화로 가열 중 우클릭 드래그 = 둘러보기(집게·재료는 불 속 그대로)
        if (player.LookingAround)   // 놓은 뒤엔 그 각도 유지, 다음 조작(시선·이동·E)이 들어오면 작업 시점으로 되돌린 뒤 이어서
        {
            _pendingUse |= use;
            if (delta != Vector2.zero || move != Vector2.zero || use) player.RecenterLook();
            hud.Clear();
            return;
        }
        if (_pendingUse) { use = true; _pendingUse = false; }
        Walk(keyboard, mouse, relocked);
        float wheel = Notches(mouse);
        if (placement && placement.Active)
        {
            hud.ShowPlacing();
            if (!placement.Drive(aim.Ray, wheel, use, keyboard[PlayKeys.Cancel].wasPressedThisFrame)) sound.Cannot();
            return;   // 배치를 취소한 Q는 내려놓기로 이어지지 않음
        }
        if (work.Dropping)   // 놓은 것이 정착할 때까지 이동·시점만: 공중에서 다시 집거나 거듭 놓지 않게
        {
            hud.Carrying = false;
            hud.ShowPrompt("");
            hud.ShowDesign(null);
            return;
        }
        var item = work.HeldItem;
        bool carrying = work.Hands != HandState.Empty;
        hud.Carrying = carrying;
        if (wheel != 0f && item)
        {
            _inspecting = true;
            inspect.Begin(item);
            inspect.Rotate(wheel);
            hud.ShowInspect(true);
            return;
        }
        if (carrying && keyboard[PlayKeys.SetDown].wasPressedThisFrame)
        {
            if (!work.Drop()) sound.Cannot();   // 떨어질 자리가 없음
            return;
        }
        var aimed = aim.Find(out var station, out var aimedOre);
        hud.ShowDesign(lectern && aimed == AimKind.Station && station == lectern.Station && lectern.Faces(aim.Ray) ? lectern.ShownIcon : null);   // 양피지 조준 중에만(바꿀 수 없어도)
        if (keyboard[PlayKeys.Metal].wasPressedThisFrame && !(widthEdit && aimed == AimKind.Station && station == widthEdit.Station && widthEdit.Aimed()) && AimedMetal() is MetalStages metal)   // 숫돌의 R은 폭 편집
        {
            metal.Next();
            sound.Metal();
        }
        if (aimed == AimKind.Bell)   // 종만 울림(문구 없음), 뒤의 창구 거래는 하지 않음
        {
            hud.ShowPrompt("");
            if (use && reach.ToPoint(aim.Bell.transform.position)) aim.Bell.Ring();
            return;
        }
        if (trade && aimed == AimKind.Station && trade.Owns(station)) { if (!trade.Aim(station, use)) sound.Cannot(); return; }
        if (shop && aimed == AimKind.Station && shop.Owns(station)) { shop.Aim(use); return; }
        bool canEdit = widthEdit && aimed == AimKind.Station && station == widthEdit.Station && widthEdit.Aimed() && widthEdit.CanBegin();
        if (canEdit && keyboard[PlayKeys.WidthEdit].wasPressedThisFrame && widthEdit.Begin()) { hud.Clear(); return; }
        var movable = placement ? placement.Candidate(aim) : null;
        if (movable && mouse.middleButton.wasPressedThisFrame) { placement.Begin(movable); hud.ShowPlacing(); return; }
        var action = work.Decide(aimed, station, aimedOre, aim.FallenLog, aim.Part);
        hud.ShowAim(action, action == AimAction.StorePart ? work.Assembly.Station : action == AimAction.Use ? station : null,
            aimedOre && (action == AimAction.PickByHand || action == AimAction.PickWithTongs) ? aimedOre.OreName : null, canEdit, movable);
        if (use && action == AimAction.None && (work.AnvilBlocks(aimed, station) || work.OilBlocks(aimed, station))) sound.Cannot();
        if (!use || action == AimAction.None) return;
        if (action == AimAction.Use) work.Enter(station);
        else work.Handle(action, station, aimedOre, aim.FallenLog, aim.Part);
        if (work.ClearFailed) sound.Cannot();   // 작업면의 물건을 치울 자리가 없거나 모루 앞에 설 수 없음
    }

    /// <summary>화면 중앙의 금속 소품(없거나 다른 것에 가렸으면 null). R을 누른 순간에만 부른다.</summary>
    MetalStages AimedMetal()
    {
        foreach (var m in hanging) if (m.Hit(aim.Ray, aim.NearestDistance)) return m;
        var prop = placement ? placement.Candidate(aim) : null;   // 판정 상자가 덮지 않는 본체까지 봄
        var at = prop ? prop.transform : aim.Nearest ? aim.Nearest.transform : null;
        return at ? at.GetComponentInParent<MetalStages>() : null;
    }

    Vector2 MoveInput(Keyboard keyboard) => new Vector2(Axis(keyboard.dKey, keyboard.aKey), _muteWS ? 0f : Axis(keyboard.wKey, keyboard.sKey));

    void Walk(Keyboard keyboard, Mouse mouse, bool relocked)
    {
        if (!relocked) player.Turn(mouse.delta.ReadValue() * degreesPerPixel);   // 커서를 잠근 프레임의 튐은 버림
        player.Move(MoveInput(keyboard));
    }

    void Work(Keyboard keyboard, Mouse mouse, bool use, bool relocked)
    {
        _leaving |= use;   // 동작 중에 누르면 끝난 뒤 종료
        if (work.Assembling) { Assemble(keyboard, mouse, relocked); return; }
        if (work.Dyeing) { Dye(keyboard, use); return; }
        hud.ShowWork(!work.Busy, !work.Grinding && !work.Quenching);   // 조준점은 연마대와 자동 담금질 중에만 숨김
        if (work.Grinding && forging.Step == ForgeStep.Ground) _muteWS = true;   // 100%로 자동 종료될 때 누르고 있던 S가 이동으로 이어지지 않게
        // 우클릭을 누른 채 끄는 동안만 둘러보기(시점만, 크랭크·타격으로 넘기지 않음). 떼면 그 각도 유지, 작업 입력이 오면 작업 구도로 되돌린 뒤 실행
        bool looking = mouse.rightButton.isPressed;
        bool engaged = grinder && grinder.Active && (keyboard.sKey.isPressed || mouse.leftButton.isPressed);   // 연마 동작 중엔 시점 고정
        if (looking && !work.Busy && !engaged && !_pendingPress) player.LookAround(mouse.delta.ReadValue());
        if (_pendingPress && !player.LookingAround && !work.Busy && !_leaving) { _pendingPress = false; work.Press(_pendingRay); }
        if (work.Busy) return;
        bool flipping = grinder && grinder.Flipping;   // 왼손이 다시 쥘 때까지 종료·감상을 미룸(크랭크는 계속)
        if (_leaving && !flipping) { _pendingPress = _pendingRoll = false; work.Leave(); }
        else if (!flipping && grinder && grinder.Active && Notches(mouse) > 0f && work.HeldItem)   // 휠 업 = 집게에 문 칼날 감상(그동안 연마 입력은 뗀 상태)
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
        else if (!looking && !_pendingPress && mouse.leftButton.wasPressedThisFrame)
        {
            var ray = forging.RayAt(mouse.position.ReadValue());
            if (player.LookingAround) { _pendingRay = ray; _pendingPress = true; player.RecenterLook(); }   // 누른 곳(월드 광선)은 그대로 두고 시점만 먼저 복귀
            else work.Press(ray);
        }
    }

    /// <summary>조립대: 마우스 = 시점(카메라만, 되돌리지 않음), W = 칼날 뒤집기, 고스트·좌클릭 선택·부착은 모두 화면 중앙 조준 광선 하나로.</summary>
    void Assemble(Keyboard keyboard, Mouse mouse, bool relocked)
    {
        hud.ShowWork(!work.Busy, true);
        var assembly = work.Assembly;
        if (assembly.Active && !_leaving && !relocked) player.LookAroundBy(mouse.delta.ReadValue() * degreesPerPixel);
        if (work.Busy) return;
        if (_leaving) { work.Leave(); return; }
        if (keyboard.wKey.wasPressedThisFrame) assembly.Flip();
        var ray = aim.Ray;
        assembly.Hover(ray);
        if (mouse.leftButton.wasPressedThisFrame) work.Press(ray);
    }

    /// <summary>염색대: 색은 화면의 칩을 마우스로 고르고, E = 확정, Q = 취소(염색 전 색). 둘 다 검을 들고 나온다.</summary>
    void Dye(Keyboard keyboard, bool use)
    {
        bool ready = !work.Busy && work.Dye.Active;
        hud.ShowScreen(ready ? "corner.dye" : "");
        if (!ready || (!use && !keyboard[PlayKeys.Cancel].wasPressedThisFrame)) return;
        if (use) work.Dye.Confirm();
        work.Leave();
    }

    void Inspect(Keyboard keyboard, Mouse mouse)
    {
        if (!inspect.Active) { _inspecting = false; _waitRelease = _muteWS = true; hud.EndInspect(); return; }
        if (mouse.middleButton.wasPressedThisFrame) inspect.End();
        else
        {
            inspect.Rotate(Notches(mouse));
            if (keyboard[PlayKeys.LampUp].wasPressedThisFrame) inspect.StepLamp(1);   // 감상 대상만 비추는 조명 단계
            if (keyboard[PlayKeys.LampDown].wasPressedThisFrame) inspect.StepLamp(-1);
            var delta = mouse.delta.ReadValue();   // 감상 중 드래그는 감상 대상에만(연마·크랭크는 Halt 상태로 받지 않음)
            if (mouse.leftButton.isPressed) inspect.Zoom(delta.y);
            if (mouse.rightButton.isPressed) inspect.Pan(delta);
        }
        hud.ShowInspect(!inspect.Closing);
    }

    /// <summary>작업 모드(조립대 제외)·게시판·일시 정지에서는 커서를 풀고, 그 밖에는 화면 중앙에 잠근다. 이번 프레임에 잠갔으면 true.</summary>
    bool UpdateCursor()
    {
        // 창 전환·브라우저 Esc 등으로 잠금만 풀린 경우(Esc가 게임에 오지 않을 수 있음) 일시 정지로 본다
        if (_locked && _wasLocked && Cursor.lockState != CursorLockMode.Locked && !GamePause.BlocksInput) GamePause.Request();
        _wasLocked = Cursor.lockState == CursorLockMode.Locked;
        if (!GamePause.IsPaused) Cursor.visible = PickingScreen || work.Dyeing;   // 일시 정지 중에는 GamePause가 정함
        bool locked = !GamePause.IsPaused && (!work.Working || work.Assembling) && !PickingScreen;
        if (locked == _locked) return false;
        _locked = locked;
        Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
        return locked;
    }
    bool _wasLocked;

    void OnApplicationFocus(bool focused)
    {
        if (!focused) GamePause.Request();   // 창 전환: 잠금이 풀리기 전에 포커스부터 잃는 플랫폼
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
