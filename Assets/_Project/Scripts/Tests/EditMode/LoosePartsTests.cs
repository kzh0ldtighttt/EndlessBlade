using NUnit.Framework;
using UnityEngine;

public class LoosePartsTests
{
    [Test]
    public void OnePart_GoesToOneTaker_AndTheTrayCountsItOnce()
    {
        var part = ScriptableObject.CreateInstance<PartDefinition>();
        var table = ScriptableObject.CreateInstance<SupplyTable>();
        table.items = new[] { new SupplyTable.Item { part = part, price = 10, start = 1, max = 1 } };
        var model = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Object.DestroyImmediate(model.GetComponent<Collider>());
        model.transform.SetPositionAndRotation(new Vector3(1f, 0.6f, 2f), Quaternion.Euler(90f, 270f, 0f));
        model.transform.localScale = new Vector3(0.1f, 0.4f, 0.05f);
        LoosePart loose = null;
        try
        {
            var shelf = new PartShelf(table);
            loose = LoosePart.Copy(part, model.transform);
            Assert.IsTrue(shelf.Borrow(part));
            Assert.IsTrue(shelf.CanRefill(10));
            Assert.IsFalse(shelf.CanRefill(10, skipOut: true), "들고 나간 파츠는 저절로 다시 사지 않음");
            Assert.AreEqual(1, shelf.Room(part));
            Assert.AreEqual(0.4f, loose.Size.z, 1e-3f, "긴 쪽 = z");
            Assert.AreEqual(0.05f, loose.Size.y, 1e-3f, "누운 두께 = y");
            var home = loose.Over(model.transform);
            Assert.Less((home.position - loose.Body.position).magnitude, 1e-3f);
            Assert.Less(Quaternion.Angle(home.rotation, loose.Body.rotation), 0.1f);

            var floor = new LooseParts();
            floor.Add(loose);
            floor.Add(loose);
            Assert.AreEqual(1, floor.Count);
            Assert.AreSame(loose, floor.Find(loose.Touch));
            Assert.IsTrue(floor.Claim(loose), "먼저 집은 쪽");
            Assert.IsFalse(floor.Claim(loose), "늦은 쪽");
            Assert.IsTrue(shelf.Return(part));
            Assert.IsFalse(shelf.Return(part), "자리 없음");
            Assert.IsTrue(shelf.Take(part));
            Assert.IsTrue(shelf.CanRefill(10, skipOut: true), "써서 빈 것은 보충 대상");
            Assert.IsTrue(shelf.Add(part));
            Assert.AreEqual(0, shelf.Room(part));
        }
        finally
        {
            if (loose != null) Object.DestroyImmediate(loose.Body.gameObject);
            foreach (var o in new Object[] { model, part, table }) Object.DestroyImmediate(o);
        }
    }
}
