using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace EggBasket.Main
{
    /// <summary>
    /// Runtime safety net and diagnostics.
    /// - Captures every error from the very start.
    /// - Makes sure an App + UIDocument exists even if the scene did not contain one.
    /// - Draws a small status panel with IMGUI (independent of UI Toolkit) until the home screen is up,
    ///   or whenever errors happened, so a blank screen explains itself.
    /// </summary>
    public static class Boot
    {
        public static readonly List<string> Steps = new List<string>();
        public static readonly List<string> Errors = new List<string>();
        public static bool HomeShown;

        public static void Step(string s)
        {
            Steps.Add(s);
            Debug.Log("[EggBasket] " + s);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Capture()
        {
            Application.logMessageReceived += (message, stack, type) =>
            {
                if (type != LogType.Exception && type != LogType.Error && type != LogType.Assert) return;
                if (Errors.Count >= 8) return;
                var first = string.IsNullOrEmpty(stack) ? "" : stack.Split('\n')[0];
                Errors.Add(message + (first.Length > 0 ? "  @ " + first : ""));
            };
            Step("boot: before scene load");
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void EnsureApp()
        {
            var overlay = new GameObject("EggBasket diagnostics");
            Object.DontDestroyOnLoad(overlay);
            overlay.AddComponent<DiagOverlay>();

            var existing = Object.FindAnyObjectByType<App>();
            if (existing != null)
            {
                var doc = existing.GetComponent<UIDocument>();
                Step("scene has App; panelSettings=" + (doc != null && doc.panelSettings != null ? doc.panelSettings.name : "NONE"));
                if (doc != null && doc.panelSettings == null) doc.panelSettings = MakePanel();
                return;
            }

            Step("scene has NO App: creating one");
            var go = new GameObject("EggBasket (runtime)");
            var uiDoc = go.AddComponent<UIDocument>();
            uiDoc.panelSettings = MakePanel();
            go.AddComponent<App>();
        }

        static PanelSettings MakePanel()
        {
            var panel = ScriptableObject.CreateInstance<PanelSettings>();
            panel.name = "Runtime panel";
            panel.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            panel.referenceResolution = new Vector2Int(412, 915);
            panel.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            panel.match = 0.5f;
            panel.clearColor = true;
            panel.colorClearValue = new Color(0.957f, 0.976f, 0.988f);
            Step("created runtime PanelSettings");
            return panel;
        }
    }

    /// <summary>IMGUI status text: visible even when UI Toolkit draws nothing.</summary>
    public sealed class DiagOverlay : MonoBehaviour
    {
        float _hideAt = -1;
        GUIStyle _style;

        void OnGUI()
        {
            if (Boot.HomeShown && Boot.Errors.Count == 0)
            {
                if (_hideAt < 0) _hideAt = Time.unscaledTime + 15f;
                if (Time.unscaledTime > _hideAt) return;
            }
            if (_style == null)
            {
                _style = new GUIStyle(GUI.skin.label) { fontSize = Mathf.Max(18, Screen.height / 70), wordWrap = true };
                _style.normal.textColor = Color.black;
            }
            var app = FindAnyObjectByType<App>();
            var doc = app != null ? app.GetComponent<UIDocument>() : null;
            var root = doc != null ? doc.rootVisualElement : null;
            var text = "Egg Basket diagnostics\n"
                + "screen " + Screen.width + "x" + Screen.height + "  gfx " + SystemInfo.graphicsDeviceType + "\n"
                + "app " + (app != null) + "  panel " + (doc != null && doc.panelSettings != null ? doc.panelSettings.name : "none")
                + "  root " + (root != null ? root.childCount + " children, " + root.layout.width.ToString("0") + "x" + root.layout.height.ToString("0") : "none") + "\n"
                + "steps: " + string.Join(" > ", Boot.Steps) + "\n"
                + (Boot.Errors.Count > 0 ? "ERRORS:\n" + string.Join("\n", Boot.Errors) : "no errors");
            var w = Screen.width - 40;
            var h = _style.CalcHeight(new GUIContent(text), w);
            GUI.color = new Color(1, 1, 0.85f, 0.95f);
            GUI.DrawTexture(new Rect(10, Screen.height - h - 40, Screen.width - 20, h + 20), Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.Label(new Rect(20, Screen.height - h - 30, w, h), text, _style);
        }
    }
}
