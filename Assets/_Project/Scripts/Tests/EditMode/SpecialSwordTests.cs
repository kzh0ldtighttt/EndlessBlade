using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

/// <summary>특수 검: 지정된 가드·손잡이만 받고, 수리 의뢰에는 정한 확률로만, 지정된 조합으로만 나온다.</summary>
public class SpecialSwordTests
{
    readonly List<Object> _made = new List<Object>();
    PartDefinition _plain, _special, _guard, _handle, _signGuard, _signHandle, _gem;
    RepairTerms _terms;

    PartDefinition Part(PartSlot slot, params AttachPoint[] sockets)
    {
        var p = ScriptableObject.CreateInstance<PartDefinition>();
        _made.Add(p);
        p.slot = slot;
        p.sockets = sockets;
        return p;
    }

    [SetUp]
    public void SetUp()
    {
        AttachPoint Socket(PartSlot s) => new AttachPoint { accepts = s };
        _plain = Part(PartSlot.Blade, Socket(PartSlot.Guard), Socket(PartSlot.Handle));
        _special = Part(PartSlot.Blade, Socket(PartSlot.Guard), Socket(PartSlot.Handle));
        _guard = Part(PartSlot.Guard); _signGuard = Part(PartSlot.Guard);
        _handle = Part(PartSlot.Handle); _signHandle = Part(PartSlot.Handle);
        _gem = Part(PartSlot.Ornament);
        _special.signature = new[] { _signGuard, _signHandle };
        _terms = ScriptableObject.CreateInstance<RepairTerms>();
        _made.Add(_terms);
        _terms.guards = new[] { _guard };
        _terms.handles = new[] { _handle };
    }

    [TearDown]
    public void TearDown() { foreach (var o in _made) Object.DestroyImmediate(o); _made.Clear(); }

    [Test]
    public void SpecialBlade_TakesOnlyItsOwnGuardAndHandle()
    {
        Assert.IsTrue(_special.Takes(_signGuard) && _special.Takes(_signHandle) && _special.Takes(_gem));
        Assert.IsFalse(_special.Takes(_guard) || _special.Takes(_handle));
        Assert.IsTrue(_plain.Takes(_guard) && _plain.Takes(_handle));
    }

    [TestCase(0f, 0)]
    [TestCase(1f, 200)]
    public void RepairOffer_FollowsChance_AndUsesSignatureParts(float chance, int specials)
    {
        _terms.specialChance = chance;
        var rng = new System.Random(3);
        int seen = 0;
        for (int i = 0; i < 200; i++)
        {
            var sword = _terms.Draw(new RepairJob(), new[] { _plain, _special }, rng).sword;
            bool special = sword.blade == _special;
            if (special) seen++;
            Assert.AreEqual(2, sword.parts.Count);
            Assert.AreEqual(special ? _signGuard : _guard, sword.parts[0].def);
            Assert.AreEqual(special ? _signHandle : _handle, sword.parts[1].def);
        }
        Assert.AreEqual(specials, seen);
    }

    [Test]
    public void GemJob_NeverDrawsSpecialSword()
    {
        _terms.specialChance = 1f;
        _terms.guards = new[] { Part(PartSlot.Guard, new AttachPoint { accepts = PartSlot.Ornament }) };
        _terms.gems = new[] { _gem };
        var sword = _terms.Draw(new RepairJob { gem = true }, new[] { _plain, _special }, new System.Random(3)).sword;
        Assert.AreEqual(_plain, sword.blade);
        Assert.IsTrue(sword.parts.Exists(p => p.def == _gem));
    }
}
