using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.UI;

/// <summary>
/// 파츠를 누르면 인벤토리에서 빠져 불투명한 모델이 커서(터치)를 따라온다(화면 x,y만 이동, 항상 검 앞쪽).
/// 받을 수 있는 소켓 근처에서는 그 자리에 반투명 미리보기를 따로 보여주며, 클릭하면 부착한다. 미리보기 밖 빈 곳을 누르거나 슬롯을 다시 누르면 인벤토리로 돌아간다.
/// </summary>
public class PartPlacementController : MonoBehaviour
{
    [SerializeField] SwordAssembly assembly;
    [SerializeField] SwordPreviewView view;
    [SerializeField] RawImage previewImage;
    [SerializeField] PartInventoryView inventoryView;
    [SerializeField] PartDefinition startPart;       // 처음부터 붙어 있는 파츠(칼날)
    [SerializeField] Material ghostMaterial;                                  // 부착 위치 미리보기용 반투명 재질
    [SerializeField] Color previewTint = new Color(0.7f, 1f, 0.9f, 0.5f);
    [SerializeField] float frontOffset = 0.6f;   // 검 앞쪽(카메라 쪽)으로 띄우는 거리. 들고 있는 모델은 이 깊이에 고정된다
    [SerializeField] float ghostFadeTime = 0.15f;   // 부착 위치 미리보기가 나타나고 사라지는 시간(초)
    [SerializeField] float slideTime = 0.12f;       // 소켓 앞에서 축을 따라 끼워지는 시간(초)
    [SerializeField] float slideDistance = 0.25f;   // 끼워지기 시작하는 거리(검 로컬 단위). 가드·손잡이 = 칼날 축(-y)에서, 보석 = 소켓 면 앞에서

    public PartDefinition StartPart => startPart;
    public SocketHit LastPlacedHit { get; private set; }        // Placed 직전에 확정된 소켓
    public event System.Action<PartDefinition> Placed;   // 부착이 끝났을 때(효과음 등)

    PartDefinition _held;
    int _heldSlot;
    int _pickFrame;
    [SerializeField] float cursorThumbSize = 220f;   // 미리보기 밖(인벤토리 위 등)에서 커서를 따라다니는 썸네일 크기
    RawImage _cursorThumb;
    GameObject _held3D, _preview;   // 커서를 따라오는 모델 / 부착 위치 미리보기
    SocketHit _hit;
    GhostFade _ghost;
    readonly PartSlide _slide = new PartSlide();
    bool _near;
    bool _byTouch, _pickDown, _dragged, _viewReset;   // 터치=길게 눌러 집고 떼면 놓기 / 마우스=클릭-클릭 또는 드래그 앤 드롭
    Vector2 _pickPos;
    Pointer _pointer;          // 집은 입력 장치. 놓을 때까지 이것만 따른다
    int _touchId;              // 터치면 집은 손가락의 ID (마우스는 0)
    bool _touchDown;
    Vector2 _lastPos;
    [SerializeField] float dragThreshold = 20f;      // 마우스가 이만큼(px) 움직이면 드래그로 본다

    void Start()
    {
        // 처음 한 번 완성된 검 기준으로 프레임을 맞춘 뒤, 칼날 외 파츠는 인벤토리로 보낸다.
        assembly.AttachRoot(startPart);
        foreach (var p in inventoryView.Parts) assembly.AutoAttach(p);
        view.ResetView();
        foreach (var p in inventoryView.Parts) assembly.Detach(p.slot);
    }

    public void OnSlotPressed(int index, InputDevice device, int touchId)
    {
        if (_slide.Active) FinishPlace();
        if (_held != null) { Cancel(); return; }
        var def = inventoryView.Inventory.Take(index);
        if (def == null) return;
        _held = def; _heldSlot = index; _pickFrame = Time.frameCount;
        _pointer = device as Pointer ?? Pointer.current;
        _touchId = touchId; _touchDown = true;
        bool byTouch = _pointer is Touchscreen;
        _byTouch = byTouch; _pickDown = true; _dragged = false; _viewReset = false;
        _pickPos = Vector2.zero;
        if (_pointer != null) ReadPointer(out _pickPos, out _, out _);
        ShowCursorThumb(inventoryView.ThumbnailOf(def));
        _held3D = SpawnCopy(def);
        _preview = SpawnCopy(def);
        var tint = previewTint * def.tint;
        PartVisuals.MakeGhost(_preview, ghostMaterial, tint);
        _ghost = _preview.AddComponent<GhostFade>();
        _ghost.Init(tint, ghostFadeTime);
        _held3D.SetActive(false);
    }

