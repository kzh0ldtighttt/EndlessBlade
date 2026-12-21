using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>씬 밖(미리보기 씬)에서 PartDefinition으로 검을 조립해 정투영으로 찍는다. 런타임 SwordAssembly와 같은 소켓·플러그 계산(AttachMath, 칼날만 BladeFit).
/// 파츠 단독 검수·조립 비교용: AssemblyShot.Shoot("out.png", "front|side|bottom", 화면 높이(m), 중심 y, "BladeA", "GuardC", "HandleA", "OrnamentPear", null).
/// 이름은 Data/Parts의 에셋 이름, null이면 그 슬롯을 비움. 칼날이 없으면 가드·손잡이를 원점에 단독으로 놓는다.</summary>
public static class AssemblyShot
{
    const string Parts = "Assets/_Project/Data/Parts/";

    public static string Shoot(string path, string view, float height, float centerY, string blade, string guard, string handle, string front, string back, int px = 900)
    {
        var scene = EditorSceneManager.NewPreviewScene();
        try
        {
            var root = new GameObject("Sword");
            SceneManager.MoveGameObjectToScene(root, scene);
            Build(root.transform, blade, guard, handle, front, back);
            AddLight(scene, new Vector3(40f, -30f, 0f), 1.3f);
            AddLight(scene, new Vector3(-20f, 150f, 0f), 0.6f);
            return Render(scene, path, view, height, centerY, px);
        }
        finally { EditorSceneManager.ClosePreviewScene(scene); }
    }

    /// <summary>칼날 → 가드·손잡이(칼날 소켓) → 장식(가드 소켓 0·1). 칼날이 없으면 가드나 손잡이 하나를 원점에.</summary>
    static void Build(Transform root, string blade, string guard, string handle, string front, string back)
    {
        var bd = Load(blade);
        Transform guardTr = null; PartDefinition gd = Load(guard);
        if (bd)
        {
            var b = Spawn(root, bd, new Pose(Vector3.zero, Quaternion.identity));
            var socks = bd.fit ? bd.fit.SocketsOf(bd) : bd.sockets;
            foreach (var s in socks)
            {
                var d = s.accepts == PartSlot.Guard ? gd : s.accepts == PartSlot.Handle ? Load(handle) : null;
                if (!d) continue;
                var t = Spawn(root, d, AttachMath.Place(SocketPose(b, s), d.plug, d.scale));
                if (d == gd) guardTr = t;
            }
        }
        else if (gd) guardTr = Spawn(root, gd, new Pose(Vector3.zero, Quaternion.identity));
        else if (Load(handle)) Spawn(root, Load(handle), new Pose(Vector3.zero, Quaternion.identity));
        if (!guardTr) return;
        var names = new[] { front, back };
        int n = 0;
        foreach (var s in gd.sockets)
        {
            if (s.accepts != PartSlot.Ornament) continue;
            var od = n < 2 ? Load(names[n]) : null; n++;
            if (od) Spawn(root, od, AttachMath.Place(SocketPose(guardTr, s), od.plug, od.scale));
        }
    }

    static Pose SocketPose(Transform host, AttachPoint s) => new Pose(host.TransformPoint(s.position), host.rotation * Quaternion.Euler(s.euler));

    static Transform Spawn(Transform root, PartDefinition d, Pose pose)
    {
        var go = (GameObject)Object.Instantiate(d.prefab, root);
        go.transform.SetPositionAndRotation(pose.position, pose.rotation);
        go.transform.localScale = d.scale;
        return go.transform;
    }

    static PartDefinition Load(string name) => string.IsNullOrEmpty(name) ? null : AssetDatabase.LoadAssetAtPath<PartDefinition>(Parts + name + ".asset");

    static void AddLight(Scene scene, Vector3 euler, float intensity)
    {
        var go = new GameObject("Light");
        SceneManager.MoveGameObjectToScene(go, scene);
        var l = go.AddComponent<Light>(); l.type = LightType.Directional; l.intensity = intensity;
        go.transform.rotation = Quaternion.Euler(euler);
    }

    /// <summary>front = -z에서 +z로(앞 장식 쪽), back = +z에서, side = +x에서, bottom = 아래에서 위로, top = 위에서 아래로.</summary>
    static string Render(Scene scene, string path, string view, float height, float centerY, int px)
    {
        var go = new GameObject("Cam");
        SceneManager.MoveGameObjectToScene(go, scene);
        var cam = go.AddComponent<Camera>();
        cam.scene = scene; cam.orthographic = true; cam.orthographicSize = height * 0.5f;
        cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.45f, 0.45f, 0.47f);
        cam.nearClipPlane = 0.01f; cam.farClipPlane = 20f;
        var c = new Vector3(0f, centerY, 0f);
        var dir = view == "side" ? Vector3.left : view == "bottom" ? Vector3.up : view == "top" ? Vector3.down : view == "back" ? Vector3.back : Vector3.forward;
        go.transform.SetPositionAndRotation(c - dir * 5f, Quaternion.LookRotation(dir, view == "bottom" || view == "top" ? Vector3.forward : Vector3.up));
        int w = view == "bottom" || view == "top" ? px : px / 2;
        var rt = RenderTexture.GetTemporary(w, px, 24, RenderTextureFormat.ARGB32);
        var prev = RenderTexture.active;
        var tex = new Texture2D(w, px, TextureFormat.RGB24, false);
        try
        {
            cam.targetTexture = rt; cam.Render();
            RenderTexture.active = rt;
            tex.ReadPixels(new Rect(0, 0, w, px), 0, 0); tex.Apply();
            var folder = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(folder)) Directory.CreateDirectory(folder);
            File.WriteAllBytes(path, tex.EncodeToPNG());
        }
        finally
        {
            RenderTexture.active = prev; cam.targetTexture = null; RenderTexture.ReleaseTemporary(rt);
            Object.DestroyImmediate(tex);
        }
        return path;
    }
}
