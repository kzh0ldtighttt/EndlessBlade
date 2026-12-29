using UnityEngine;

/// <summary>담금질 통에 담긴 기름: 쓴 횟수(OilWear)에 따라 수면을 재질의 원래 색에서 뿌연 색으로 흐리고, 갈면 붓는 소리와 함께 원래대로 되돌린다.</summary>
public class BarrelOil : MonoBehaviour
{
    [SerializeField] OilWear wear = new OilWear();
    [Tooltip("기름 수면")]
    [SerializeField] Renderer surface;
    [Tooltip("다 쓴 기름 색(새 기름 색은 수면 재질 그대로)")]
    [SerializeField] Color spentColor = new Color(0.4f, 0.35f, 0.27f);
    [Tooltip("다 쓴 기름의 매끈함. 작을수록 반사가 흐려짐(새 기름은 수면 재질 그대로)")]
    [SerializeField, Range(0f, 1f)] float spentSmoothness = 0.2f;
    [Tooltip("담금질하거나 갈 때 색이 바뀌는 시간(초, 새 기름 ↔ 다 쓴 기름)")]
    [SerializeField, Min(0.05f)] float fadeSeconds = 1.6f;
    [SerializeField] AudioSource sfx;
    [Tooltip("기름을 갈 때 붓는 소리")]
    [SerializeField] AudioClip pour;
    [SerializeField, Range(0f, 1f)] float pourVolume = 0.8f;

    static readonly int BaseColor = Shader.PropertyToID("_BaseColor"), Smoothness = Shader.PropertyToID("_Smoothness");
    MaterialPropertyBlock _look;
    Color _freshColor;
    float _freshSmoothness, _shown;

    public bool Used => wear.Used;
    public bool Spent => wear.Spent;

    void Awake()
    {
        _look = new MaterialPropertyBlock();
        _freshColor = surface.sharedMaterial.GetColor(BaseColor);
        _freshSmoothness = surface.sharedMaterial.GetFloat(Smoothness);
        Paint();
    }

    /// <summary>담금질 한 번을 마침.</summary>
    public void Dip() => wear.Dip();

    public void Change()
    {
        wear.Change();
        sfx.PlayOneShot(pour, pourVolume);
    }

    void Update()
    {
        if (_shown == wear.Dirt) return;
        _shown = Mathf.MoveTowards(_shown, wear.Dirt, Time.deltaTime / fadeSeconds);
        Paint();
    }

    void Paint()
    {
        _look.SetColor(BaseColor, Color.Lerp(_freshColor, spentColor, _shown));
        _look.SetFloat(Smoothness, Mathf.Lerp(_freshSmoothness, spentSmoothness, _shown));
        surface.SetPropertyBlock(_look);
    }
}