    void Update()
    {
        if (_held == null || GamePause.BlocksInput) return;
        if (_slide.Active) { TickSlide(); return; }
        if (_pointer == null || !_pointer.added) { Cancel(); return; }
        ReadPointer(out var screen, out bool pressedNow, out bool releasedNow);
        bool inside = TryWorld(screen, out var world);
        if (inside && !_viewReset)
        {
            // 검 쪽으로 들어오면 현재 각도에서 가까운 면을 보여준다.
            _viewReset = true;
            view.Orbit.FaceNearestSide();
        }
        var n = view.PreviewCamera.transform.forward;
        _near = inside && assembly.TryFind(_held, world, n, out _hit);
        if (inside)
        {
            // 방향은 검과 같게, 위치는 커서의 화면 x,y만 따르고 깊이는 검 앞쪽 평면에 고정한다.
            var pose = AttachMath.Place(new Pose(world, assembly.transform.rotation), _held.plug, _held.scale);
            var front = view.Pivot.position - n * frontOffset;
            pose.position -= n * Vector3.Dot(pose.position - front, n);
            _held3D.transform.SetPositionAndRotation(pose.position, pose.rotation);
        }
        _held3D.SetActive(inside);
        UpdateCursorThumb(inside, screen);
        _ghost.Visible = _near;
        if (_near)   // 사라지는 중엔 위치를 고정해 마지막 자리에서 흐려지게 한다
        {
            var snap = AttachMath.Place(_hit.pose, _held.plug, _held.scale);
            _preview.transform.SetPositionAndRotation(snap.position, snap.rotation);
        }

        if (_pickDown && !_byTouch && Vector2.Distance(screen, _pickPos) > dragThreshold) _dragged = true;
        if (_pickDown && releasedNow && Time.frameCount != _pickFrame)
        {
            if (_byTouch || _dragged) { if (_near) Place(); else Cancel(); return; }   // 드래그 앤 드롭: 놓는 자리가 부착 가능하면 부착, 아니면 인벤토리로
            _pickDown = false;                                                         // 짧은 클릭: 클릭-클릭 모드로 계속 든다
        }
        if (_byTouch || !pressedNow || Time.frameCount == _pickFrame) return;
        if (_near) Place();
        else if (!inside && !EventSystem.current.IsPointerOverGameObject()) Cancel();
    }

    // 집은 포인터(터치면 집은 그 손가락)의 위치와 이번 프레임 눌림/뗌. 다른 손가락·장치는 무시한다.
    void ReadPointer(out Vector2 pos, out bool pressed, out bool released)
    {
        if (_pointer is Touchscreen ts && _touchId != 0)
        {
            TouchControl t = null;
            foreach (var c in ts.touches) if (c.touchId.ReadValue() == _touchId && c.press.isPressed) { t = c; break; }
            if (t != null) _lastPos = t.position.ReadValue();
            pos = _lastPos; pressed = false;
            released = _touchDown && t == null; _touchDown = t != null;
            return;
        }
        pos = _lastPos = _pointer.position.ReadValue();
        pressed = _pointer.press.wasPressedThisFrame; released = _pointer.press.wasReleasedThisFrame;
    }

    // 리그 루트 아래에 원본 재질 그대로(불투명) 복제한다. 검 Content와 별개라 검 회전의 영향을 받지 않는다.
    GameObject SpawnCopy(PartDefinition def)
    {
        var go = Instantiate(def.prefab, assembly.transform.parent.parent);
        go.transform.localScale = def.scale;
        PartVisuals.SetLayer(go, assembly.gameObject.layer);
        PartVisuals.NoShadows(go);
        PartVisuals.ApplyGloss(go, def);
        if (def.sparkle) go.AddComponent<GemGlint>().Init(def);
        return go;
    }

