using System;
using System.Diagnostics;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using Debug = UnityEngine.Debug;

/// <summary>모바일 브라우저 테스트용 Web 빌드(RefinementScene만). 빌드 설정의 씬 목록·Android 설정은 건드리지 않고,
/// 끝나면 원래 활성 플랫폼으로 되돌린다. 결과 = Builds/WebTest/&lt;빌드 ID&gt;/ + build-id.txt (배포는 Tools/WebDeploy/deploy.mjs).</summary>
public static class WebTestBuild
{
    const string Scene = "Assets/_Project/Scenes/RefinementScene.unity";
    const string OutRoot = "Builds/WebTest";

    [MenuItem("EndlessBlade/Web 테스트 빌드 (재련 씬)")]
    static void BuildFromMenu()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        var dir = Build();
        if (dir != null) Deploy(dir);
    }

    // 메뉴에서 만든 빌드만 배포한다. 진단용 Build() 호출은 공개 중인 버전을 바꾸지 않는다.
    static void Deploy(string dir)
    {
        try
        {
            using var p = Process.Start(new ProcessStartInfo("node",
                $"Tools/WebDeploy/deploy.mjs \"{dir}\" --base-url http://127.0.0.1:8081 --start-server")
            {
                UseShellExecute = false, CreateNoWindow = true, RedirectStandardError = true,
                StandardErrorEncoding = System.Text.Encoding.UTF8
            });
            string errors = p.StandardError.ReadToEnd();
            p.WaitForExit();
            if (p.ExitCode != 0) Debug.LogError($"[WebTestBuild] 배포 실패 {errors}");
            else Debug.Log($"[WebTestBuild] 배포 완료 {dir} http://127.0.0.1:8081/test/");
        }
        catch (Exception e) { Debug.LogError($"[WebTestBuild] 배포 실행 실패 {e.Message}"); }
    }

    /// <summary>에디터를 닫은 상태에서: Unity.exe -batchmode -quit -projectPath . -executeMethod WebTestBuild.BuildFromCommandLine</summary>
    public static void BuildFromCommandLine() => EditorApplication.Exit(Build() != null ? 0 : 1);

    /// <summary>성공하면 출력 폴더, 실패하면 null.</summary>
    public static string Build()
    {
        var id = $"{DateTime.Now:yyyyMMdd-HHmmss}-{GitShortSha()}";
        var dir = Path.Combine(OutRoot, id);
        var prevTarget = EditorUserBuildSettings.activeBuildTarget;
        try
        {
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { Scene },
                locationPathName = dir,
                target = BuildTarget.WebGL,
                targetGroup = BuildTargetGroup.WebGL,
            });
            var s = report.summary;
            if (s.result != BuildResult.Succeeded)
            {
                Debug.LogError($"[WebTestBuild] 실패: {s.result}, 오류 {s.totalErrors}개");
                return null;
            }
            File.WriteAllText(Path.Combine(dir, "build-id.txt"), id); // 성공한 빌드에만 생김. 배포 스크립트가 리비전 경로·표시용으로 읽는다
            Debug.Log($"[WebTestBuild] 완료: {Path.GetFullPath(dir)} ({s.totalSize / 1048576f:F1} MB, {s.totalTime.TotalSeconds:F0}초)");
            return dir;
        }
        finally
        {
            if (EditorUserBuildSettings.activeBuildTarget != prevTarget)
                EditorUserBuildSettings.SwitchActiveBuildTarget(BuildPipeline.GetBuildTargetGroup(prevTarget), prevTarget);
        }
    }

    static string GitShortSha()
    {
        try
        {
            using var p = Process.Start(new ProcessStartInfo("git", "rev-parse --short HEAD")
                { RedirectStandardOutput = true, UseShellExecute = false, CreateNoWindow = true });
            var sha = p.StandardOutput.ReadToEnd().Trim();
            p.WaitForExit();
            return p.ExitCode == 0 && sha.Length > 0 ? sha : "nogit";
        }
        catch { return "nogit"; }
    }
}
