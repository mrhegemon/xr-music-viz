using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using XrMusicViz.App;

namespace XrMusicViz.EditorTools
{
    /// <summary>
    /// One-time project setup: player settings for Android (Quest and phones) and iOS, the Main scene,
    /// the materials the app expects, and the scene list in Build Settings. Safe to run again.
    /// Menu: XR Music Viz > Apply Project Setup.
    /// </summary>
    public static class ProjectSetup
    {
        const string BundleId = "com.mrhegemon.xrmusicviz";
        const string MaterialsFolder = "Assets/XrMusicViz/Materials";
        const string ScenePath = "Assets/Scenes/Main.unity";
        const string MicrophoneReason =
            "XR Music Viz analyses microphone audio on the device to draw visuals. Audio is not recorded or uploaded.";

        [MenuItem("XR Music Viz/Apply Project Setup")]
        public static void ApplyFromMenu()
        {
            Apply();
        }

        /// <summary>
        /// Command-line entry point:
        /// Unity -batchmode -nographics -projectPath . -executeMethod XrMusicViz.EditorTools.ProjectSetup.ApplyFromBatch -quit
        /// </summary>
        public static void ApplyFromBatch()
        {
            Apply();
        }

        public static void Apply()
        {
            EnsureFolder("Assets", "Scenes");
            EnsureFolder("Assets/XrMusicViz", "Materials");

            ConfigurePlayerSettings();

            Material bar = EnsureMaterial("Bar", "Unlit/Color");
            Material textured = EnsureMaterial("TexturedUnlit", "Unlit/Texture");
            Material dome = EnsureMaterial("BackgroundDome", "Unlit/Texture");

            EnsureScene(bar, textured, dome);
            AssetDatabase.SaveAssets();
            Debug.Log("XR Music Viz: project setup applied.");
        }

        static void ConfigurePlayerSettings()
        {
            PlayerSettings.companyName = "mrhegemon";
            PlayerSettings.productName = "XR Music Viz";
            PlayerSettings.colorSpace = ColorSpace.Linear;

            PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.Android, BundleId);
            PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.iOS, BundleId);
            PlayerSettings.SetScriptingBackend(BuildTargetGroup.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.SetScriptingBackend(BuildTargetGroup.iOS, ScriptingImplementation.IL2CPP);

            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel29;
            PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevel32;

            PlayerSettings.iOS.targetOSVersionString = "15.0";
            PlayerSettings.iOS.microphoneUsageDescription = MicrophoneReason;
        }

        static Material EnsureMaterial(string name, string shaderName)
        {
            string path = $"{MaterialsFolder}/{name}.mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                Shader shader = Shader.Find(shaderName);
                if (shader == null)
                {
                    throw new FileNotFoundException($"XR Music Viz: shader '{shaderName}' not found in this Unity install.");
                }
                material = new Material(shader) { name = name };
                AssetDatabase.CreateAsset(material, path);
            }
            return material;
        }

        static void EnsureScene(Material bar, Material textured, Material dome)
        {
            Scene scene = File.Exists(ScenePath)
                ? EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single)
                : EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            Camera cam = Camera.main;
            if (cam != null)
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.02f, 0.02f, 0.04f);
                cam.nearClipPlane = 0.1f;
            }

            MusicVizApp app = Object.FindFirstObjectByType<MusicVizApp>();
            if (app == null)
            {
                app = new GameObject("XR Music Viz").AddComponent<MusicVizApp>();
            }

            var so = new SerializedObject(app);
            so.FindProperty("barMaterial").objectReferenceValue = bar;
            so.FindProperty("texturedMaterial").objectReferenceValue = textured;
            so.FindProperty("backgroundMaterial").objectReferenceValue = dome;
            so.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        }

        static void EnsureFolder(string parent, string name)
        {
            if (!AssetDatabase.IsValidFolder($"{parent}/{name}"))
            {
                AssetDatabase.CreateFolder(parent, name);
            }
        }
    }
}
