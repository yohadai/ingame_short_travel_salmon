using UnityEditor;
using UnityEngine;

// Registers Assets/Icon/SalmonIcon.png as the default app icon (Windows .exe and macOS .app)
// if the project doesn't have one yet.
[InitializeOnLoad]
public static class SalmonIconSetup
{
    const string IconPath = "Assets/Icon/SalmonIcon.png";

    static SalmonIconSetup() => EditorApplication.delayCall += Apply;

    public static void Apply()
    {
        var icons = PlayerSettings.GetIconsForTargetGroup(BuildTargetGroup.Unknown);
        if (icons.Length > 0 && icons[0] != null) return;
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(IconPath);
        if (tex == null) return;
        PlayerSettings.SetIconsForTargetGroup(BuildTargetGroup.Unknown, new[] { tex });
        AssetDatabase.SaveAssets();
        Debug.Log("Salmon app icon set from " + IconPath);
    }
}
