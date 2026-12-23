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
}
