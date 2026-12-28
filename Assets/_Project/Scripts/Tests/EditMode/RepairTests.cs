using NUnit.Framework;
using UnityEngine;

/// <summary>수리 의뢰의 공정 순서·판정과 조립대 파츠 재고.</summary>
public class RepairTests
{
    static ForgingSession Repair(int hits, int quenches, float grind)
    {
        var s = new ForgingSession(10, 30, 5, 10, 60f, 0.25f, 1.5f, 3f, new System.Random(1), hits, Mathf.Max(1, quenches));
        s.BeginRepair(quenches > 0, grind);
        return s;
    }

    static void Do(ForgingSession s, ForgeTarget t) { Assert.IsTrue(s.TryBegin(t), t + " 시작"); s.Finish(); }

    static void Heat(ForgingSession s) { for (int i = 0; i < 30; i++) s.Tick(0.1f, inFire: true); }

    static void Quench(ForgingSession s)
    {
        Assert.IsTrue(s.TryBegin(ForgeTarget.Quench));
        s.BeginQuench();
        for (int i = 0; i < 40; i++) s.Tick(0.1f);
        s.Finish();
    }

    [Test]
    public void GrindOnly_StartsAtGrinder_AndCannotBeReheated()
    {
        var s = Repair(0, 0, 0.55f);
        Assert.AreEqual(55, GrindMap.Percent(s.Grind));
        Heat(s);
        Assert.AreEqual(0f, s.Heat);
        Do(s, ForgeTarget.Grind);
        s.SetGrind(0.75f);
        Assert.AreEqual(75, GrindMap.Percent(s.Grind));
    }

    [Test]
    public void Requench_WithoutHits_GoesFromFireToOil_ThenGrinder()
    {
        var s = Repair(0, 1, 0.5f);
        Assert.AreEqual(ForgeTarget.None, s.Next, "달구기 전");
        Heat(s);
        Assert.AreEqual(ForgeTarget.Quench, s.Next, "단조 없이 바로 담금질");
        Quench(s);
        Assert.AreEqual(1, s.Durability);
        Assert.AreEqual(ForgeTarget.Grind, s.Next);
        Assert.AreEqual(0.5f, s.Grind, "맡을 때 연마율 유지");
    }

    [Test]
    public void Forge_NeedsEveryHit_AndEveryQuench_BeforeGrinding()
    {
        var s = Repair(5, 2, 0.4f);
        for (int q = 1; q <= 2; q++)
        {
            Heat(s);
            Do(s, ForgeTarget.Anvil);
            for (int i = 0; i < 5; i++)
            {
                Assert.AreNotEqual(ForgeTarget.Quench, s.Next);
                Assert.IsTrue(s.TryBegin(ForgeTarget.Ore));
                Assert.IsTrue(s.RegisterHit());
                s.Finish();
            }
            s.Lift();
            Quench(s);
            Assert.AreEqual(q == 2 ? ForgeTarget.Grind : ForgeTarget.None, s.Next, "담금질이 남으면 연마를 시작하지 못함");
        }
    }

    [Test]
    public void RestingAtAnyStage_KeepsProgress_AndNeverCompletes()
    {
        var s = Repair(5, 1, 0.4f);
        void Rest(ForgeTarget next)   // 진열대에 놓았다 다시 집음
        {
            var before = (s.Step, s.Heat, s.TemperHits, s.Durability, s.Grind);
            Assert.IsFalse(s.TryBegin(ForgeTarget.Complete), "임시 배치는 완료가 아님");
            s.Lift();
            Assert.AreEqual(before, (s.Step, s.Heat, s.TemperHits, s.Durability, s.Grind));
            Assert.AreEqual(next, s.Next);
        }
        Rest(ForgeTarget.None);   // 달구기 전
        Heat(s);
        Rest(ForgeTarget.Anvil);
        Do(s, ForgeTarget.Anvil);
        for (int i = 0; i < 5; i++)
        {
            if (i == 2) { s.Lift(); Rest(ForgeTarget.Anvil); Do(s, ForgeTarget.Anvil); }   // 타격 도중
            Assert.IsTrue(s.TryBegin(ForgeTarget.Ore));
            Assert.IsTrue(s.RegisterHit());
            s.Finish();
        }
        s.Lift();
        Rest(ForgeTarget.Quench);
        Quench(s);
        Rest(ForgeTarget.Grind);
        Do(s, ForgeTarget.Grind);
        s.SetGrind(0.6f);
        s.Lift();
        Rest(ForgeTarget.Grind);
        Do(s, ForgeTarget.Grind);
        s.SetGrind(1f);
        s.Lift();
        Assert.AreEqual(ForgeStep.Ground, s.Step);
        Rest(ForgeTarget.None);
        Assert.IsFalse(s.IsDone);
    }

