using NUnit.Framework;

public class SettingOptionsTests
{
    [TestCase(Setting.CellSize, 2f, "2")]
    [TestCase(Setting.Levels, 32f, "32")]
    [TestCase(Setting.Dither, 32f, "setting.dither.2")]   // 머티리얼 기본값 30은 선택지에 없음
    [TestCase(Setting.Mix, 1f, "1")]
    public void MaterialDefaults_SnapToOptions(Setting s, float expected, string label)
    {
        float material = s == Setting.Dither ? 30f : expected;
        int i = SettingOptions.Nearest(s, material);
        Assert.AreEqual(expected, SettingOptions.Value(s, i));
        Assert.AreEqual(label, SettingOptions.Label(s, i));
    }

    [Test]
    public void Sfx_IsPercent()
    {
        Assert.AreEqual(101, SettingOptions.Count(Setting.Sfx));
        Assert.AreEqual(0.35f, SettingOptions.Value(Setting.Sfx, 35), 1e-5f);
        Assert.AreEqual("35%", SettingOptions.Label(Setting.Sfx, 35));
        Assert.AreEqual("0.5", SettingOptions.Label(Setting.Mix, 1));
    }

    [Test]
    public void SavedKeys_KeepTheirNamesAndOrder()   // 이름 = 저장 키, 순서 = 프리팹에 저장된 번호
    {
        CollectionAssert.AreEqual(new[] { "Sfx", "CellSize", "Levels", "Dither", "Mix", "Language", "Brightness", "TextSize" }, System.Enum.GetNames(typeof(Setting)));
    }

    [TestCase(Setting.Brightness, "100%")]
    [TestCase(Setting.TextSize, "setting.textSize.1")]
    public void NewSettings_StartUnchanged(Setting s, string label)
    {
        int i = SettingOptions.Nearest(s, 1f);
        Assert.AreEqual(1f, SettingOptions.Value(s, i));   // 정확히 1이어야 셰이더와 글자가 지금 그대로
        Assert.AreEqual(label, SettingOptions.Label(s, i));
    }

    [Test]
    public void TextSize_NormalKeepsEverySize()
    {
        for (int size = 1; size <= 60; size++) Assert.AreEqual(size, SettingOptions.ScaledSize(size, SettingOptions.Value(Setting.TextSize, 1)));
        Assert.AreEqual(24, SettingOptions.ScaledSize(20, SettingOptions.Value(Setting.TextSize, 2)));
        Assert.AreEqual(17, SettingOptions.ScaledSize(20, SettingOptions.Value(Setting.TextSize, 0)));
    }
}
