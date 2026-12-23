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

    void Awake()
    {
        foreach (var row in rows)
        {
            row.slider.wholeNumbers = true;
            row.slider.minValue = 0f;
            row.slider.maxValue = SettingOptions.Count(row.setting) - 1;
            AddTicks(row.tick, Mathf.Min(MaxTicks, SettingOptions.Count(row.setting)));
            Show(row);
            row.slider.onValueChanged.AddListener(v => { GameSettings.Set(row.setting, Mathf.RoundToInt(v)); Show(row); });
        }
        for (int i = 0; i < languages.Length; i++)
        {
            int language = i;
            languages[i].onValueChanged.AddListener(on => { if (on) GameSettings.Set(Setting.Language, language); });
        }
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
        row.value.text = row.setting == Setting.Dither ? Loc.Get(label) : label;
    }
}
