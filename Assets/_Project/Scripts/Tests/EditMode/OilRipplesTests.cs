using NUnit.Framework;
using UnityEngine;

public class OilRipplesTests
{
    static OilRipples Make() => new OilRipples(radius: 0.2f, speed: 0.25f, wavelength: 0.045f, width: 0.04f, decay: 0.7f, edge: 0.02f);

    [Test]
    public void Flat_UntilPulse_AndOutsideRadius()
    {
        var w = Make();
        Assert.IsTrue(w.Calm);
        Assert.AreEqual(0f, w.Height(Vector2.zero));
        w.Add(new Vector2(0.19f, 0f), 0.01f);
        Assert.IsFalse(w.Calm);
        Assert.AreEqual(0f, w.Height(new Vector2(0.21f, 0f)), "통 밖은 그리지 않음");
        Assert.AreEqual(0f, w.Height(new Vector2(0f, 0.2f)), 1e-6f, "벽에서 0");
    }

    [Test]
    public void Ring_TravelsOutward_FromContact()
    {
        var w = Make();
        var contact = new Vector2(0.05f, 0f);
        w.Add(contact, 0.01f);
        Assert.Greater(w.Height(contact), 0.009f, "닿은 순간 접촉점이 솟음");
        w.Advance(0.4f);   // 앞머리 = 0.1m
        float front = Mathf.Abs(w.Height(contact + new Vector2(0f, 0.1f)));
        Assert.Greater(front, 0.003f, "앞머리에 물결");
        Assert.Less(Mathf.Abs(w.Height(contact)), front * 0.1f, "지나간 접촉점은 잔잔");
    }

    [Test]
    public void FadesToCalm_AndClearResets()
    {
        var w = Make();
        w.Add(Vector2.zero, 0.01f);
        w.Advance(10f);
        Assert.IsTrue(w.Calm, "시간이 지나면 잔잔");
        w.Add(Vector2.zero, 0.01f);
        w.Clear();
        Assert.IsTrue(w.Calm);
        Assert.AreEqual(0f, w.Height(Vector2.zero));
    }
}
