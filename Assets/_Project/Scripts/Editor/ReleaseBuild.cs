using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>출시용 빌드: 빌드 설정의 씬 목록 그대로(첫 씬 = 타이틀) PC 실행본과 itch.io에 올릴 WebGL ZIP(루트에 index.html)을 만든다.
/// 결과 = Builds/Release/&lt;시각&gt;/PC, WebGL, &lt;제품명&gt;-itch.zip + report.txt. 게시는 하지 않으며, 끝나면 원래 활성 플랫폼으로 되돌린다.</summary>
public static class ReleaseBuild
{
    [MenuItem("EndlessBlade/출시 빌드 (PC + itch.io WebGL)")]
    static void BuildFromMenu()
    {
        if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) Build();
    }

    /// <summary>에디터를 닫은 상태에서: Unity.exe -batchmode -quit -projectPath . -executeMethod ReleaseBuild.BuildFromCommandLine</summary>
    public static void BuildFromCommandLine() => EditorApplication.Exit(Build() != null ? 0 : 1);

    /// <summary>둘 다 성공하면 출력 폴더, 하나라도 실패하면 null.</summary>
    public static string Build()
    {
        var root = Path.Combine("Builds/Release", DateTime.Now.ToString("yyyyMMdd-HHmmss"));
        var web = Path.Combine(root, "WebGL");
        var previous = EditorUserBuildSettings.activeBuildTarget;
        Directory.CreateDirectory(root);
        try
        {
            bool ok = Player(BuildTarget.WebGL, web, root) && Player(BuildTarget.StandaloneWindows64, Path.Combine(root, "PC", PlayerSettings.productName + ".exe"), root);
            if (!ok) return null;
            ZipFile.CreateFromDirectory(web, Path.Combine(root, PlayerSettings.productName.Replace(' ', '-') + "-itch.zip"));
            Debug.Log("[ReleaseBuild] 완료: " + Path.GetFullPath(root));
            return root;
        }
        finally
        {
            if (EditorUserBuildSettings.activeBuildTarget != previous)
                EditorUserBuildSettings.SwitchActiveBuildTarget(BuildPipeline.GetBuildTargetGroup(previous), previous);
        }
    }

    static bool Player(BuildTarget target, string path, string root)
    {
        var s = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = EditorBuildSettings.scenes.Where(x => x.enabled).Select(x => x.path).ToArray(),
            locationPathName = path,
            target = target,
            targetGroup = BuildPipeline.GetBuildTargetGroup(target),
        }).summary;
        var line = $"{target}: {s.result}, 오류 {s.totalErrors}, {s.totalSize / 1048576f:F1} MB, {s.totalTime.TotalSeconds:F0}초";
        File.AppendAllText(Path.Combine(root, "report.txt"), line + "\n");
        if (s.result == BuildResult.Succeeded) { Debug.Log("[ReleaseBuild] " + line); return true; }
        Debug.LogError("[ReleaseBuild] " + line);
        return false;
    }
}