    [Test]
    public void DisplaySlots_HoldLoanAndOwnSwords_WithoutOverlap_AndFreeOnPickOrReturn()
    {
        var root = new GameObject("OreSetTest");
        try
        {
            T Child<T>(string name, float x) where T : Component
            {
                var go = new GameObject(name);
                go.transform.SetParent(root.transform);
                go.transform.position = new Vector3(x, 0f, 0f);
                return typeof(T) == typeof(Transform) ? (T)(Component)go.transform : go.AddComponent<T>();
            }
            WorkStation bench = Child<WorkStation>("bench", 0f), storage = Child<WorkStation>("storage", 0f), desk = Child<WorkStation>("desk", 0f);
            var ores = new OreView[4];
            for (int i = 0; i < 4; i++) ores[i] = Child<OreView>("ore" + i, 0f);
            var slots = new Transform[3];
            for (int i = 0; i < 3; i++) slots[i] = Child<Transform>("slot" + i, i + 1f);
            var set = root.AddComponent<OreSet>();
            var so = new UnityEditor.SerializedObject(set);
            void Fill(string name, Object[] items)
            {
                var p = so.FindProperty(name);
                p.arraySize = items.Length;
                for (int i = 0; i < items.Length; i++) p.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
            }
            Fill("ores", ores);
            Fill("displaySlots", slots);
            so.FindProperty("home").objectReferenceValue = bench;
            so.FindProperty("storage").objectReferenceValue = storage;
            so.FindProperty("loan").objectReferenceValue = ores[3];
            so.FindProperty("loanDesk").objectReferenceValue = desk;
            so.ApplyModifiedPropertiesWithoutUndo();
            var flags = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            typeof(OreSet).GetMethod("Awake", flags).Invoke(set, null);
            ((bool[])typeof(OreSet).GetField("_sold", flags).GetValue(set))[3] = false;   // 손님 검을 맡음
            set.Restock(3);

            var used = new System.Collections.Generic.HashSet<Vector3>();
            foreach (int i in new[] { 3, 0, 1 })
            {
                Assert.IsTrue(set.Current == ores[i] || set.Select(ores[i]));
                set.Lift();
                Assert.IsTrue(set.FreeSlot(bench, out var pose));
                Assert.IsTrue(used.Add(pose.position), "겹치지 않는 자리");
                Assert.AreEqual(slots[i == 3 ? 2 : i].position, pose.position, "손님 검은 끝자리, 제작 검은 앞자리부터");
                set.Place(bench, pose);
            }
            Assert.IsTrue(set.Select(ores[2]));
            Assert.IsFalse(set.FreeSlot(bench, out _), "가득 참");
            Assert.IsTrue(set.Select(ores[3]), "다른 검을 다룬 뒤에도 손님 검을 다시 고름");
            Assert.IsTrue(set.OnLoan);
            set.Lift();
            Assert.IsTrue(set.FreeSlot(bench, out var freed), "집으면 비워짐");
            set.Place(bench, freed);
            Assert.IsFalse(set.FreeSlot(bench, out _));
            set.Sell();
            Assert.IsTrue(set.FreeSlot(bench, out _), "돌려주면 비워짐");
            for (int i = 0; i < 4; i++) Assert.IsFalse(set.CanRestock(i), "손님 검은 구매할 빈 광석 자리가 아님");

            Assert.IsTrue(set.Select(ores[0]));
            set.Lift();
            Assert.IsFalse(set.CanSelect(ores[1]), "든 채로는 다른 광석을 못 고름");
            set.SetDown(null, new Rect(-0.1f, -0.1f, 0.2f, 0.2f));
            Assert.IsTrue(set.OnFloor(ores[0]));
            Assert.IsTrue(set.FloorBlocked(new Footprint(Vector2.zero, Vector2.one, 0f)), "바닥 재료 위에 설비를 못 놓음");
            Assert.IsTrue(set.Select(ores[1]), "바닥에 놓으면 다른 광석을 고름");
            Assert.IsTrue(set.Select(ores[0]), "바닥에 놓은 광석을 다시 고름");
            set.Lift();
            Assert.IsFalse(set.OnFloor(ores[0]), "집으면 바닥 기록이 지워짐");
        }
        finally { Object.DestroyImmediate(root); }
    }

