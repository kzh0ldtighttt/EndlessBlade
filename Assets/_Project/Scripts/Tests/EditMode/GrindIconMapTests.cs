using NUnit.Framework;

public class GrindIconMapTests
{
    [Test]
    public void LeftmostColumnIsBladeRoot_RightmostIsTip_EmptyColumnsSkipped()
    {
        // 4×1 마스크: 0열 비어 있음, 1~3열 칼날. 칼날은 길이 0.25부터 → 열 가운데 0.375·0.625·0.875 × 8칸
        var alpha = new byte[] { 0, 255, 255, 255 };
        var c = GrindIconMap.Columns(alpha, 4, 1, 0.25f, 8);
        CollectionAssert.AreEqual(new[] { -1, 3, 5, 7 }, c);
    }
}