    // 3D 미리보기 영역 밖에서는 3D 모델을 그릴 수 없으므로, 같은 모델의 3D 썸네일을 커서에 붙여 보여준다.
    void ShowCursorThumb(Texture tex)
    {
        if (_cursorThumb == null)
        {
            var go = new GameObject("CursorThumb", typeof(RectTransform), typeof(RawImage));
            go.transform.SetParent(previewImage.canvas.rootCanvas.transform, false);
            _cursorThumb = go.GetComponent<RawImage>();
            _cursorThumb.raycastTarget = false;
            _cursorThumb.rectTransform.sizeDelta = Vector2.one * cursorThumbSize;
        }
        _cursorThumb.texture = tex;
        _cursorThumb.enabled = tex != null;   // 썸네일이 없는 파츠는 흰 사각형 대신 숨긴다
        _cursorThumb.transform.SetAsLastSibling();
    }

    void UpdateCursorThumb(bool insidePreview, Vector2 screen)
    {
        _cursorThumb.gameObject.SetActive(!insidePreview);
        if (insidePreview) return;
        var canvasRt = (RectTransform)previewImage.canvas.rootCanvas.transform;
        RectTransformUtility.ScreenPointToWorldPointInRectangle(canvasRt, screen, previewImage.canvas.rootCanvas.worldCamera, out var wp);
        _cursorThumb.rectTransform.position = wp;
    }

    /// <summary>임시 리셋: 들고 있던 파츠를 돌려놓고, 칼날 외 모든 파츠를 떼어 인벤토리 원래 칸으로 되돌린다.</summary>
    public void ResetAll()
    {
        if (_slide.Active) FinishPlace();
        if (_held != null) Cancel();
        var parts = inventoryView.Parts;
        foreach (var p in parts)
            foreach (var r in assembly.Detach(p.slot)) inventoryView.Inventory.Return(r, System.Array.IndexOf(parts, r));
        view.ResetView(reframe: false);
    }

    // 놓은 자리에서 소켓까지 미끄러지게 한 뒤(TickSlide) 실제로 부착한다.
    void Place()
    {
        _ghost.Visible = false;
        if (_cursorThumb) _cursorThumb.gameObject.SetActive(false);
        _held3D.SetActive(true);
        _slide.Start(slideTime);
        TickSlide();   // 같은 프레임에 축 위 시작점으로 옮긴다
    }

    void TickSlide()
    {
        float remain = _slide.Step(Time.deltaTime);
        var socket = assembly.TryGetSocketPose(_hit.host, _hit.index, out var p) ? p : _hit.pose;   // 검이 도는 중이어도 따라감
        var pose = AttachMath.Place(socket, _held.plug, _held.scale);
        // 가드·손잡이는 칼날 축(검 로컬 -y)에서 밀려 올라오고, 보석은 소켓 면 바깥(카메라 쪽)에서 눌려 들어간다.
        var axis = _held.slot == PartSlot.Ornament ? socket.rotation * Vector3.back : assembly.transform.TransformVector(Vector3.down);
        _held3D.transform.SetPositionAndRotation(pose.position + axis * (slideDistance * remain), pose.rotation);
        if (!_slide.Active) FinishPlace();
    }

    void FinishPlace()
    {
        _slide.Stop();
        if (assembly.TryGetSocketPose(_hit.host, _hit.index, out var p)) _hit.pose = p;
        var placed = _held;
        LastPlacedHit = _hit;
        var removed = assembly.Attach(_held, _hit);
        foreach (var r in removed) inventoryView.Inventory.Return(r, System.Array.IndexOf(inventoryView.Parts, r));
        Clear();
        Placed?.Invoke(placed);
    }

    void Cancel()
    {
        inventoryView.Inventory.Return(_held, _heldSlot);
        Clear();
    }

    void Clear()
    {
        Destroy(_held3D); PartVisuals.DestroyGhost(_preview); Destroy(_preview);
        if (_cursorThumb) _cursorThumb.gameObject.SetActive(false);
        _held = null; _held3D = _preview = null; _ghost = null; _pickDown = false; _pointer = null;
    }

    // 화면 좌표 -> 검 평면(카메라에 수직, 검 중심을 지남) 위의 월드 좌표. 스테이지 영역 밖이면 false.
    bool TryWorld(Vector2 screen, out Vector3 world)
    {
        world = default;
        var uiCam = previewImage.canvas.rootCanvas.worldCamera;
        if (!RectTransformUtility.RectangleContainsScreenPoint(previewImage.rectTransform, screen, uiCam)) return false;
        var cam = view.PreviewCamera;
        var ray = cam.ScreenPointToRay(screen);
        var plane = new Plane(cam.transform.forward, view.Pivot.position);
        if (!plane.Raycast(ray, out var d)) return false;
        world = ray.GetPoint(d);
        return true;
    }
}
