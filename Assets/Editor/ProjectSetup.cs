using System.IO;
using System.Xml;
using UnityEditor;
using UnityEditor.Android;
using UnityEditor.Build;
using UnityEditor.EngineDiagnostics;
using UnityEngine;

namespace Krotoboom.EditorTools
{
    /// <summary>
    /// One-time and repeatable project configuration for Android builds.
    /// Run headless: unity run . -- -buildTarget Android -executeMethod Krotoboom.EditorTools.ProjectSetup.ConfigureAndroid
    /// </summary>
    public static class ProjectSetup
    {
        public const string CompanyName = "Krotoboom";
        public const string ProductName = "Кротобум";
        public const string AndroidPackage = "com.krotoboom.game";
        public const string Version = "1.0.0";
        /// <summary>Has to grow with every build that goes to a store or over an installed one.</summary>
        public const int VersionCode = 21;

        [MenuItem("Krotoboom/Configure Android Settings")]
        public static void ConfigureAndroid()
        {
            Common(NamedBuildTarget.Android);
            var android = NamedBuildTarget.Android;
            PlayerSettings.SetApplicationIdentifier(android, AndroidPackage);
            PlayerSettings.SetScriptingBackend(android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
            PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevelAuto;
            PlayerSettings.Android.bundleVersionCode = VersionCode;
            PlayerSettings.Android.preferredInstallLocation = AndroidPreferredInstallLocation.Auto;

            // Landscape game: lock to landscape both ways.
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;

            // The first second shows the page the game itself opens with, so that the start has no seam.
            PlayerSettings.Android.splashScreenScale = AndroidSplashScreenScale.ScaleToFill;
            var settings = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset")[0]);
            settings.FindProperty("androidSplashScreen").objectReferenceValue = Picture("splash");
            settings.ApplyModifiedPropertiesWithoutUndo();
            SetIcons(android);

            AssetDatabase.SaveAssets();
            Debug.Log("[Krotoboom] Android settings configured.");
        }

        /// <summary>What holds for every device.</summary>
        public static void Common(NamedBuildTarget target)
        {
            PlayerSettings.companyName = CompanyName;
            PlayerSettings.productName = ProductName;
            PlayerSettings.bundleVersion = Version;
            // The pictures are flat inks mixed like on paper: blending and colours as in any paint program.
            PlayerSettings.colorSpace = ColorSpace.Gamma;
            PlayerSettings.SplashScreen.show = false;
            PlayerSettings.SplashScreen.showUnityLogo = false;
            // The game needs no internet and tells nobody anything, neither does the engine.
            EngineDiagnosticsSettings.enabled = false;
            PlayerSettings.stripEngineCode = true;
            PlayerSettings.SetManagedStrippingLevel(target, ManagedStrippingLevel.Medium);
        }

        static Texture2D Picture(string name) => AssetDatabase.LoadAssetAtPath<Texture2D>($"Assets/Icon/{name}.png");

        /// <summary>Layers for launchers that cut out their own shape and tint the picture, one square for the rest.</summary>
        static void SetIcons(NamedBuildTarget android)
        {
            var layers = new[] { Picture("back"), Picture("fore") };
            foreach (var kind in new[] { AndroidPlatformIconKind.Adaptive, AndroidPlatformIconKind.Round, AndroidPlatformIconKind.Legacy })
            {
                var icons = PlayerSettings.GetPlatformIcons(android, kind);
                foreach (var icon in icons)
                    if (icon.maxLayerCount == 1) icon.SetTexture(Picture("full"));
                    else for (int i = 0; i < Mathf.Min(icon.maxLayerCount, layers.Length); i++) icon.SetTexture(layers[i], i);
                PlayerSettings.SetPlatformIcons(android, kind, icons);
                Debug.Log($"[Krotoboom] {icons.Length} icons of kind {kind}, up to {(icons.Length > 0 ? icons[0].maxLayerCount : 0)} layers");
            }
        }
    }

    /// <summary>Two things that the settings of Unity cannot say, written into the Android project before it is built.</summary>
    sealed class AndroidTouches : IPostGenerateGradleAndroidProject
    {
        const string Android = "http://schemas.android.com/apk/res/android", Tools = "http://schemas.android.com/tools";
        public int callbackOrder => 100;

        /// <param name="path">The folder of the module unityLibrary; the module launcher lies next to it.</param>
        public void OnPostGenerateGradleAndroidProject(string path)
        {
            if (!EditorUserBuildSettings.development) NoInternet(Path.Combine(path, "src/main/AndroidManifest.xml"));
            TintedIcon(Path.Combine(path, "../launcher/src/main/res"));
        }

        /// <summary>
        /// The game plays without the internet, so it does not ask for it: Unity puts the permission in whenever some
        /// package could use it. Development builds keep it, the profiler talks over the net.
        /// </summary>
        static void NoInternet(string file)
        {
            var doc = new XmlDocument(); doc.Load(file);
            var root = doc.DocumentElement;
            root.SetAttribute("xmlns:tools", Tools);
            foreach (string name in new[] { "android.permission.INTERNET", "android.permission.ACCESS_NETWORK_STATE" })
            {
                XmlElement e = null;
                foreach (XmlElement old in root.GetElementsByTagName("uses-permission")) if (old.GetAttribute("name", Android) == name) { e = old; break; }
                e ??= (XmlElement)root.AppendChild(doc.CreateElement("uses-permission"));
                e.SetAttribute("name", Android, name); e.SetAttribute("node", Tools, "remove");
            }
            doc.Save(file);
        }

        /// <summary>The third layer of the icon: its bare shape, for launchers that dye all icons in one colour (Android 13 and up).</summary>
        static void TintedIcon(string res)
        {
            string dir = Path.Combine(res, "mipmap-anydpi-v26");
            if (!Directory.Exists(dir)) { Debug.LogWarning("[Krotoboom] no adaptive icon in " + dir); return; }
            foreach (string file in Directory.GetFiles(dir, "app_icon*.xml"))
            {
                string text = File.ReadAllText(file);
                if (!text.Contains("<monochrome")) File.WriteAllText(file, text.Replace("</adaptive-icon>", "    <monochrome android:drawable=\"@mipmap/ic_launcher_monochrome\"/>\n</adaptive-icon>"));
            }
            string big = Path.Combine(res, "mipmap-xxxhdpi"); Directory.CreateDirectory(big);
            File.Copy("Assets/Icon/mono.png", Path.Combine(big, "ic_launcher_monochrome.png"), true);
        }
    }
}
