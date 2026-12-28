using NUnit.Framework;
using UnityEngine;

public class FloorLogsTests
{
    [Test]
    public void DroppedLogs_AreFoundSeparately_AndBlockPlacement()
    {
        var held = new GameObject("log");
        var mesh = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Object.DestroyImmediate(mesh.GetComponent<Collider>());
        mesh.transform.SetParent(held.transform, false);
        mesh.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
        mesh.transform.localScale = new Vector3(0.4f, 0.1f, 0.1f);
        Transform a = null, b = null;
        try
        {
            var logs = new FloorLogs();
            a = logs.Add(held.transform);
            held.transform.position = Vector3.right * 2f;
            b = logs.Add(held.transform);
            var box = a.GetComponent<BoxCollider>();
            Assert.AreEqual(0.4f, box.size.z, 1e-4f, "길이 = 장작 z");
            Assert.AreEqual(0.1f, box.size.x, 1e-4f);
            Assert.AreEqual(a, logs.Find(box));
            Assert.AreEqual(b, logs.Find(b.GetComponent<BoxCollider>()));
            Assert.IsTrue(logs.Overlap(new Footprint(Vector2.zero, Vector2.one * 0.1f, 0f)));
            Assert.IsFalse(logs.Overlap(new Footprint(new Vector2(1f, 0f), Vector2.one * 0.1f, 0f)));
        }
        finally { foreach (var t in new[] { a, b, held.transform }) if (t) Object.DestroyImmediate(t.gameObject); }
    }
}
