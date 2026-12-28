using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public class CarryClearanceTests
{
    // 다른 콜라이더가 없는 먼 곳에서 검사
    static readonly Vector3 Eye = new Vector3(500f, 500f, 500f);
    GameObject _tool, _wall;
    CarryClearance _clearance;

    [SetUp]
    public void SetUp()
    {
        _tool = new GameObject("Tool");
        _clearance = _tool.AddComponent<CarryClearance>();
        var so = new SerializedObject(_clearance);
        so.FindProperty("tuck").vector3Value = Vector3.back * 0.7f;
        var shape = so.FindProperty("shape");
        shape.arraySize = 1;
        shape.GetArrayElementAtIndex(0).FindPropertyRelative("b").vector3Value = Vector3.forward * 0.2f;
        shape.GetArrayElementAtIndex(0).FindPropertyRelative("radius").floatValue = 0.03f;
        so.ApplyModifiedPropertiesWithoutUndo();
        _wall = new GameObject("Wall", typeof(BoxCollider));
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(_tool);
        Object.DestroyImmediate(_wall);
    }

    void PlaceWall(Vector3 offset, Vector3 size)
    {
        _wall.transform.position = Eye + offset;
        _wall.transform.localScale = size;
        Physics.SyncTransforms();
    }

    static Pose View(float yaw) => new Pose(Eye, Quaternion.Euler(0f, yaw, 0f));
    float Need(float fromYaw, float toYaw)
    {
        var to = View(toYaw);
        return _clearance.Need(View(fromYaw), to, new Pose(to.position + to.rotation * Vector3.forward * 0.7f, to.rotation), false);
    }

    [Test]
    public void PullsOnlyAsMuchAsTheWallRequires()
    {
        PlaceWall(new Vector3(0f, 0f, 2.5f), new Vector3(4f, 4f, 1f));
        Assert.AreEqual(0f, Need(0f, 0f), 1e-3f);
        PlaceWall(new Vector3(0f, 0f, 1.25f), new Vector3(4f, 4f, 1f));   // 앞면 0.75m
        Assert.That(Need(0f, 0f), Is.InRange(0.1f, 0.9f));
        _wall.GetComponent<BoxCollider>().isTrigger = true;
        Assert.AreEqual(0f, Need(0f, 0f), 1e-3f);
    }

    [Test]
    public void WallBehindDoesNotPull()
    {
        PlaceWall(new Vector3(0f, 0f, -0.6f), new Vector3(4f, 4f, 1f));
        Assert.AreEqual(0f, Need(0f, 0f), 1e-3f);
    }

    [Test]
    public void FastTurnSeesThePostBetweenBothViews()
    {
        PlaceWall(new Vector3(0f, 0f, 0.8f), new Vector3(0.1f, 4f, 0.1f));
        Assert.AreEqual(0f, Need(-20f, -20f), 1e-3f);
        Assert.AreEqual(0f, Need(20f, 20f), 1e-3f);
        Assert.Greater(Need(-20f, 20f), 0f);
    }
}
