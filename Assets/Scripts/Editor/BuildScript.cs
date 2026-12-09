using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace EggBasket.EditorTools
{
    /// <summary>
    /// Command-line Android build:
    /// Unity.exe -batchmode -projectPath D:\ebu -executeMethod EggBasket.EditorTools.BuildScript.BuildAndroid -quit -logFile D:\ebu\build.log
    /// Output: D:\ebu\Builds\EggBasket-unity.apk
    /// </summary>
    public static class BuildScript
    {
        const string ApkPath = "Builds/EggBasket-unity.apk";

        [MenuItem("Egg Basket/Build Android APK")]
        public static void BuildAndroid()
        {
            ProjectBootstrap.Ensure();
            ConfigurePlayer();
            Directory.CreateDirectory("Builds");

            EditorUserBuildSettings.buildAppBundle = false;
            var options = new BuildPlayerOptions
            {
                scenes = new[] { ProjectBootstrap.ScenePath },
                locationPathName = ApkPath,
                target = BuildTarget.Android,
                targetGroup = BuildTargetGroup.Android,
                options = BuildOptions.None,
            };
            var report = BuildPipeline.BuildPlayer(options);
            var summary = report.summary;
            Debug.Log($"[EggBasket] Build {summary.result}: {summary.outputPath} ({summary.totalSize / (1024 * 1024)} MB, {summary.totalErrors} errors, {summary.totalTime})");
            if (Application.isBatchMode) EditorApplication.Exit(summary.result == BuildResult.Succeeded ? 0 : 1);
        }

        static void ConfigurePlayer()
        {
            var android = NamedBuildTarget.Android;
            PlayerSettings.companyName = "EggBasket";
            PlayerSettings.productName = "Egg Basket";
            PlayerSettings.bundleVersion = "1.0.0";
            PlayerSettings.Android.bundleVersionCode = Math.Max(1, PlayerSettings.Android.bundleVersionCode);
            PlayerSettings.SetApplicationIdentifier(android, "com.eggbasket.unity");
            PlayerSettings.SetScriptingBackend(android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64; // mediapipe_android.aar ships arm64-v8a only
            PlayerSettings.Android.minSdkVersion = (AndroidSdkVersions)26; // Android 8.0 (VibrationEffect, modern TTS)
            PlayerSettings.Android.forceInternetPermission = false;
            PlayerSettings.Android.preferredInstallLocation = AndroidPreferredInstallLocation.Auto;
            // Portrait and landscape both work (phone on a stand / cast to a TV).
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToPortrait = true;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.runInBackground = false;
            PlayerSettings.SplashScreen.showUnityLogo = false;
            // Fixed TEST signing key (Signing/eggbasket-test.keystore) so every build installs over the previous one.
            // For sideload testing only: use a private key before any store release.
            var keystore = Path.GetFullPath("Signing/eggbasket-test.keystore");
            if (File.Exists(keystore))
            {
                PlayerSettings.Android.useCustomKeystore = true;
                PlayerSettings.Android.keystoreName = keystore;
                PlayerSettings.Android.keystorePass = "eggbasket-test";
                PlayerSettings.Android.keyaliasName = "eggbasket";
                PlayerSettings.Android.keyaliasPass = "eggbasket-test";
            }
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { UnityEngine.Rendering.GraphicsDeviceType.OpenGLES3, UnityEngine.Rendering.GraphicsDeviceType.Vulkan });
        }
    }
}
