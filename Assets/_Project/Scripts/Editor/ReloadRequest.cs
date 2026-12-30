using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>Unity MCP 연결이 막혀도 새로고침·스크립트 재로드를 할 수 있게, Library/ReloadRequest 파일이 생기면 에디터가 스스로 실행한다(포커스 불필요).
/// 쓰는 법: Tools/UnityDialog/reload.ps1</summary>
[InitializeOnLoad]
static class ReloadRequest
{
    const string Request = "Library/ReloadRequest";
    static double _nextCheck;

    static ReloadRequest() => EditorApplication.update += Watch;

    static void Watch()
    {
        if (EditorApplication.timeSinceStartup < _nextCheck) return;
        _nextCheck = EditorApplication.timeSinceStartup + 1;
        if (EditorApplication.isCompiling || EditorApplication.isUpdating || !File.Exists(Request)) return;
        if (EditorApplication.isPlayingOrWillChangePlaymode) { EditorApplication.isPlaying = false; return; }   // 끝난 뒤 다시 확인
        File.Delete(Request);
        Debug.Log("[ReloadRequest] 새로고침·재로드");
        AssetDatabase.Refresh();
        EditorUtility.RequestScriptReload();
    }
}
