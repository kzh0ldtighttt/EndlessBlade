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
        return _clearance.Need(View(fromYaw), to, new Pose(to.position + to.rotation * Vector3.forward * 0.7f, to.rotation), null);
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
        var so = new SerializedObject(_clearance);   // 몸체로 지정한 트리거만 장애물
        var bodies = so.FindProperty("bodies");
        bodies.arraySize = 1;
        bodies.GetArrayElementAtIndex(0).objectReferenceValue = _wall.GetComponent<BoxCollider>();
        so.ApplyModifiedPropertiesWithoutUndo();
        Assert.That(Need(0f, 0f), Is.InRange(0.1f, 0.9f));
    }

    [Test]
    public void LookingDown_PullsBackWithoutRising()
    {
        PlaceWall(new Vector3(0f, -0.4f, 0.75f), new Vector3(4f, 0.6f, 0.4f));
        var view = new Pose(Eye, Quaternion.Euler(45f, 0f, 0f));
        var carry = new Pose(Eye + view.rotation * Vector3.forward * 0.7f, view.rotation);
        float need = _clearance.Need(view, view, carry, null);
        Assert.That(need, Is.InRange(0.1f, 0.9f));   // 수평으로 물러나 비는 자리
        var so = new SerializedObject(_clearance);
        var viewer = new GameObject("Viewer").transform;
        try
        {
            viewer.SetPositionAndRotation(view.position, view.rotation);
            so.FindProperty("viewer").objectReferenceValue = viewer;
            so.ApplyModifiedPropertiesWithoutUndo();
            var offset = _clearance.Offset(carry, null);
            Assert.AreEqual(0f, offset.y, 1e-4f);
            Assert.AreEqual(-0.7f * need, offset.z, 1e-3f);   // 검사한 방향 그대로 적용
        }
        finally { Object.DestroyImmediate(viewer.gameObject); }
    }

    [Test]
    public void HeldMaterialIsCheckedToo()
    {
        PlaceWall(new Vector3(0f, 0f, 1.6f), new Vector3(4f, 4f, 1f));   // 앞면 1.1m: 도구(끝 0.93m)는 안 닿음
        var view = View(0f);
        var carry = new Pose(Eye + Vector3.forward * 0.7f, Quaternion.identity);
        Assert.AreEqual(0f, _clearance.Need(view, view, carry, null), 1e-3f);
        var load = new CarryClearance.Load { pose = new Pose(Vector3.forward * 0.3f, Quaternion.identity), bounds = new Bounds(Vector3.zero, Vector3.one * 0.2f) };
        Assert.Greater(_clearance.Need(view, view, carry, load), 0f);
    }

    [Test]
    public void FindsNarrowClearSpot()
    {
        PlaceWall(new Vector3(0f, 0f, 1.45f), new Vector3(4f, 4f, 1f));   // 앞면 0.95m: 약 2cm만 당기면 빔
        var behind = new GameObject("Behind", typeof(BoxCollider));       // 5cm 넘게 당기면 뒤에 닿음
        try
        {
            behind.transform.position = Eye + new Vector3(0f, 0f, 0.38f);
            behind.transform.localScale = new Vector3(4f, 4f, 0.4f);
            Physics.SyncTransforms();
            Assert.That(Need(0f, 0f), Is.InRange(0.01f, 0.08f));
        }
        finally { Object.DestroyImmediate(behind); }
    }

    [Test]
    public void ApproachingPullsBeforeContact_StandingStillDoesNot()
    {
        PlaceWall(new Vector3(0f, 0f, 1.7f), new Vector3(4f, 4f, 1f));   // 앞면 1.2m: 아직 안 닿음
        var view = View(0f);
        float Ahead(float distance, float speed)
        {
            var eye = new Pose(view.position + Vector3.forward * distance, view.rotation);
            return _clearance.Ahead(eye, new Pose(eye.position + Vector3.forward * 0.7f, eye.rotation), null, Vector3.forward * speed, 0f);
        }
        Assert.AreEqual(0f, Need(0f, 0f), 1e-3f);
        Assert.AreEqual(0f, Ahead(0f, 0f), 1e-3f);
        Assert.AreEqual(0f, Ahead(0f, -2.2f), 1e-3f);
        Assert.Greater(Ahead(0f, 2.2f), 0f);
        Assert.Greater(Ahead(0.15f, 2.2f), Ahead(0f, 2.2f));   // 가까울수록 더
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
