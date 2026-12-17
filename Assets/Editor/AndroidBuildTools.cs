using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace WaterTurn.Editor
{
    public static class AndroidBuildTools
    {
        private const string ProductNameCn = "转潮";
        private const string CompanyNameCn = "lkkkll的工作室";
        private const string PackageId = "com.lkkkll.tideturn";
        private const string IconAssetPath = "Assets/Resources/Art/Fish/WaterTurn logo.png";

        // Run with -batchmode -quit -nographics -buildTarget Android -executeMethod WaterTurn.Editor.AndroidBuildTools.BuildApk
        public static void BuildApk()
        {
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
                throw new BuildFailedException("Start Unity with -buildTarget Android.");

            var scenes = EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path).ToArray();
            for (int i = 0; i < LevelManager.LevelCount; i++)
            {
                string path = $"Assets/Scenes/{LevelManager.SceneName(i)}.unity";
                if (scenes.Count(scene => scene == path) != 1 || !File.Exists(path))
                    throw new BuildFailedException($"Expected exactly one enabled scene for {path}. Check scene GUIDs in Build Settings.");
            }

            var android = NamedBuildTarget.Android;
            PlayerSettings.companyName = CompanyNameCn;
            PlayerSettings.productName = ProductNameCn;
            PlayerSettings.bundleVersion = "1.0.3";
            PlayerSettings.Android.bundleVersionCode = 4;
            PlayerSettings.accelerometerFrequency = 0;
            PlayerSettings.SetApplicationIdentifier(android, PackageId);
            EnsureScriptingDefine(android, "TAPADN_ENABLED");
            PlayerSettings.SetScriptingBackend(android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;

            var iconTex = AssetDatabase.LoadAssetAtPath<Texture2D>(IconAssetPath);
            if (iconTex != null)
            {
                PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { iconTex }, IconKind.Any);
            }

            // Optional release keystore signing via environment variables (keeps secrets out of git)
            var ksPath = Environment.GetEnvironmentVariable("WATERTURN_KEYSTORE_PATH");
            var ksPass = Environment.GetEnvironmentVariable("WATERTURN_KEYSTORE_PASS");
            var keyAlias = Environment.GetEnvironmentVariable("WATERTURN_KEY_ALIAS");
            var keyPass = Environment.GetEnvironmentVariable("WATERTURN_KEY_PASS");
            if (!string.IsNullOrEmpty(ksPath) && File.Exists(ksPath) && !string.IsNullOrEmpty(ksPass))
            {
                PlayerSettings.Android.useCustomKeystore = true;
                PlayerSettings.Android.keystoreName = ksPath;
                PlayerSettings.Android.keystorePass = ksPass;
                PlayerSettings.Android.keyaliasName = string.IsNullOrEmpty(keyAlias) ? "tideturn" : keyAlias;
                PlayerSettings.Android.keyaliasPass = string.IsNullOrEmpty(keyPass) ? ksPass : keyPass;
            }
            else
            {
                PlayerSettings.Android.useCustomKeystore = false;
            }

            EditorUserBuildSettings.buildAppBundle = false;
            EditorUserBuildSettings.exportAsGoogleAndroidProject = false;

            Directory.CreateDirectory("Builds/Android");
            var outputPath = "Builds/Android/TideTurn_TapTap_v1.0.3.apk";
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = scenes,
                target = BuildTarget.Android,
                locationPathName = outputPath,
                options = BuildOptions.None
            });
            if (report.summary.result != BuildResult.Succeeded)
                throw new BuildFailedException($"Android build {report.summary.result} with {report.summary.totalErrors} errors.");
        }

        private static void EnsureScriptingDefine(NamedBuildTarget target, string define)
        {
            PlayerSettings.GetScriptingDefineSymbols(target, out var defines);
            if (defines != null && defines.Contains(define)) return;
            var list = defines != null ? defines.ToList() : new System.Collections.Generic.List<string>();
            list.Add(define);
            PlayerSettings.SetScriptingDefineSymbols(target, list.ToArray());
        }
    }
}
