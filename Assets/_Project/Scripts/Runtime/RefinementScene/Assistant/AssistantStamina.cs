using UnityEngine;

/// <summary>조수의 체력. 힘든 일(수리 연마)을 하는 동안 줄고 다른 때는 천천히 돌아오며, 다 쓰면 restSeconds 동안 쉬어야 다시 일한다. 쉬는 동안 피로한 표정을 띄운다.
/// 언제 쓰고 어디서 쉴지는 일(AssistantRepair)이 정하고, 쉬는 동안 다른 일을 막는 것은 AssistantJob이 Resting을 본다.</summary>
public class AssistantStamina : MonoBehaviour
{
    [SerializeField] AssistantFace face;
    [Tooltip("쉬는 동안의 표정")]
    [SerializeField] Texture2D tired;
    [SerializeField, Min(1f)] float capacity = 100f;
    [Tooltip("힘든 일을 하는 동안 줄어드는 양(초당)")]
    [SerializeField, Min(0f)] float drainPerSecond = 2f;
    [Tooltip("힘든 일을 하지 않을 때 돌아오는 양(초당)")]
    [SerializeField, Min(0f)] float recoverPerSecond = 0.5f;
    [Tooltip("다 쓰면 쉬는 시간(초). 쉬고 나면 가득 참")]
    [SerializeField, Min(1f)] float restSeconds = 45f;

    float _restLeft;
    bool _settled, _worked;   // _settled = 쉴 자리에 도착해 시간을 세는 중

    public float Value { get; private set; }
    /// <summary>체력을 다 써서 쉬러 가거나 쉬는 중.</summary>
    public bool Resting { get; private set; }

    void Awake() => Value = capacity;

    /// <summary>힘든 일을 dt초 했다. 이번에 다 썼으면 true(그때부터 Resting).</summary>
    public bool Spend(float dt)
    {
        _worked = true;
        Value = Mathf.Max(0f, Value - drainPerSecond * dt);
        if (Resting || Value > 0f) return false;
        Resting = true;
        _settled = false;
        _restLeft = restSeconds;
        ShowTired();
        return true;
    }

    /// <summary>쉴 자리에 왔음(여기서부터 쉬는 시간을 셈).</summary>
    public void Settle() => _settled = true;

    void ShowTired() => face.Override(tired, face.Size, Vector2.zero);

    void Update()
    {
        if (Resting)
        {
            if (!face.Overridden) ShowTired();   // 볼 꼬집기 표정이 지나간 뒤 다시
            if (!_settled || (_restLeft -= Time.deltaTime) > 0f) return;
            Resting = false;
            Value = capacity;
            if (face.Current == tired) face.ClearOverride();
        }
        else if (!_worked) Value = Mathf.Min(capacity, Value + recoverPerSecond * Time.deltaTime);
        _worked = false;
    }
}
