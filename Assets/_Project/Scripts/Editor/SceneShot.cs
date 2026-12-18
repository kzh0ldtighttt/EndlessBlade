using System.IO;
using UnityEngine;

/// <summary>임시 카메라로 지금 씬을 한 장 찍어 PNG로 저장한다(Main Camera는 건드리지 않음). 같은 위치·방향·화각으로 다시 찍어 전후를 비교할 때 쓴다.
/// 에디터·플레이 모두 가능: SceneShot.Capture("경로.png", 눈 위치, 바라볼 점, 화각, 가로, 세로).</summary>
public static class SceneShot
{
    public static string Capture(string path, Vector3 eye, Vector3 target, float fov = 60f, int width = 1080, int height = 1920)
    {
        var go = new GameObject("SceneShotCamera") { hideFlags = HideFlags.HideAndDontSave };
        var cam = go.AddComponent<Camera>();
        var main = Camera.main;
        if (main) { cam.CopyFrom(main); cam.targetTexture = null; }
        go.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(target - eye, Vector3.up));
        cam.fieldOfView = fov;
        cam.nearClipPlane = 0.02f;
        var rt = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32);
        cam.targetTexture = rt;
        cam.Render();
        var prev = RenderTexture.active;
        RenderTexture.active = rt;
        var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
        tex.Apply();
        RenderTexture.active = prev;
        cam.targetTexture = null;
        RenderTexture.ReleaseTemporary(rt);
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        Object.DestroyImmediate(go);
        return path;
    }
}
