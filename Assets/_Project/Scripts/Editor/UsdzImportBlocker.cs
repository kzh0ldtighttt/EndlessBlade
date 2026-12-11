using System.IO;
using UnityEditor;
using UnityEngine;

// USD/USDZ는 프로젝트에서 쓰지 않음(3D 모델은 FBX/GLB만) → 들어오면 에러 로그 후 휴지통으로
public class UsdzImportBlocker : AssetPostprocessor
{
    static readonly string[] Blocked = { ".usdz", ".usd", ".usda", ".usdc" };

    static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
    {
        foreach (var path in imported)
        {
            if (System.Array.IndexOf(Blocked, Path.GetExtension(path).ToLowerInvariant()) < 0) continue;
            Debug.LogError($"[USDZ 차단] {path} — USD/USDZ는 사용하지 않습니다. FBX 또는 GLB로 다시 받으세요. 휴지통으로 이동함.");
            AssetDatabase.MoveAssetToTrash(path);
        }
    }
}
