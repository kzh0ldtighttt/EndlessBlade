using UnityEditor;

/// <summary>유니티 창이 포커스를 잃어도 플레이 중인 게임이 멈추지 않도록 Run In Background를 항상 켠다
/// (분리한 Game 창을 보면서 다른 창에서 작업할 때 안개/문양 연출이 멈춰 보이는 문제 방지).</summary>
[InitializeOnLoad]
public static class RuntimeSettingsSetup
{
    static RuntimeSettingsSetup() { if (!PlayerSettings.runInBackground) PlayerSettings.runInBackground = true; }
}
