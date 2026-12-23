using System;
using UnityEngine;
using UnityEngine.UI;

/// <summary>환경설정 화면: 항목마다 슬라이더(선택지 순서)와 현재 값 글자를 GameSettings에 잇는다. 배치·글자는 프리팹이 정하고, 보이고 숨기는 것은 PauseScreen이 맡는다.</summary>
public class SettingsPanel : MonoBehaviour
{
    [Serializable] public class Row { public Setting setting; public Slider slider; public Text value; }

    [SerializeField] Row[] rows;

    void Awake()
    {
        foreach (var row in rows)
        {
            row.slider.wholeNumbers = true;
            row.slider.minValue = 0f;
            row.slider.maxValue = SettingOptions.Count(row.setting) - 1;
            row.slider.SetValueWithoutNotify(GameSettings.Index(row.setting));
            Show(row);
            row.slider.onValueChanged.AddListener(v => { GameSettings.Set(row.setting, Mathf.RoundToInt(v)); Show(row); });
        }
    }

    void OnEnable() => GameSettings.LanguageChanged += ShowAll;
    void OnDisable() => GameSettings.LanguageChanged -= ShowAll;

    void ShowAll()
    {
        foreach (var row in rows) Show(row);
    }

    static void Show(Row row)
    {
        var label = SettingOptions.Label(row.setting, GameSettings.Index(row.setting));
        row.slider.SetValueWithoutNotify(GameSettings.Index(row.setting));
        row.value.text = row.setting == Setting.Dither ? Loc.Get(label) : label;
    }
}
