using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace Krotoboom.EditorTools
{
    /// <summary>
    /// One-time and repeatable project configuration for Android builds.
    /// Run headless: unity run . -- -executeMethod Krotoboom.EditorTools.ProjectSetup.ConfigureAndroid
    /// </summary>
    public static class ProjectSetup
    {
        public const string CompanyName = "Krotoboom";
        public const string ProductName = "Кротобум";
        public const string AndroidPackage = "com.krotoboom.game";

        [MenuItem("Krotoboom/Configure Android Settings")]
        public static void ConfigureAndroid()
        {
            PlayerSettings.companyName = CompanyName;
            PlayerSettings.productName = ProductName;
            PlayerSettings.bundleVersion = "0.13.0";

            var android = NamedBuildTarget.Android;
            PlayerSettings.SetApplicationIdentifier(android, AndroidPackage);
            PlayerSettings.SetScriptingBackend(android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
            PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevelAuto;
            PlayerSettings.Android.bundleVersionCode = 17;

            // Landscape game: lock to landscape both ways.
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;

            AssetDatabase.SaveAssets();
            Debug.Log("[Krotoboom] Android settings configured.");
        }
    }
}
