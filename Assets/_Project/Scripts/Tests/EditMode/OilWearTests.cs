using NUnit.Framework;

/// <summary>담금질 기름: 통에 쌓인 횟수가 다 차면 갈기 전까지 쓸 수 없다.</summary>
public class OilWearTests
{
    [Test]
    public void SpentAfterTenDips_UntilChanged()
    {
        var oil = new OilWear();
        Assert.IsFalse(oil.Used);
        float dirt = oil.Dirt;
        for (int i = 0; i < 10; i++)
        {
            Assert.IsFalse(oil.Spent, i + "번 쓴 기름");
            oil.Dip();
            Assert.Greater(oil.Dirt, dirt, "쓸 때마다 흐려짐");
            dirt = oil.Dirt;
        }
        Assert.IsTrue(oil.Spent);
        Assert.AreEqual(1f, oil.Dirt);
        oil.Change();
        Assert.IsFalse(oil.Spent);
        Assert.IsFalse(oil.Used);
        Assert.AreEqual(0f, oil.Dirt);
    }

    [Test]
    public void LimitIsAdjustable()
    {
        var oil = new OilWear(2);
        oil.Dip();
        Assert.IsFalse(oil.Spent);
        oil.Dip();
        Assert.IsTrue(oil.Spent);
    }
}
