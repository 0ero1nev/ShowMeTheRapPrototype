using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

[InitializeOnLoad]
public static class ShowMeTheRapProjectSetup
{
    private const string ScenePath = "Assets/Scenes/ShowMeTheRapDemo.unity";
    private const string IconPath = "Assets/Art/show-me-the-rap-icon-pixel.png";

    static ShowMeTheRapProjectSetup()
    {
        EditorApplication.delayCall += EnsureProject;
    }

    private static void EnsureProject()
    {
        EnsureBranding();
        EnsureScene();
    }

    private static void EnsureBranding()
    {
        var icon = AssetDatabase.LoadAssetAtPath<Texture2D>(IconPath);
        if (icon == null) return;
        PlayerSettings.productName = "Show Me The Rap";
        PlayerSettings.companyName = "AFTERBLUE RECORDS";
        PlayerSettings.SetIconsForTargetGroup(BuildTargetGroup.Standalone, new[] { icon });
    }

    [MenuItem("Show Me The Rap/重新创建 Demo 场景")]
    public static void EnsureScene()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        if (!AssetDatabase.IsValidFolder("Assets/Scenes"))
            AssetDatabase.CreateFolder("Assets", "Scenes");

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var cameraObject = new GameObject("Main Camera");
        var camera = cameraObject.AddComponent<Camera>();
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(0.035f, 0.028f, 0.065f);
        cameraObject.AddComponent<AudioListener>();
        cameraObject.tag = "MainCamera";
        cameraObject.transform.position = new Vector3(0, 0, -10);

        var demoObject = new GameObject("Show Me The Rap Demo");
        demoObject.AddComponent<ShowMeTheRapDemo>();

        EditorSceneManager.SaveScene(scene, ScenePath);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        Selection.activeGameObject = demoObject;
        Debug.Log("Show Me The Rap Demo 场景已创建。点击顶部播放按钮即可体验。");
    }
}
