using System;
using UnityEngine;
using UnityEngine.UI;

/// <summary>환경설정 화면: 항목마다 슬라이더(선택지 순서)·눈금·값 글자를, 언어는 라디오 버튼을 GameSettings에 잇는다. 배치·글자는 프리팹이 정하고, 보이고 숨기는 것은 PauseMenu가 맡는다.</summary>
public class SettingsPanel : MonoBehaviour
{
    [Serializable] public class Row { public Setting setting; public Slider slider; public Text value; [Tooltip("눈금 견본(손잡이가 움직이는 폭의 자식). 선택지 수만큼 늘림")] public RectTransform tick; }

    const int MaxTicks = 11;   // 선택지가 많으면(볼륨 101개) 10%마다

    [SerializeField] Row[] rows;
    [Tooltip("언어 버튼(Setting.Language 순서). 글꼴은 지금 언어와 상관없이 버튼마다 고정")]
    [SerializeField] Toggle[] languages;
    [Tooltip("효과음 볼륨을 바꿀 때 들려주는 소리(숫돌 폭 딸깍). 버튼 클릭음과 섞이지 않게 전용")]
    [SerializeField] AudioSource sfxPreview;
    [Tooltip("효과음 100%일 때 크기(숫돌 폭: 딸깍 0.5 × AudioSource 0.8)")]
    [SerializeField, Range(0f, 1f)] float sfxPreviewVolume = 0.4f;

    void Awake()
    {
        sfxPreview.ignoreListenerPause = true;   // 일시 정지 중에도 들리게
        foreach (var row in rows)
        {
            row.slider.wholeNumbers = true;
            row.slider.minValue = 0f;
            row.slider.maxValue = SettingOptions.Count(row.setting) - 1;
            AddTicks(row.tick, Mathf.Min(MaxTicks, SettingOptions.Count(row.setting)));
            Show(row);
            row.slider.onValueChanged.AddListener(v => Change(row, Mathf.RoundToInt(v)));
        }
        for (int i = 0; i < languages.Length; i++)
        {
            int language = i;
            languages[i].onValueChanged.AddListener(on => { if (on) GameSettings.Set(Setting.Language, language); });
        }
    }

    void Change(Row row, int index)
    {
        bool changed = index != GameSettings.Index(row.setting);
        GameSettings.Set(row.setting, index);
        Show(row);
        if (!changed || row.setting != Setting.Sfx) return;
        sfxPreview.volume = sfxPreviewVolume * GameSettings.Sfx;
        sfxPreview.Play();   // PlayOneShot과 달리 앞 소리를 끊고 처음부터: 겹치거나 이전 볼륨이 남지 않음
    }

    void OnEnable()
    {
        GameSettings.LanguageChanged += ShowAll;
        ShowAll();
    }

    void OnDisable() => GameSettings.LanguageChanged -= ShowAll;

    void ShowAll()
    {
        foreach (var row in rows) Show(row);
        for (int i = 0; i < languages.Length; i++) languages[i].SetIsOnWithoutNotify(i == GameSettings.Index(Setting.Language));
    }

    static void AddTicks(RectTransform tick, int count)
    {
        for (int i = 0; i < count; i++)
        {
            var t = i == 0 ? tick : Instantiate(tick, tick.parent);
            t.anchorMin = new Vector2(i / (count - 1f), 0f);
            t.anchorMax = new Vector2(i / (count - 1f), 1f);
        }
    }

    static void Show(Row row)
    {
        int index = GameSettings.Index(row.setting);
        var label = SettingOptions.Label(row.setting, index);
        row.slider.SetValueWithoutNotify(index);
        row.value.text = SettingOptions.LabelIsKey(row.setting) ? Loc.Get(label) : label;
    }
}