    [Test]
    public void Check_ReportsMissingConditions()
    {
        var a = ScriptableObject.CreateInstance<PartDefinition>();
        var need = new RepairOffer(new RepairJob { quenches = 1, minGrind = 75, pay = 45 }, new SwordLoadout { blade = a }).Need;
        Assert.AreEqual(Refusal.LowGrind | Refusal.LowQuench, ContractJudge.Check(need, new SwordFacts { design = a, grindPercent = 74 }));
        Assert.AreEqual(Refusal.None, ContractJudge.Check(need, new SwordFacts { design = a, grindPercent = 75, quenches = 1 }));
        Object.DestroyImmediate(a);
    }

    [Test]
    public void EveryOffer_IsACompleteSword_AndGemsOnlyWhereAsked()
    {
        var terms = UnityEditor.AssetDatabase.LoadAssetAtPath<RepairTerms>("Assets/_Project/Data/Contracts/Repairs.asset");
        var blade = UnityEditor.AssetDatabase.LoadAssetAtPath<PartDefinition>("Assets/_Project/Data/Parts/BladeA.asset");
        var rng = new System.Random(1);
        for (int n = 0; n < 30; n++)
            foreach (var job in terms.jobs)
            {
                var offer = terms.Draw(job, new[] { blade }, rng);
                Assert.AreSame(blade, offer.Need.design);
                Assert.AreEqual(1, offer.sword.parts.FindAll(p => p.def.slot == PartSlot.Guard).Count);
                Assert.AreEqual(1, offer.sword.parts.FindAll(p => p.def.slot == PartSlot.Handle).Count);
                Assert.AreEqual(job.gem, offer.sword.parts.Exists(p => p.def.slot == PartSlot.Ornament));
            }
        Assert.IsTrue(System.Array.Exists(terms.jobs, j => j.gem));
    }

    [Test]
    public void Shelf_SpendsStockOnTake_AndMoneyOnRefill_Once()
    {
        PartDefinition guard = ScriptableObject.CreateInstance<PartDefinition>(), gem = ScriptableObject.CreateInstance<PartDefinition>(), handle = ScriptableObject.CreateInstance<PartDefinition>();
        var table = ScriptableObject.CreateInstance<SupplyTable>();
        table.items = new[] { new SupplyTable.Item { part = guard, price = 10, start = 1, max = 1 }, new SupplyTable.Item { part = gem, price = 15, start = 1, max = 1 } };
        var shelf = new PartShelf(table);
        var purse = new Purse();
        purse.Earn(12, 0);
        Assert.IsFalse(shelf.CanRefill(1000), "가득 참");
        Assert.IsTrue(shelf.Take(handle), "목록에 없는 파츠는 무한");
        Assert.IsTrue(shelf.Take(guard));
        Assert.IsFalse(shelf.Take(guard), "재고 0");
        Assert.IsTrue(shelf.Take(gem));
        Assert.AreEqual(12, purse.Money, "쓰는 것만으로는 돈이 줄지 않음");
        Assert.IsTrue(shelf.CanRefill(purse.Money));
        Assert.AreEqual(1, shelf.Refill(purse), "살 수 있는 것만");
        Assert.AreEqual(2, purse.Money);
        Assert.IsTrue(shelf.Has(guard));
        Assert.IsFalse(shelf.Has(gem));
        Assert.IsFalse(shelf.CanRefill(purse.Money));
        purse.Earn(20, 0);
        Assert.AreEqual(1, shelf.Refill(purse));
        Assert.AreEqual(0, shelf.Refill(purse), "겹쳐 불러도 한 번만");
        Assert.AreEqual(7, purse.Money);
        foreach (var o in new Object[] { guard, gem, handle, table }) Object.DestroyImmediate(o);
    }
}
