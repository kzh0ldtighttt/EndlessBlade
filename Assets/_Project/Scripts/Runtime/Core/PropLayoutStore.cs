using System.Globalization;
using UnityEngine;

/// <summary>옮긴 설비의 위치(x, z)와 방향(도)을 설비 ID별로 PlayerPrefs에 저장한다. 저장값이 없거나 읽을 수 없으면 씬 기본 배치를 쓰도록 false.</summary>
public static class PropLayoutStore
{
    public static string Key(string id) => "Layout." + id;

    public static void Save(string id, Vector2 position, float yaw)
    {
        PlayerPrefs.SetString(Key(id), Format(position, yaw));
        PlayerPrefs.Save();   // 웹·모바일은 종료를 알리지 않을 수 있음
    }

    public static bool TryLoad(string id, out Vector2 position, out float yaw) => TryParse(PlayerPrefs.GetString(Key(id), ""), out position, out yaw);

    public static string Format(Vector2 position, float yaw) => string.Format(CultureInfo.InvariantCulture, "{0:R};{1:R};{2:R}", position.x, position.y, yaw);

    public static bool TryParse(string text, out Vector2 position, out float yaw)
    {
        position = default;
        yaw = 0f;
        var parts = text.Split(';');
        return parts.Length == 3 && Number(parts[0], out position.x) && Number(parts[1], out position.y) && Number(parts[2], out yaw);
    }

    static bool Number(string text, out float value) =>
        float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value) && !float.IsNaN(value) && !float.IsInfinity(value);
}
