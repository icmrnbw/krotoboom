using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Krotoboom.EditorTools
{
    /// <summary>
    /// Headless builds.
    /// unity run . -- -nographics -buildTarget Android -executeMethod Krotoboom.EditorTools.BuildScript.BuildAndroidApk
    /// BuildAndroidBundle makes the .aab for Google Play, BuildAndroidBoth one after the other, BuildLinux a player that
    /// is put together like the phone's (IL2CPP, stripped) to try out on a computer. Started with -force-vulkan it also draws
    /// the way phones do.
    /// Signing comes from env vars KROTO_KEYSTORE, KROTO_KEYSTORE_PASS, KROTO_KEY_ALIAS, KROTO_KEY_PASS.
    /// Without them the APK is signed with the debug key. Output path: KROTO_OUTPUT (default Builds/Android/Krotoboom.apk).
    /// </summary>
    public static class BuildScript
    {
        public static void BuildAndroidApk() => Android(false);
        public static void BuildAndroidBundle() => Android(true);
        public static void BuildAndroidBoth() { Android(false); Android(true); }

        public static void BuildLinux()
        {
            var linux = NamedBuildTarget.Standalone;
            ProjectSetup.Common(linux);
            PlayerSettings.SetScriptingBackend(linux, ScriptingImplementation.IL2CPP);
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneLinux64, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneLinux64, new[] { UnityEngine.Rendering.GraphicsDeviceType.OpenGLCore, UnityEngine.Rendering.GraphicsDeviceType.Vulkan });
            string output = Environment.GetEnvironmentVariable("KROTO_OUTPUT");
            if (string.IsNullOrEmpty(output)) output = "Builds/Linux/Krotoboom.x86_64";
            Build(output, BuildTarget.StandaloneLinux64, false);
        }

        static void Android(bool bundle)
        {
            ProjectSetup.ConfigureAndroid();

            string keystore = Environment.GetEnvironmentVariable("KROTO_KEYSTORE");
            bool signed = !string.IsNullOrEmpty(keystore) && File.Exists(keystore);
            PlayerSettings.Android.useCustomKeystore = signed;
            if (signed)
            {
                PlayerSettings.Android.keystoreName = keystore;
                PlayerSettings.Android.keystorePass = Environment.GetEnvironmentVariable("KROTO_KEYSTORE_PASS");
                PlayerSettings.Android.keyaliasName = Environment.GetEnvironmentVariable("KROTO_KEY_ALIAS");
                PlayerSettings.Android.keyaliasPass = Environment.GetEnvironmentVariable("KROTO_KEY_PASS");
            }

            EditorUserBuildSettings.buildAppBundle = bundle;

            string output = Environment.GetEnvironmentVariable("KROTO_OUTPUT");
            if (string.IsNullOrEmpty(output)) output = "Builds/Android/Krotoboom.apk";
            Build(Path.ChangeExtension(output, bundle ? ".aab" : ".apk"), BuildTarget.Android, signed);
        }

        static void Build(string output, BuildTarget target, bool signed)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(output));
            var options = new BuildPlayerOptions
            {
                scenes = Array.ConvertAll(EditorBuildSettings.scenes, s => s.path),
                locationPathName = output,
                target = target,
                options = BuildOptions.None,
            };
            if (options.scenes.Length == 0) options.scenes = new[] { "Assets/Scenes/SampleScene.unity" };

            BuildReport report = BuildPipeline.BuildPlayer(options);

            // Don't leave secrets in ProjectSettings.asset.
            PlayerSettings.Android.useCustomKeystore = false;
            PlayerSettings.Android.keystoreName = "";
            PlayerSettings.Android.keyaliasName = "";
            AssetDatabase.SaveAssets();

            Debug.Log($"[Krotoboom] Build {report.summary.result}, signed={signed}, size={report.summary.totalSize} bytes, errors={report.summary.totalErrors} -> {output}");
            if (report.summary.result != BuildResult.Succeeded)
                EditorApplication.Exit(1);
        }
    }
}
