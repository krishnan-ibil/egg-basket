using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace EggBasket.EditorTools
{
    /// <summary>
    /// Creates the one scene the app needs (camera + UIDocument + App) and its PanelSettings the first time the
    /// project is opened, so nothing scene-related has to be hand-written. Re-run from the "Egg Basket" menu.
    /// </summary>
    [InitializeOnLoad]
    public static class ProjectBootstrap
    {
        public const string ScenePath = "Assets/Scenes/Main.unity";
        const string PanelPath = "Assets/UI/PanelSettings.asset";
        const string ThemePath = "Assets/UI/DefaultRuntimeTheme.tss";

        static ProjectBootstrap()
        {
            EditorApplication.delayCall += () =>
            {
                if (!File.Exists(ScenePath)) Ensure();
                else EnsureBuildSettings();
            };
        }

        [MenuItem("Egg Basket/Rebuild main scene")]
        public static void Rebuild()
        {
            if (File.Exists(ScenePath)) AssetDatabase.DeleteAsset(ScenePath);
            Ensure();
        }

        public static void Ensure()
        {
            Directory.CreateDirectory("Assets/Scenes");
            Directory.CreateDirectory("Assets/UI");
            var panel = EnsurePanelSettings();

            if (!File.Exists(ScenePath))
            {
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                var camGo = new GameObject("Main Camera");
                camGo.tag = "MainCamera";
                var cam = camGo.AddComponent<Camera>();
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.957f, 0.976f, 0.988f);
                cam.orthographic = true;
                camGo.AddComponent<AudioListener>();

                var appGo = new GameObject("EggBasket");
                var doc = appGo.AddComponent<UIDocument>();
                doc.panelSettings = panel;
                appGo.AddComponent<EggBasket.Main.App>();

                EditorSceneManager.SaveScene(scene, ScenePath);
                Debug.Log("[EggBasket] Created " + ScenePath);
            }
            EnsureBuildSettings();
        }

        static PanelSettings EnsurePanelSettings()
        {
            var panel = AssetDatabase.LoadAssetAtPath<PanelSettings>(PanelPath);
            if (panel != null) return panel;
            AssetDatabase.ImportAsset(ThemePath);
            panel = ScriptableObject.CreateInstance<PanelSettings>();
            panel.themeStyleSheet = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(ThemePath);
            // Sizes in the code are phone "dp": scale with the screen like a 412×915 phone.
            panel.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            panel.referenceResolution = new Vector2Int(412, 915);
            panel.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            panel.match = 0.5f;
            panel.clearColor = true;
            panel.colorClearValue = new Color(0.957f, 0.976f, 0.988f);
            AssetDatabase.CreateAsset(panel, PanelPath);
            AssetDatabase.SaveAssets();
            return panel;
        }

        static void EnsureBuildSettings()
        {
            if (!File.Exists(ScenePath)) return;
            var scenes = EditorBuildSettings.scenes.ToList();
            if (scenes.Any(s => s.path == ScenePath && s.enabled)) return;
            scenes.RemoveAll(s => s.path == ScenePath);
            scenes.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
