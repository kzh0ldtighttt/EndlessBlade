using NUnit.Framework;

public class GrindIconMapTests
{
    [Test]
    public void LeftmostColumnIsTangEnd_RightmostIsTip_EmptyColumnsSkipped()
    {
        // 5×1 마스크: 0열 비어 있음, 1~4열 칼날(탱 포함) → 열 가운데 0.125·0.375·0.625·0.875 × 8칸
        var alpha = new byte[] { 0, 255, 255, 255, 255 };
        CollectionAssert.AreEqual(new[] { -1, 1, 3, 5, 7 }, GrindIconMap.Columns(alpha, 5, 1, 8));
    }
}
