using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>누른 자리(마우스 클릭·손가락마다)에 반투명 링이 작게 퍼지며 사라지는 효과를 띄운다.
/// 링 모양·색·시작 투명도는 템플릿 Image에서, 크기·시간은 인스펙터(Canvas Scaler 기준 픽셀)에서 조절한다.</summary>
public class TouchRipple : MonoBehaviour
{
    [Tooltip("복제해 쓸 링 이미지. 색의 알파가 누른 순간의 투명도")]
    [SerializeField] Image template;
    [Tooltip("동시에 보일 수 있는 링 수. 넘치면 가장 오래된 링을 다시 쓴다")]
    [SerializeField, Min(1)] int poolSize = 8;
    [Tooltip("누른 순간 링 지름(1080x1920 기준 픽셀)")]
    [SerializeField, Min(0f)] float startSize = 40f;
    [Tooltip("사라질 때 링 지름(1080x1920 기준 픽셀)")]
    [SerializeField, Min(0f)] float endSize = 160f;
    [Tooltip("퍼지며 사라지는 시간(초)")]
    [SerializeField, Min(0.01f)] float duration = 0.35f;

    Image[] _rings;
    float[] _age;   // 음수 = 쉬는 중
    float _alpha;
    int _next;

    void Awake()
    {
        _alpha = template.color.a;
        template.gameObject.SetActive(false);
        _rings = new Image[poolSize];
        _age = new float[poolSize];
        for (int i = 0; i < poolSize; i++)
        {
            _rings[i] = Instantiate(template, template.transform.parent);
            _age[i] = -1f;
        }
    }

    void Update()
    {
        bool touched = false;
        var screen = Touchscreen.current;
        if (screen != null)
            for (int i = 0; i < screen.touches.Count; i++)
            {
                var touch = screen.touches[i];
                if (!touch.press.wasPressedThisFrame) continue;
                Spawn(touch.position.ReadValue());
                touched = true;
            }
        // 터치 노트북처럼 같은 누름이 마우스로도 들어오는 기기에서 링이 두 번 뜨지 않게
        var mouse = Mouse.current;
        if (!touched && mouse != null && Cursor.lockState != CursorLockMode.Locked && mouse.leftButton.wasPressedThisFrame) Spawn(mouse.position.ReadValue());

        for (int i = 0; i < _rings.Length; i++)
        {
            if (_age[i] < 0f) continue;
            _age[i] += Time.unscaledDeltaTime;
            float t = _age[i] / duration;
            if (t >= 1f) { _age[i] = -1f; _rings[i].gameObject.SetActive(false); continue; }
            float ease = 1f - (1f - t) * (1f - t);   // 처음엔 빠르게 퍼지고 끝으로 갈수록 느려짐
            _rings[i].rectTransform.sizeDelta = Vector2.one * Mathf.Lerp(startSize, endSize, ease);
            var c = _rings[i].color;
            c.a = _alpha * (1f - t);
            _rings[i].color = c;
        }
    }

    void Spawn(Vector2 screenPos)
    {
        int i = _next;
        _next = (_next + 1) % _rings.Length;
        RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)_rings[i].transform.parent, screenPos, null, out var local);
        _rings[i].rectTransform.anchoredPosition = local;
        _age[i] = 0f;
        _rings[i].gameObject.SetActive(true);
    }
}
