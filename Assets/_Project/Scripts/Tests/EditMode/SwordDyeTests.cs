using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>검마다 따로 갖는 염색 색: 같은 파츠를 쓰는 두 검의 색 분리, 저장 형식으로 바꿨다 되살려도 유지, 색이 없으면 파츠 기본 색.</summary>
public class SwordDyeTests
{
    static PartDefinition Part(string id) => AssetDatabase.LoadAssetAtPath<PartDefinition>("Assets/_Project/Data/Parts/" + id + ".asset");
    static readonly Color Red = new Color32(170, 40, 40, 255);

    SwordAssembly _a, _b;

    [SetUp]
    public void SetUp() { _a = Build(); _b = Build(); }

    [TearDown]
    public void TearDown() { Object.DestroyImmediate(_a.gameObject); Object.DestroyImmediate(_b.gameObject); }

    static SwordAssembly Build()
    {
        var sword = new GameObject("Sword").AddComponent<SwordAssembly>();
        sword.AttachRoot(Part("BladeA"));
        Assert.IsTrue(sword.AutoAttach(Part("GuardB")));
        Assert.IsTrue(sword.AutoAttach(Part("HandleB")));
        Assert.IsTrue(sword.AutoAttach(Part("Ornament")));
        return sword;
    }

    [Test]
    public void EveryGuardAndHandle_CanBeDyed([Values("GuardA", "GuardB", "GuardC", "HandleA", "HandleB", "HandleC", "HandleD")] string id)
    {
        var part = Part(id);
        var materials = part.prefab.GetComponentInChildren<Renderer>().sharedMaterials;
        Assert.AreEqual(2, materials.Length);
        Assert.AreEqual("Dye", materials[part.dyeSlot].name);
        Assert.IsTrue(part.undyedTexture, "염색 안 한 색 텍스처");
        Assert.AreEqual(Color.white, part.tint, "기본 색은 텍스처에 들어 있음");
        var sword = new GameObject("Sword").AddComponent<SwordAssembly>();   // 편집 모드에서는 파츠 교체(Destroy)를 할 수 없어 빈 칼날에 붙임
        try
        {
            sword.AttachRoot(Part("BladeA"));
            Assert.IsTrue(sword.AutoAttach(part));
            sword.SetDye(part.slot, Red);
            Assert.AreEqual(Red, sword.DyeOf(part.slot));
        }
        finally { Object.DestroyImmediate(sword.gameObject); }
    }

    [Test]
    public void SameParts_KeepTheirOwnColors()
    {
        _a.SetDye(PartSlot.Guard, Red);
        Assert.AreEqual(Red, _a.DyeOf(PartSlot.Guard));
        Assert.IsNull(_a.DyeOf(PartSlot.Handle));
        Assert.IsNull(_b.DyeOf(PartSlot.Guard));
    }

    [Test]
    public void Dye_SurvivesSaveFormat()
    {
        _a.SetDye(PartSlot.Guard, Red);
        var json = JsonUtility.ToJson(SwordRecordMap.ToRecord(SwordLoadout.From(_a, Part("BladeA"))));
        var back = SwordRecordMap.ToLoadout(JsonUtility.FromJson<SwordRecord>(json), new[] { Part("BladeA"), Part("GuardB"), Part("HandleB"), Part("Ornament") });
        back.BuildInto(_b);
        Assert.AreEqual((Color32)Red, (Color32)_b.DyeOf(PartSlot.Guard).Value);
        Assert.IsNull(_b.DyeOf(PartSlot.Handle));
        Assert.IsTrue(_b.IsAttached(PartSlot.Ornament));
    }
}
