using UnityEditor;
using UnityEditor.PackageManager;

public static class InstallGltfast
{
    [MenuItem("EndlessBlade/Install glTFast")]
    public static void Run() { Client.Add("com.unity.cloud.gltfast"); }
}
