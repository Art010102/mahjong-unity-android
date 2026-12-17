using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Mahjong.Ads;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>
/// One-button Google Play release build: menu Mahjong, Build Google
/// Play AAB. Before building it reapplies the release configuration
/// (MahjongSetup), then checks, in order: Android is the active
/// target, version and version code, the highest installed Android
/// SDK is at least API 36 (target SDK is Automatic), AdMob is not
/// silently shipping Google test identifiers, and a custom keystore
/// is configured. Every failed check stops the build with a dialog
/// and a Console error that says what to do. Keys and passwords are
/// never read into code, logged, or stored in the repository; they
/// live only in Player Settings Publishing Settings on this machine.
/// The bundle lands in Builds/GooglePlay with the version in its name.
/// </summary>
public static class MahjongReleaseBuild
{
    private const string OutputFolder = "Builds/GooglePlay";
    private const string TestPublisherId = "3940256099942544";

    [MenuItem("Mahjong/Build Google Play AAB")]
    public static void BuildGooglePlayAab()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Fail("Stop Play mode first, then run the release build again.");
            return;
        }

        if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
        {
            bool switchPlatform = EditorUtility.DisplayDialog(
                "Switch to Android?",
                "The active build target is " +
                EditorUserBuildSettings.activeBuildTarget +
                ". The release build needs Android active so the icon " +
                "slots and Android settings apply.\n\nSwitch now? " +
                "After Unity finishes reimporting, run " +
                "Mahjong, Build Google Play AAB again.",
                "Switch to Android", "Cancel");
            if (switchPlatform)
            {
                EditorUserBuildSettings.SwitchActiveBuildTarget(
                    BuildTargetGroup.Android, BuildTarget.Android);
            }
            return;
        }

        // Reapply URP, scene, release player settings, icon and
        // splash art, and sync the AdMob App ID into the manifest.
        MahjongSetup.SetupFromMenu();
        AssetDatabase.SaveAssets();

        if (!CheckReleaseIdentity()) return;

        int highestSdk = HighestInstalledSdkLevel();
        if (highestSdk < MahjongSetup.MinTargetApiLevel)
        {
            string found = highestSdk > 0
                ? "The highest Android SDK platform found on this " +
                  "machine is API " + highestSdk + "."
                : "No Android SDK platform was found on this machine.";
            Fail(found + "\n\nGoogle Play requires target API " +
                 MahjongSetup.MinTargetApiLevel + " or higher, and this " +
                 "project targets the highest installed SDK " +
                 "automatically, so the build stops here.\n\nInstall " +
                 "API " + MahjongSetup.MinTargetApiLevel + " or higher: " +
                 "Unity Hub, Installs, the gear on this editor, Add " +
                 "modules, Android Build Support with Android SDK and " +
                 "NDK Tools. Or point Edit, Preferences, External " +
                 "Tools, Android SDK at an SDK that contains " +
                 "platforms/android-" + MahjongSetup.MinTargetApiLevel +
                 ". Then run the build again.");
            return;
        }

        if (!CheckAdsIdentifiers()) return;
        if (!CheckKeystore()) return;

        string[] scenes = EnabledScenePaths();
        if (scenes.Length == 0)
        {
            Fail("No enabled scene in Build Settings. Run Mahjong, " +
                 "Setup Project first, then build again.");
            return;
        }

        bool useTestAds = AdsConfig.UseTestAds;
        string fileName = "Mahjong-Garten-der-Steine-" +
                          MahjongSetup.ReleaseVersion + "-code" +
                          MahjongSetup.ReleaseVersionCode + ".aab";
        string outputPath = OutputFolder + "/" + fileName;
        string summary =
            "Product: " + PlayerSettings.productName + "\n" +
            "Bundle ID: " + MahjongSetup.ReleaseBundleId + "\n" +
            "Version: " + PlayerSettings.bundleVersion +
            " (code " + PlayerSettings.Android.bundleVersionCode + ")\n" +
            "Target SDK: automatic, highest installed is API " +
            highestSdk + "\n" +
            "Ads: " + (useTestAds
                ? "GOOGLE TEST identifiers, no revenue"
                : "real AdMob identifiers") + "\n" +
            "Keystore alias: " + PlayerSettings.Android.keyaliasName +
            "\nOutput: " + outputPath +
            (File.Exists(outputPath)
                ? "\n\nThe output file already exists and will be " +
                  "overwritten."
                : "");
        if (!EditorUtility.DisplayDialog("Build Google Play AAB?",
                summary, "Build AAB", "Cancel"))
        {
            Debug.Log("Mahjong: release build cancelled at the summary.");
            return;
        }

        Directory.CreateDirectory(OutputFolder);
        EditorUserBuildSettings.buildAppBundle = true;
        EditorUserBuildSettings.development = false;

        var options = new BuildPlayerOptions
        {
            scenes = scenes,
            locationPathName = outputPath,
            target = BuildTarget.Android,
            targetGroup = BuildTargetGroup.Android,
            options = BuildOptions.None
        };

        Debug.Log("Mahjong: building Google Play AAB " +
                  MahjongSetup.ReleaseVersion + " code " +
                  MahjongSetup.ReleaseVersionCode + " to " + outputPath);
        BuildReport report = BuildPipeline.BuildPlayer(options);
        BuildSummary result = report.summary;

        if (result.result == BuildResult.Succeeded)
        {
            string message = "AAB built successfully.\n\n" +
                             Path.GetFullPath(outputPath) + "\nSize: " +
                             (result.totalSize / (1024f * 1024f))
                                 .ToString("0.0") + " MB\nVersion " +
                             MahjongSetup.ReleaseVersion + ", code " +
                             MahjongSetup.ReleaseVersionCode + ", target " +
                             "API " + highestSdk + "." +
                             (useTestAds
                                 ? "\n\nReminder: this bundle carries " +
                                   "Google TEST ad identifiers and earns " +
                                   "nothing. Replace them in AdsConfig.cs " +
                                   "before a public release."
                                 : "");
            Debug.Log("Mahjong: " + message);
            int choice = EditorUtility.DisplayDialogComplex(
                "Google Play AAB ready", message,
                "Reveal in folder", "Close", "");
            if (choice == 0)
                EditorUtility.RevealInFinder(Path.GetFullPath(outputPath));
        }
        else
        {
            Fail("The AAB build " + result.result + " with " +
                 result.totalErrors + " error(s). The Console above " +
                 "shows the first failing step; fix it and run " +
                 "Mahjong, Build Google Play AAB again. No bundle was " +
                 "produced at " + outputPath + ".");
        }
    }

    private static bool CheckReleaseIdentity()
    {
        string bundleId = PlayerSettings.GetApplicationIdentifier(
            NamedBuildTarget.Android);
        var problems = new List<string>();
        if (PlayerSettings.bundleVersion != MahjongSetup.ReleaseVersion)
            problems.Add("version is " + PlayerSettings.bundleVersion +
                         ", expected " + MahjongSetup.ReleaseVersion);
        if (PlayerSettings.Android.bundleVersionCode !=
            MahjongSetup.ReleaseVersionCode)
            problems.Add("version code is " +
                         PlayerSettings.Android.bundleVersionCode +
                         ", expected " + MahjongSetup.ReleaseVersionCode);
        if (bundleId != MahjongSetup.ReleaseBundleId)
            problems.Add("bundle ID is " + bundleId + ", expected " +
                         MahjongSetup.ReleaseBundleId);
        if (PlayerSettings.productName != MahjongSetup.ReleaseProductName)
            problems.Add("product name is " + PlayerSettings.productName +
                         ", expected " + MahjongSetup.ReleaseProductName);
        if (PlayerSettings.Android.targetSdkVersion !=
            AndroidSdkVersions.AndroidApiLevelAuto)
            problems.Add("target SDK is not set to Automatic highest");
        if (PlayerSettings.Android.minSdkVersion !=
            AndroidSdkVersions.AndroidApiLevel26)
            problems.Add("minimum SDK is not API 26");
        if (PlayerSettings.Android.targetArchitectures !=
            AndroidArchitecture.ARM64)
            problems.Add("target architecture is not ARM64 only");

        if (problems.Count == 0) return true;
        Fail("Release configuration check failed:\n\n" +
             string.Join("\n", problems.ToArray()) +
             "\n\nMahjongSetup.ConfigureAndroid sets these values on " +
             "project open; if they still differ, something else is " +
             "overwriting Player Settings. Fix that first, the build " +
             "stops here so a wrong bundle never reaches Google Play.");
        return false;
    }

    private static bool CheckAdsIdentifiers()
    {
        bool testIds = AdsConfig.AndroidAppId.Contains(TestPublisherId) ||
                       AdsConfig.BannerAdUnitId.Contains(TestPublisherId) ||
                       AdsConfig.UseTestAds;
        if (testIds)
        {
            string warning =
                "WARNING: AdMob is configured with Google TEST " +
                "identifiers (AdsConfig.UseTestAds is " +
                AdsConfig.UseTestAds + ").\n\n" +
                "App ID: " + AdsConfig.AndroidAppId + "\n" +
                "Banner unit: " + AdsConfig.BannerAdUnitId + "\n\n" +
                "A bundle built like this shows test ads and earns no " +
                "money. For a public release, put the real App ID and " +
                "banner unit from your AdMob account into " +
                "Assets/_Project/Scripts/Ads/AdsConfig.cs and set " +
                "UseTestAds to false.\n\nContinue building with TEST " +
                "ads anyway?";
            Debug.LogWarning("Mahjong: " + warning);
            bool proceed = EditorUtility.DisplayDialog(
                "TEST ADS in this build", warning,
                "Continue with TEST ads", "Cancel build");
            if (!proceed)
            {
                Debug.Log("Mahjong: release build cancelled because " +
                          "AdMob test identifiers are configured.");
                return false;
            }
            return true;
        }

        if (!AdsConfig.AndroidAppId.StartsWith("ca-app-pub-") ||
            !AdsConfig.BannerAdUnitId.StartsWith("ca-app-pub-"))
        {
            Fail("AdMob identifiers in AdsConfig.cs do not look like " +
                 "real ca-app-pub identifiers:\n\nApp ID: " +
                 AdsConfig.AndroidAppId + "\nBanner unit: " +
                 AdsConfig.BannerAdUnitId + "\n\nFix AdsConfig.cs " +
                 "before building, the build stops here.");
            return false;
        }
        return true;
    }

    private static bool CheckKeystore()
    {
        string keystorePath = PlayerSettings.Android.keystoreName;
        string alias = PlayerSettings.Android.keyaliasName;
        bool keystoreFileExists = !string.IsNullOrEmpty(keystorePath) &&
            (File.Exists(keystorePath) ||
             File.Exists(Path.Combine(
                 Directory.GetCurrentDirectory(), keystorePath)));

        if (!PlayerSettings.Android.useCustomKeystore ||
            !keystoreFileExists || string.IsNullOrEmpty(alias))
        {
            Fail("No custom release keystore is configured, so the " +
                 "bundle would be signed with the debug key and Google " +
                 "Play would refuse it.\n\nCreate one once:\n" +
                 "1. Edit, Project Settings, Player, Android tab, " +
                 "Publishing Settings.\n" +
                 "2. Keystore Manager, Create New, Dedicated " +
                 "Keystore.\n" +
                 "3. Save the keystore file OUTSIDE this repository " +
                 "(for example in your Documents folder) and back it " +
                 "up. Losing it means losing the ability to update " +
                 "the app.\n" +
                 "4. Create a key alias, then select the keystore and " +
                 "alias in Publishing Settings and enter both " +
                 "passwords there.\n\n" +
                 "Passwords belong only in that window on this " +
                 "machine, never in code or in the repository. Then " +
                 "run the build again.");
            return false;
        }

        // Passwords are checked for presence only, never logged.
        if (string.IsNullOrEmpty(PlayerSettings.Android.keystorePass) ||
            string.IsNullOrEmpty(PlayerSettings.Android.keyaliasPass))
        {
            string warning =
                "A keystore and alias are configured (" + alias + "), " +
                "but a signing password field is empty in Publishing " +
                "Settings. Unity will most likely fail the build or " +
                "ask for the password.\n\nEnter both passwords in " +
                "Edit, Project Settings, Player, Android, Publishing " +
                "Settings, or continue and let Unity try.";
            Debug.LogWarning("Mahjong: " + warning);
            return EditorUtility.DisplayDialog(
                "Signing password empty", warning,
                "Continue anyway", "Cancel build");
        }
        return true;
    }

    /// <summary>
    /// Highest android-XX platform folder in the SDK Unity will use:
    /// the custom SDK path from External Tools when set, otherwise
    /// the SDK installed with Unity, with ANDROID_SDK_ROOT and
    /// ANDROID_HOME as fallbacks. Returns 0 when nothing is found.
    /// </summary>
    private static int HighestInstalledSdkLevel()
    {
        var roots = new List<string>();
        string customRoot = CustomSdkRootPath();
        if (!string.IsNullOrEmpty(customRoot)) roots.Add(customRoot);
        if (roots.Count == 0)
        {
            roots.Add(Path.Combine(EditorApplication.applicationContentsPath,
                "PlaybackEngines", "AndroidPlayer", "SDK"));
            string editorFolder = Path.GetDirectoryName(
                EditorApplication.applicationPath);
            if (!string.IsNullOrEmpty(editorFolder))
            {
                roots.Add(Path.Combine(editorFolder, "Data",
                    "PlaybackEngines", "AndroidPlayer", "SDK"));
            }
            string envRoot = Environment.GetEnvironmentVariable(
                "ANDROID_SDK_ROOT");
            if (!string.IsNullOrEmpty(envRoot)) roots.Add(envRoot);
            envRoot = Environment.GetEnvironmentVariable("ANDROID_HOME");
            if (!string.IsNullOrEmpty(envRoot)) roots.Add(envRoot);
        }

        int highest = 0;
        foreach (string root in roots)
        {
            string platforms = Path.Combine(root, "platforms");
            if (!Directory.Exists(platforms)) continue;
            foreach (string folder in Directory.GetDirectories(platforms))
            {
                string name = Path.GetFileName(folder);
                if (!name.StartsWith("android-")) continue;
                string levelText = name.Substring("android-".Length);
                int dot = levelText.IndexOf('.');
                if (dot >= 0) levelText = levelText.Substring(0, dot);
                int level;
                if (int.TryParse(levelText, out level) && level > highest)
                    highest = level;
            }
        }
        return highest;
    }

    private static string CustomSdkRootPath()
    {
        // AndroidExternalToolsSettings lives in the Android editor
        // extension assembly; reflection avoids a compile dependency
        // on Android being the active target.
        Type type = MahjongSetup.FindTypeByName(
            "UnityEditor.Android.AndroidExternalToolsSettings");
        if (type == null) return null;
        PropertyInfo property = type.GetProperty("sdkRootPath",
            BindingFlags.Public | BindingFlags.Static);
        if (property == null) return null;
        try
        {
            return property.GetValue(null, null) as string;
        }
        catch (Exception)
        {
            return null;
        }
    }

    private static string[] EnabledScenePaths()
    {
        var scenes = new List<string>();
        foreach (EditorBuildSettingsScene scene in EditorBuildSettings.scenes)
        {
            if (scene.enabled) scenes.Add(scene.path);
        }
        return scenes.ToArray();
    }

    private static void Fail(string message)
    {
        Debug.LogError("Mahjong release build stopped: " + message);
        EditorUtility.DisplayDialog("Release build stopped", message, "OK");
    }
}
