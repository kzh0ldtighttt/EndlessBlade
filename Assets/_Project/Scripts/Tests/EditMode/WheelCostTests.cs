using NUnit.Framework;

public class WheelCostTests
{
    const float Min = 0.0842f, Max = 1.0442f, Total = 1000f, Doubling = 0.15f;
    static int Cost(float from, float to) => WheelCost.Of(new WheelWidthChange(from, to), Min, Max, Total, Doubling);

    [Test]
    public void FullExpansion_CostsTotal_ShrinkAndSameAreFree()
    {
        Assert.AreEqual(1000, Cost(Min, Max));
        Assert.AreEqual(0, Cost(Max, Min));
        Assert.AreEqual(0, Cost(0.5f, 0.5f));
    }

    [Test]
    public void SplitExpansion_SumsToSame_AndGetsSteeper()
    {
        float mid = 0.5642f;
        Assert.AreEqual(Cost(Min, Max), Cost(Min, mid) + Cost(mid, Max), "나눠 넓혀도 합이 같음");
        Assert.Less(Cost(Min, Min + 0.1f), Cost(Max - 0.1f, Max), "끝으로 갈수록 비쌈");
        Assert.GreaterOrEqual(Cost(Min, Min + 0.005f), 1, "넓히면 최소 1G");
    }
}
