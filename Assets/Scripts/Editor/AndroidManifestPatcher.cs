#if UNITY_ANDROID
using System.IO;
using System.Text;
using UnityEditor.Android;
using UnityEngine;

namespace EggBasket.EditorTools
{
    /// <summary>
    /// Adds what Android 11+ needs for our JNI features to the generated manifest:
    /// package-visibility &lt;queries&gt; for the TTS engine and the speech recognizer, plus any missing
    /// CAMERA / RECORD_AUDIO / VIBRATE permissions (only those not already present, to avoid duplicates).
    /// </summary>
    public sealed class AndroidManifestPatcher : IPostGenerateGradleAndroidProject
    {
        public int callbackOrder => 100;

        public void OnPostGenerateGradleAndroidProject(string path)
        {
            var manifest = Path.Combine(path, "src", "main", "AndroidManifest.xml");
            if (!File.Exists(manifest))
            {
                Debug.LogWarning("[EggBasket] Manifest not found at " + manifest);
                return;
            }
            var xml = File.ReadAllText(manifest);
            if (xml.Contains("android.speech.RecognitionService")) return;

            const string nl = "\n";
            var additions = new StringBuilder();
            // Kid-safe / offline: make sure no library merges in network or purchase permissions.
            if (!xml.Contains("xmlns:tools="))
                xml = xml.Replace("<manifest ", "<manifest xmlns:tools=\"http://schemas.android.com/tools\" ");
            foreach (var perm in new[] { "android.permission.INTERNET", "android.permission.ACCESS_NETWORK_STATE", "com.android.vending.BILLING" })
            {
                // Drop any plain declaration first so the file has a single element per permission.
                xml = System.Text.RegularExpressions.Regex.Replace(xml,
                    "\\s*<uses-permission[^>]*android:name=\"" + System.Text.RegularExpressions.Regex.Escape(perm) + "\"[^>]*/>", "");
                additions.Append("  <uses-permission android:name=\"").Append(perm).Append("\" tools:node=\"remove\" />").Append(nl);
            }
            foreach (var perm in new[] { "android.permission.CAMERA", "android.permission.RECORD_AUDIO", "android.permission.VIBRATE" })
            {
                if (!xml.Contains("\"" + perm + "\""))
                    additions.Append("  <uses-permission android:name=\"").Append(perm).Append("\" />").Append(nl);
            }
            if (!xml.Contains("android.hardware.camera.front"))
                additions.Append("  <uses-feature android:name=\"android.hardware.camera.front\" android:required=\"false\" />").Append(nl);
            additions.Append("  <queries>").Append(nl)
                .Append("    <intent><action android:name=\"android.intent.action.TTS_SERVICE\" /></intent>").Append(nl)
                .Append("    <intent><action android:name=\"android.speech.RecognitionService\" /></intent>").Append(nl)
                .Append("  </queries>").Append(nl);

            var at = xml.IndexOf("<application", System.StringComparison.Ordinal);
            if (at < 0)
            {
                Debug.LogWarning("[EggBasket] <application> not found in manifest; not patched.");
                return;
            }
            xml = xml.Insert(at, additions.ToString());
            File.WriteAllText(manifest, xml);
            Debug.Log("[EggBasket] Patched " + manifest);
        }
    }
}
#endif
