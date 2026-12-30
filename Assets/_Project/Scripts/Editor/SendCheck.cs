using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>플레이용 사본에 보내기 전 검사: 저장·컴파일·셰이더 → 새로 생긴 누락 참조 → 겪었던 실수(Mistakes).
/// 결과를 Library/SendCheck.txt에 남기고, Tools/PlayCopy/play_copy.ps1은 "통과"이고 그 뒤에 바뀐 파일이 없을 때만 보낸다.</summary>
public static class SendCheck
{
    const string Result = "Library/SendCheck.txt", KnownMissing = "Tools/PlayCopy/known_missing.txt";
    const string Refinement = "Assets/_Project/Scenes/RefinementScene.unity";

    [MenuItem("EndlessBlade/플레이용 전송 검사")]
    static void Menu() => Debug.Log("[SendCheck] " + Run());

    public static string Run()
    {
        File.Delete(Result);
        AssetDatabase.Refresh();
        var found = Unready().ToList();
        if (found.Count == 0)
        {
            AssetDatabase.SaveAssets();
            found.AddRange(BrokenShaders());
            found.AddRange(NewMissing());
            found.AddRange(Mistakes());
            found.AddRange(DesignMapBaker.Stale());
        }
        string text = found.Count == 0 ? "통과" : string.Join("\n", found);
        File.WriteAllText(Result, text);
        return text;
    }

    static IEnumerable<string> Unready()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) yield return "플레이 중";
        if (EditorApplication.isCompiling || EditorApplication.isUpdating) yield return "컴파일·임포트가 끝나지 않음";
        if (EditorUtility.scriptCompilationFailed) yield return "컴파일 오류";
        for (int i = 0; i < SceneManager.sceneCount; i++)
            if (SceneManager.GetSceneAt(i).isDirty) yield return "저장하지 않은 씬: " + SceneManager.GetSceneAt(i).name;
        if (!SceneManager.GetSceneByPath(Refinement).isLoaded) yield return "재련 씬을 연 뒤 검사할 것";
    }

    static IEnumerable<string> BrokenShaders() => AssetDatabase.FindAssets("t:Shader", new[] { "Assets/_Project" })
        .Select(AssetDatabase.GUIDToAssetPath)
        .Where(path => ShaderUtil.ShaderHasError(AssetDatabase.LoadAssetAtPath<Shader>(path)))
        .Select(path => "셰이더 오류: " + path);

    /// <summary>누락 참조 검사에서 이미 아는 것(KnownMissing)을 뺀 나머지.</summary>
    static IEnumerable<string> NewMissing()
    {
        var known = File.ReadAllLines(KnownMissing).ToList();
        return MissingReferenceAudit.Run().Split('\n').Select(line => line.TrimEnd('\r'))
            .Where(line => line.StartsWith("  ") && !known.Remove(line)).Select(line => "새 누락 참조:" + line);
    }

    /// <summary>참조·컴파일은 정상인데 잘못 동작했던 것. 플레이에서 새 실수를 찾으면 여기에 한 줄씩 더한다.</summary>
    static IEnumerable<string> Mistakes()
    {
        var assistant = GameObject.Find("BlacksmithAssistant");
        if (!assistant || !assistant.transform.Find("Card/Body")) yield return "조수 회피 몸체(Body)가 걷는 Card 아래에 없음(v0.81.0)";

        var fire = new SerializedObject(Object.FindAnyObjectByType<ForgeLogs>(FindObjectsInactive.Include));
        int shapes = fire.FindProperty("stages.stages").arraySize - 1;
        var logs = fire.FindProperty("logs");
        bool filled = shapes > 0;
        for (int i = 0; i < logs.arraySize; i++)
        {
            var log = logs.GetArrayElementAtIndex(i).objectReferenceValue as Transform;
            var wood = log ? log.GetComponentInChildren<SkinnedMeshRenderer>(true) : null;
            filled &= wood && wood.sharedMesh && wood.sharedMesh.blendShapeCount == shapes && wood.sharedMaterial
                      && new[] { "_BurnColor", "_BurnNormal", "_BurnEmber" }.All(map => wood.sharedMaterial.GetTexture(map) is Texture2DArray layers && layers.depth == shapes + 1);
        }
        if (!filled) yield return "화로 장작의 블렌드 셰이프나 단계 텍스처가 단계 수와 맞지 않음(v0.85.0)";
    }
}
