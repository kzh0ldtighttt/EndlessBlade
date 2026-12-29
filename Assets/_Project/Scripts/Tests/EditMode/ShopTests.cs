using NUnit.Framework;
using UnityEngine;

/// <summary>상점 거래: 수령에 성공한 거래만 값을 한 번 치르고, 실패하면 소지금과 재고가 그대로다.</summary>
public class ShopTests
{
    [Test]
    public void Buy_PaysOnlyWhenReceived()
    {
        var purse = new Purse();
        purse.Earn(12, 0);
        int stock = 0;
        bool accept = false;
        var item = new ShopItem(ShopKind.Firewood, 5, 2, () => stock, () => { if (accept) stock++; return accept; });
        Assert.IsFalse(item.Buy(purse), "수령 실패");
        Assert.AreEqual(12, purse.Money);
        accept = true;
        Assert.IsTrue(item.Buy(purse));
        Assert.IsTrue(item.Buy(purse));
        Assert.AreEqual((2, 2), (stock, purse.Money));
        Assert.IsFalse(item.HasRoom);
        Assert.IsFalse(item.Buy(purse), "가득");
        stock = 0;
        Assert.IsTrue(item.HasRoom, "골드가 부족해도 버튼은 눌림");
        Assert.IsFalse(item.Buy(purse), "골드 부족");
        Assert.AreEqual((0, 2), (stock, purse.Money));
    }

    [Test]
    public void Shelf_OrderedStock_FillsToTheMiddle_LowestFirst()
    {
        var a = ScriptableObject.CreateInstance<PartDefinition>();
        var b = ScriptableObject.CreateInstance<PartDefinition>();
        var table = ScriptableObject.CreateInstance<SupplyTable>();
        table.items = new[] { new SupplyTable.Item { part = a, price = 10, start = 2, max = 5 }, new SupplyTable.Item { part = b, price = 10, start = 0, max = 5 } };
        var shelf = new PartShelf(table);
        var purse = new Purse();
        purse.Earn(25, 0);
        Assert.AreEqual(2, shelf.Stock(purse));
        Assert.AreEqual((2, 2, 5), (shelf.Count(a), shelf.Count(b), purse.Money), "적은 품목부터");
        purse.Earn(100, 0);
        Assert.AreEqual(2, shelf.Stock(purse));
        Assert.AreEqual((3, 3, 85), (shelf.Count(a), shelf.Count(b), purse.Money), "5개의 가운데 = 3개");
        Assert.IsFalse(shelf.CanStock(1000));
        for (int i = 0; i < 3; i++) Assert.IsTrue(shelf.Borrow(a));
        for (int i = 0; i < 2; i++) Assert.IsTrue(shelf.Deliver(a));
        Assert.IsFalse(shelf.CanStock(1000), "밖에 나온 것까지 합쳐 최대치를 넘지 않음");
        foreach (var o in new Object[] { a, b, table }) Object.DestroyImmediate(o);
    }

    [Test]
    public void Shelf_ShopFillsToMax_AssistantOnlyEmpty()
    {
        var guard = ScriptableObject.CreateInstance<PartDefinition>();
        var other = ScriptableObject.CreateInstance<PartDefinition>();
        var table = ScriptableObject.CreateInstance<SupplyTable>();
        table.items = new[] { new SupplyTable.Item { part = guard, price = 10, start = 1, max = 3 } };
        var shelf = new PartShelf(table);
        var purse = new Purse();
        purse.Earn(100, 0);
        Assert.IsFalse(shelf.CanRefill(100), "하나라도 있으면 보조는 채우지 않음");
        Assert.IsTrue(shelf.Add(guard));
        Assert.IsTrue(shelf.Add(guard));
        Assert.IsFalse(shelf.Add(guard), "가득");
        Assert.IsFalse(shelf.Add(other), "목록에 없는 파츠");
        for (int i = 0; i < 3; i++) Assert.IsTrue(shelf.Take(guard));
        Assert.AreEqual(1, shelf.Refill(purse));
        Assert.AreEqual((1, 90), (shelf.Count(guard), purse.Money));
        Assert.IsTrue(shelf.Deliver(guard), "산 것은 트레이 밖에");
        Assert.AreEqual((1, 2), (shelf.Count(guard), shelf.Owned(guard)));
        Assert.IsTrue(shelf.Deliver(guard));
        Assert.IsFalse(shelf.Deliver(guard), "트레이와 밖을 합쳐 가득");
        Assert.IsTrue(shelf.Return(guard));
        Assert.AreEqual((2, 3), (shelf.Count(guard), shelf.Owned(guard)));
        foreach (var o in new Object[] { guard, other, table }) Object.DestroyImmediate(o);
    }
}
