using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEditor.PackageManager.Requests;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using Debug = UnityEngine.Debug;

/// <summary>플레이 사본 전용 메뉴와 창 제목. 원본의 Tools/PlayCopy/play_copy.ps1이 사본에만 설치하고, 경로 확인·복사·삭제도 그 스크립트가 맡는다.
/// 여기서는 시작해도 되는 상태인지 보고, 복사가 끝난 뒤 새로고침하고 열려 있던 씬을 다시 연다.</summary>
public static class PlayCopyMenu
{
    const string MenuPath = "EndlessBlade/원본에서 동기화";
    const string ScenesKey = "PlayCopy.Scenes", ImportingKey = "PlayCopy.Importing";
    const string RequestFile = ".play-copy-request";   // 원본에서 작업을 마치면 play_copy.ps1이 남긴다
    static ListRequest _packages;
    static double _nextCheck;

    [InitializeOnLoadMethod]
    static void Load()
    {
        EditorApplication.updateMainWindowTitle += d =>
            d.title = (File.Exists(".play-copy-incomplete") ? "[플레이용 - 동기화 미완료] " : "[플레이용] ") + d.title;
        EditorApplication.delayCall += EditorApplication.UpdateMainWindowTitle;
        if (SessionState.GetBool(ImportingKey, false)) EditorApplication.update += Finish;
        EditorApplication.update += WatchRequest;
    }

    static void WatchRequest()
    {
        if (EditorApplication.timeSinceStartup < _nextCheck) return;
        _nextCheck = EditorApplication.timeSinceStartup + 1;
        if (CanSync() && File.Exists(RequestFile)) Sync();
    }

    [MenuItem(MenuPath, true)]
    static bool CanSync() => !EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isPlaying
        && !EditorApplication.isCompiling && !EditorApplication.isUpdating && !SessionState.GetBool(ImportingKey, false);

    [MenuItem(MenuPath)]
    public static void Sync()
    {
        if (!CanSync()) return;
        File.Delete(RequestFile);   // 실패해도 되풀이하지 않게 먼저 지운다
        var scenes = Enumerable.Range(0, SceneManager.sceneCount).Select(SceneManager.GetSceneAt).ToArray();
        if (scenes.Any(s => s.isDirty) && !EditorUtility.DisplayDialog("원본에서 동기화", "사본의 씬에 저장하지 않은 변경이 있습니다. 버리고 동기화할까요?", "버리고 동기화", "취소")) return;

        // 열린 씬 파일이 바뀌면 다시 불러올지 묻는 창이 임포트를 막으므로, 빈 씬으로 바꿔 두고 끝나면 다시 연다.
        var paths = scenes.Select(s => s.path).Where(p => p != "").ToArray();
        if (paths.Length > 0) SessionState.SetString(ScenesKey, string.Join("\n", paths));
        StageUtility.GoToMainStage();
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        string packages = Packages(), output;
        bool ok;
        AssetDatabase.DisallowAutoRefresh();
        try
        {
            EditorUtility.DisplayProgressBar("원본에서 동기화", "파일 복사 중", 0.5f);
            ok = Copy(out output);
        }
        catch (System.Exception e) { ok = false; output = e.Message; }
        finally
        {
            EditorUtility.ClearProgressBar();
            AssetDatabase.AllowAutoRefresh();
            EditorApplication.UpdateMainWindowTitle();
        }
        if (!ok)
        {
            Debug.LogError("[PlayCopy] 동기화 실패. 원인을 해결한 뒤 메뉴를 다시 실행하면 이어서 맞춥니다.\n" + output);
            EditorUtility.DisplayDialog("동기화 실패", output, "확인");
            return;
        }

        SessionState.SetBool(ImportingKey, true);
        EditorApplication.update += Finish;
        AssetDatabase.Refresh();
        if (packages != Packages())
        {
            Client.Resolve();
            _packages = Client.List(true);   // 요청은 차례로 처리되므로 이것이 끝나면 Resolve도 끝난 것
        }
    }

    static string Packages() => File.ReadAllText("Packages/manifest.json") + File.ReadAllText("Packages/packages-lock.json");

    static bool Copy(out string output)
    {
        string source = File.ReadAllLines(".play-copy")[0], target = Directory.GetCurrentDirectory();
        string script = Path.Combine(source, "Tools", "PlayCopy", "play_copy.ps1");
        var info = new ProcessStartInfo("powershell.exe", $"-NoProfile -ExecutionPolicy Bypass -File \"{script}\" -Target \"{target}\" -FromEditor")
        {
            UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, StandardOutputEncoding = Encoding.UTF8,
        };
        using (var process = Process.Start(info))
        {
            output = process.StandardOutput.ReadToEnd();
            process.WaitForExit();
            return process.ExitCode == 0;
        }
    }

    static void Finish()
    {
        if (EditorApplication.isCompiling || EditorApplication.isUpdating || (_packages != null && !_packages.IsCompleted)) return;
        EditorApplication.update -= Finish;
        SessionState.EraseBool(ImportingKey);

        var paths = SessionState.GetString(ScenesKey, "").Split('\n').Where(File.Exists).ToArray();
        if (paths.Length == 0) paths = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).Take(1).ToArray();
        for (int i = 0; i < paths.Length; i++) EditorSceneManager.OpenScene(paths[i], i == 0 ? OpenSceneMode.Single : OpenSceneMode.Additive);

        if (EditorUtility.scriptCompilationFailed) Debug.LogError("[PlayCopy] 파일은 반영했지만 컴파일 오류가 있습니다. 원본을 고친 뒤 다시 동기화하세요.");
        else Debug.Log("[PlayCopy] 동기화 완료. Play를 눌러도 됩니다.");
    }
}
