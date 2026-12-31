using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public class MetalStagesTests
{
    [Test]
    public void Next_CyclesCopperIronGold_OnThisPropOnly()
    {
        Texture2D copper = new Texture2D(1, 1), gold = new Texture2D(1, 1);
        MetalStages a = Make(copper, gold), b = Make(copper, gold);
        try
        {
            a.Next();
            Assert.IsNull(Shown(a), "철 = 모델 재질 그대로");
            a.Next();
            Assert.AreEqual(gold, Shown(a));
            a.Next();
            Assert.AreEqual(copper, Shown(a));
            b.Next();
            b.Next();
            Assert.AreEqual(copper, Shown(a), "다른 소품을 바꿔도 그대로");
        }
        finally { foreach (var o in new Object[] { a.gameObject, b.gameObject, copper, gold }) Object.DestroyImmediate(o); }
    }

    static MetalStages Make(Texture2D copper, Texture2D gold)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        var stages = go.AddComponent<MetalStages>();
        var so = new SerializedObject(stages);
        so.FindProperty("parts").arraySize = 1;
        var part = so.FindProperty("parts").GetArrayElementAtIndex(0);
        part.FindPropertyRelative("renderer").objectReferenceValue = go.GetComponent<MeshRenderer>();
        part.FindPropertyRelative("copper").objectReferenceValue = copper;
        part.FindPropertyRelative("gold").objectReferenceValue = gold;
        so.ApplyModifiedPropertiesWithoutUndo();
        return stages;
    }

    static Texture Shown(MetalStages stages)
    {
        var block = new MaterialPropertyBlock();
        stages.GetComponent<MeshRenderer>().GetPropertyBlock(block, 0);
        return block.GetTexture("baseColorTexture");
    }
}
