using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using Mahjong.Ads;
using Mahjong.PlayGames;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

/// <summary>
/// First-open setup for Unity 7000.0.0b1, following the proven pattern
/// from the Bor project: the Built-In Render Pipeline is disabled in
/// Unity 7, so URP assets are created in code and assigned; Android
/// player settings are applied; Assets/Scenes/Main.unity is created
/// and put into Build Settings. Everything is idempotent. The game
/// itself boots from code (GameApp), so Play works even before this
/// finishes, but builds need the scene and the pipeline.
/// </summary>
[InitializeOnLoad]
public static class MahjongSetup
{
    private const string SettingsFolder = "Assets/_Project/Settings";
    private const string RendererPath = SettingsFolder + "/MahjongRenderer.asset";
    private const string PipelinePath = SettingsFolder + "/MahjongRenderPipeline.asset";
    private const string ScenePath = "Assets/_Project/Scenes/Main.unity";
    private const string ArtB64Folder = "Assets/_Project/Resources/ArtB64";
    private const string GeneratedArtFolder = "Assets/_Project/Generated/ReleaseArt";

    /// <summary>Release identity. The build menu verifies these values.</summary>
    public const string ReleaseVersion = "1.5.2";
    public const int ReleaseVersionCode = 17;
    public const string ReleaseBundleId = "com.artemiev.mahjongsadplitok";
    public const string ReleaseProductName = "Mahjong: Garten der Steine";
    public const string ReleaseCompanyName = "Artemiev";
    /// <summary>Google Play requires target API 36 or higher for updates.</summary>
    public const int MinTargetApiLevel = 36;

    static MahjongSetup()
    {
        EditorApplication.delayCall += () =>
        {
            if (!EditorApplication.isPlayingOrWillChangePlaymode)
                EnsureSetup(openSceneIfUntitled: true);
        };
    }

    [MenuItem("Mahjong/Setup Project (URP + Android + Scene)")]
    public static void SetupFromMenu()
    {
        EnsureSetup(openSceneIfUntitled: false);
        Debug.Log("Mahjong: setup complete. Press Play, or build Android " +
                  "via File, Build Settings, Android, Build.");
    }

    [MenuItem("Mahjong/Build Main Scene")]
    public static void BuildMainScene()
    {
        EnsureUrp();
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var cameraGo = new GameObject("Main Camera");
        cameraGo.tag = "MainCamera";
        Camera camera = cameraGo.AddComponent<Camera>();
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(0.04f, 0.09f, 0.11f);
        cameraGo.AddComponent<AudioListener>();
        EditorSceneManager.SaveScene(scene, ScenePath);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        Debug.Log("Mahjong: Main scene built at " + ScenePath);
    }

    [MenuItem("Mahjong/Configure Android")]
    public static void ConfigureAndroid()
    {
        PlayerSettings.companyName = ReleaseCompanyName;
        PlayerSettings.productName = ReleaseProductName;
        PlayerSettings.bundleVersion = ReleaseVersion;
        PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android,
            ReleaseBundleId);
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
        PlayerSettings.allowedAutorotateToPortrait = true;
        PlayerSettings.allowedAutorotateToPortraitUpsideDown = true;
        PlayerSettings.allowedAutorotateToLandscapeLeft = true;
        PlayerSettings.allowedAutorotateToLandscapeRight = true;
        // API 26 is the minimum Unity supports now; ARM64 needs IL2CPP.
        // Target SDK stays on Automatic, the highest installed, so the
        // build always supports the newest Android in the editor. The
        // release build menu refuses to build when the highest
        // installed SDK is below API 36, the Google Play minimum.
        PlayerSettings.Android.bundleVersionCode = ReleaseVersionCode;
        PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
        PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevelAuto;
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
        PlayerSettings.Android.appCategory = "game";
        // Internet is required by the AdMob banner and UMP consent.
        // The ads library manifest declares it too; forcing it here
        // keeps the permission even if the library ever changes.
        PlayerSettings.Android.forceInternetPermission = true;
        PlayerSettings.Android.forceSDCardPermission = false;
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android,
            ScriptingImplementation.IL2CPP);
        // Medium stripping: the game uses no reflection into managed
        // code, so this is safe size reduction for the release.
        PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.Android,
            ManagedStrippingLevel.Medium);
        PlayerSettings.stripEngineCode = true;
        PlayerSettings.SetIl2CppCodeGeneration(NamedBuildTarget.Android,
            Il2CppCodeGeneration.OptimizeSize);
        // Google Play takes an Android App Bundle, not an APK.
        EditorUserBuildSettings.buildAppBundle = true;
        EnsureReleaseArt();
        Debug.Log("Mahjong: Android release settings applied (version " +
                  ReleaseVersion + ", code " + ReleaseVersionCode +
                  ", IL2CPP, ARM64, min API 26, target SDK automatic " +
                  "highest, AAB).");
    }

    /// <summary>
    /// Decodes the app icon and splash art from base64 text (the
    /// repository travels as text, binary PNG files do not survive
    /// the push) into Assets/_Project/Generated/ReleaseArt and
    /// assigns them: legacy, round and adaptive Android icon slots
    /// at every density Unity asks for, the default icon, and the
    /// splash screen over the menu garden background. Idempotent:
    /// files are rewritten only when their bytes change. The
    /// generated folder is local build input, the base64 text in
    /// Resources/ArtB64 is the source of truth, regenerated by
    /// tools/generate_release_art.py.
    /// </summary>
    public static void EnsureReleaseArt()
    {
        try
        {
            Directory.CreateDirectory(GeneratedArtFolder);
            bool changed = false;

            Texture2D legacyMaster = DecodeArtTexture("app_icon_512");
            Texture2D backgroundMaster =
                DecodeArtTexture("app_icon_adaptive_background");
            Texture2D foregroundMaster =
                DecodeArtTexture("app_icon_adaptive_foreground");
            if (legacyMaster == null || backgroundMaster == null ||
                foregroundMaster == null)
            {
                Debug.LogWarning("Mahjong: release icon art is missing in " +
                                 ArtB64Folder + "; run " +
                                 "tools/generate_release_art.py.");
                return;
            }

            // The exact generated 512 icon, kept as a project asset.
            // Android slots are assigned below through
            // GetPlatformIcons and SetPlatformIcons only: the old
            // SetIcons call with a single texture is what produced
            // the red "6 expected while 1 were specified" error,
            // because Unity wants one texture per legacy density.
            EnsureTextureAsset(
                "icon_512.png", EncodeResized(legacyMaster, 512), false,
                ref changed);

            AssignPlatformIcons(legacyMaster, backgroundMaster,
                foregroundMaster, ref changed);

            Sprite splashBackground = EnsureSpriteAsset(
                "splash_background.png", ReadArtBytes("bg_menu"), ref changed);
            Sprite splashLogo = EnsureSpriteAsset(
                "splash_logo.png", ReadArtBytes("splash_logo"), ref changed);
            if (splashBackground != null && splashLogo != null)
            {
                PlayerSettings.SplashScreen.show = true;
                PlayerSettings.SplashScreen.showUnityLogo = true;
                PlayerSettings.SplashScreen.background = splashBackground;
                PlayerSettings.SplashScreen.backgroundPortrait = splashBackground;
                PlayerSettings.SplashScreen.backgroundColor =
                    new Color(0.03f, 0.08f, 0.13f);
                PlayerSettings.SplashScreen.blurBackgroundImage = false;
                PlayerSettings.SplashScreen.drawMode =
                    PlayerSettings.SplashScreen.DrawMode.UnityLogoBelow;
                PlayerSettings.SplashScreen.animationMode =
                    PlayerSettings.SplashScreen.AnimationMode.Static;
                PlayerSettings.SplashScreen.logos = new[]
                {
                    PlayerSettings.SplashScreenLogo.Create(2f, splashLogo)
                };
            }

            UnityEngine.Object.DestroyImmediate(legacyMaster);
            UnityEngine.Object.DestroyImmediate(backgroundMaster);
            UnityEngine.Object.DestroyImmediate(foregroundMaster);
            AssetDatabase.SaveAssets();
            if (changed)
            {
                Debug.Log("Mahjong: release icon and splash art decoded " +
                          "into " + GeneratedArtFolder + " and assigned.");
            }
        }
        catch (Exception exception)
        {
            Debug.LogError("Mahjong: release art setup failed: " +
                           exception.Message);
        }
    }

    private static void AssignPlatformIcons(Texture2D legacyMaster,
        Texture2D backgroundMaster, Texture2D foregroundMaster,
        ref bool changed)
    {
        // AndroidPlatformIconKind lives in the Android editor
        // extension assembly, which is only loaded with Android
        // build support. Reflection keeps this script compiling and
        // running on any active target. Without the module there
        // is nothing to assign and nothing wrong, so one calm line
        // instead of a warning: the generated icon lands in every
        // legacy, round and adaptive slot on the first open with
        // Android build support active.
        Type kindType = FindTypeByName(
            "UnityEditor.Android.AndroidPlatformIconKind");
        if (kindType == null)
        {
            Debug.Log("Mahjong: app icon will be assigned when " +
                      "Android build support is active.");
            return;
        }

        foreach (string kindName in new[] { "Legacy", "Round", "Adaptive" })
        {
            FieldInfo field = kindType.GetField(kindName,
                BindingFlags.Public | BindingFlags.Static);
            if (field == null) continue;
            var kind = (PlatformIconKind)field.GetValue(null);
            PlatformIcon[] icons = PlayerSettings.GetPlatformIcons(
                NamedBuildTarget.Android, kind);
            if (icons == null || icons.Length == 0) continue;

            // Every slot Unity asks for gets a texture, or the
            // whole kind is skipped: a partial array is exactly
            // what Unity rejects with a red Console error.
            bool complete = true;
            foreach (PlatformIcon icon in icons)
            {
                int size = icon.width;
                if (kindName == "Adaptive")
                {
                    Texture2D background = EnsureTextureAsset(
                        "icon_adaptive_background_" + size + ".png",
                        EncodeResized(backgroundMaster, size), false,
                        ref changed);
                    Texture2D foreground = EnsureTextureAsset(
                        "icon_adaptive_foreground_" + size + ".png",
                        EncodeResized(foregroundMaster, size), false,
                        ref changed);
                    if (background == null || foreground == null)
                    {
                        complete = false;
                        continue;
                    }
                    if (icon.maxLayerCount >= 3)
                    {
                        Texture2D monochrome = EnsureTextureAsset(
                            "icon_adaptive_monochrome_" + size + ".png",
                            EncodeMonochrome(foregroundMaster, size), false,
                            ref changed);
                        if (monochrome == null)
                        {
                            complete = false;
                            continue;
                        }
                        icon.SetTextures(background, foreground, monochrome);
                    }
                    else
                    {
                        icon.SetTextures(background, foreground);
                    }
                }
                else
                {
                    Texture2D legacy = EnsureTextureAsset(
                        "icon_" + kindName.ToLowerInvariant() + "_" + size +
                        ".png", EncodeResized(legacyMaster, size), false,
                        ref changed);
                    if (legacy == null)
                    {
                        complete = false;
                        continue;
                    }
                    icon.SetTextures(legacy);
                }
            }
            if (complete)
            {
                PlayerSettings.SetPlatformIcons(NamedBuildTarget.Android,
                    kind, icons);
            }
        }
    }

    /// <summary>
    /// Finds a type by full name across loaded assemblies.
    /// CurrentAssemblies returns only assemblies active in
    /// Unity's managed environment; AppDomain.GetAssemblies
    /// can hand back already unloaded ones (UAC0005).
    /// </summary>
    public static Type FindTypeByName(string fullName)
    {
        foreach (Assembly assembly in
                 UnityEngine.Assemblies.CurrentAssemblies
                     .GetLoadedAssemblies())
        {
            Type type = assembly.GetType(fullName);
            if (type != null) return type;
        }
        return null;
    }

    private static byte[] ReadArtBytes(string name)
    {
        string path = ArtB64Folder + "/" + name + ".txt";
        if (!File.Exists(path)) return null;
        return Convert.FromBase64String(File.ReadAllText(path).Trim());
    }

    private static Texture2D DecodeArtTexture(string name)
    {
        byte[] bytes = ReadArtBytes(name);
        if (bytes == null) return null;
        var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        if (!texture.LoadImage(bytes))
        {
            UnityEngine.Object.DestroyImmediate(texture);
            return null;
        }
        return texture;
    }

    private static Texture2D EnsureTextureAsset(string fileName, byte[] png,
        bool sprite, ref bool changed)
    {
        if (png == null) return null;
        string path = GeneratedArtFolder + "/" + fileName;
        if (!File.Exists(path) || !BytesEqual(File.ReadAllBytes(path), png))
        {
            File.WriteAllBytes(path, png);
            AssetDatabase.ImportAsset(path,
                ImportAssetOptions.ForceUpdate);
            changed = true;
        }
        else if (AssetDatabase.LoadAssetAtPath<Texture2D>(path) == null)
        {
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        }

        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer != null)
        {
            TextureImporterType wantedType = sprite
                ? TextureImporterType.Sprite
                : TextureImporterType.Default;
            int wantedMaxSize = sprite ? 2048 : 512;
            if (importer.textureType != wantedType ||
                importer.mipmapEnabled ||
                !importer.alphaIsTransparency ||
                !importer.sRGBTexture ||
                importer.textureCompression !=
                    TextureImporterCompression.Uncompressed ||
                importer.maxTextureSize != wantedMaxSize ||
                importer.npotScale != TextureImporterNPOTScale.None)
            {
                importer.textureType = wantedType;
                importer.mipmapEnabled = false;
                importer.alphaIsTransparency = true;
                importer.sRGBTexture = true;
                importer.textureCompression =
                    TextureImporterCompression.Uncompressed;
                importer.maxTextureSize = wantedMaxSize;
                importer.npotScale = TextureImporterNPOTScale.None;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.filterMode = FilterMode.Bilinear;
                importer.SaveAndReimport();
                changed = true;
            }
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    private static Sprite EnsureSpriteAsset(string fileName, byte[] png,
        ref bool changed)
    {
        Texture2D texture = EnsureTextureAsset(fileName, png, true,
            ref changed);
        if (texture == null) return null;
        return AssetDatabase.LoadAssetAtPath<Sprite>(
            GeneratedArtFolder + "/" + fileName);
    }

    private static bool BytesEqual(byte[] left, byte[] right)
    {
        if (left.Length != right.Length) return false;
        for (int i = 0; i < left.Length; i++)
            if (left[i] != right[i]) return false;
        return true;
    }

    private static byte[] EncodeResized(Texture2D source, int size)
    {
        Texture2D resized = ResizeTexture(source, size, size, false);
        byte[] png = resized.EncodeToPNG();
        UnityEngine.Object.DestroyImmediate(resized);
        return png;
    }

    private static byte[] EncodeMonochrome(Texture2D source, int size)
    {
        Texture2D resized = ResizeTexture(source, size, size, true);
        byte[] png = resized.EncodeToPNG();
        UnityEngine.Object.DestroyImmediate(resized);
        return png;
    }

    /// <summary>
    /// CPU bilinear resize with premultiplied alpha, so transparent
    /// edges do not pick up dark halos. With monochrome set, the
    /// result is a white silhouette of the source alpha, for the
    /// Android themed icon layer.
    /// </summary>
    private static Texture2D ResizeTexture(Texture2D source, int width,
        int height, bool monochrome)
    {
        Color32[] pixels = source.GetPixels32();
        int sourceWidth = source.width;
        int sourceHeight = source.height;
        var result = new Color32[width * height];
        for (int y = 0; y < height; y++)
        {
            float sourceY = (y + 0.5f) * sourceHeight / height - 0.5f;
            int y0 = Mathf.Clamp(Mathf.FloorToInt(sourceY), 0,
                sourceHeight - 1);
            int y1 = Mathf.Min(y0 + 1, sourceHeight - 1);
            float ty = Mathf.Clamp01(sourceY - y0);
            for (int x = 0; x < width; x++)
            {
                float sourceX = (x + 0.5f) * sourceWidth / width - 0.5f;
                int x0 = Mathf.Clamp(Mathf.FloorToInt(sourceX), 0,
                    sourceWidth - 1);
                int x1 = Mathf.Min(x0 + 1, sourceWidth - 1);
                float tx = Mathf.Clamp01(sourceX - x0);

                float r = 0f, g = 0f, b = 0f, a = 0f;
                Accumulate(pixels[y0 * sourceWidth + x0],
                    (1f - tx) * (1f - ty), ref r, ref g, ref b, ref a);
                Accumulate(pixels[y0 * sourceWidth + x1],
                    tx * (1f - ty), ref r, ref g, ref b, ref a);
                Accumulate(pixels[y1 * sourceWidth + x0],
                    (1f - tx) * ty, ref r, ref g, ref b, ref a);
                Accumulate(pixels[y1 * sourceWidth + x1],
                    tx * ty, ref r, ref g, ref b, ref a);

                byte alpha = (byte)Mathf.Clamp(Mathf.RoundToInt(a), 0, 255);
                if (monochrome)
                {
                    result[y * width + x] =
                        new Color32(255, 255, 255, alpha);
                }
                else if (a > 0.5f)
                {
                    result[y * width + x] = new Color32(
                        (byte)Mathf.Clamp(Mathf.RoundToInt(r * 255f / a),
                            0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt(g * 255f / a),
                            0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt(b * 255f / a),
                            0, 255),
                        alpha);
                }
                else
                {
                    result[y * width + x] = new Color32(0, 0, 0, 0);
                }
            }
        }
        var texture = new Texture2D(width, height, TextureFormat.RGBA32,
            false);
        texture.SetPixels32(result);
        texture.Apply(false, false);
        return texture;
    }

    private static void Accumulate(Color32 pixel, float weight,
        ref float r, ref float g, ref float b, ref float a)
    {
        float alphaWeight = pixel.a * weight;
        r += pixel.r * alphaWeight / 255f;
        g += pixel.g * alphaWeight / 255f;
        b += pixel.b * alphaWeight / 255f;
        a += alphaWeight;
    }

    /// <summary>
    /// Active Input Handling to Input System Package only
    /// (activeInputHandler 1), which removes the deprecated
    /// Input Manager warning. The game reads input only through
    /// uGUI pointer events, driven at runtime by
    /// InputSystemUIInputModule, so nothing uses the legacy
    /// UnityEngine.Input class. Changing the backend needs one
    /// editor restart, offered once here when the value actually
    /// changes; after that the Console opens clean.
    /// </summary>
    private static void EnsureInputSystemBackend()
    {
        UnityEngine.Object playerSettings =
            AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(
                "ProjectSettings/ProjectSettings.asset");
        if (playerSettings == null) return;
        var serialized = new SerializedObject(playerSettings);
        SerializedProperty handler =
            serialized.FindProperty("activeInputHandler");
        if (handler == null || handler.intValue == 1) return;
        handler.intValue = 1;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(playerSettings);
        AssetDatabase.SaveAssets();
        Debug.Log("Mahjong: Active Input Handling set to Input " +
                  "System Package. Restart Unity once to apply.");
        if (EditorUtility.DisplayDialog(
                "Mahjong: restart Unity",
                "Input now runs on the Input System package. " +
                "Restart Unity once so taps and clicks use it.",
                "Restart now", "Later"))
        {
            EditorApplication.OpenProject(
                Directory.GetCurrentDirectory());
        }
    }

    private static void EnsureSetup(bool openSceneIfUntitled)
    {
        EnsureInputSystemBackend();
        EnsureUrp();
        ConfigureAndroid();
        SyncAdMobManifest();
        SyncPlayGamesManifest();

        bool sceneExists = AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null;
        if (!sceneExists)
        {
            Scene active = SceneManager.GetActiveScene();
            bool canReuse = string.IsNullOrEmpty(active.path) && !active.isDirty;
            if (canReuse)
            {
                EditorSceneManager.SaveScene(active, ScenePath);
            }
            else
            {
                Scene created = EditorSceneManager.NewScene(
                    NewSceneSetup.EmptyScene, NewSceneMode.Additive);
                EditorSceneManager.SaveScene(created, ScenePath);
                EditorSceneManager.CloseScene(created, true);
            }
            sceneExists = true;
        }

        if (sceneExists)
        {
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            bool listed = false;
            foreach (EditorBuildSettingsScene entry in scenes)
                if (entry.path == ScenePath) listed = true;
            if (!listed)
            {
                scenes.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
                EditorBuildSettings.scenes = scenes.ToArray();
            }

            Scene active = SceneManager.GetActiveScene();
            if (openSceneIfUntitled && string.IsNullOrEmpty(active.path) && !active.isDirty)
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        }
    }

    /// <summary>
    /// Keeps the AdMob APPLICATION_ID in the ads library manifest
    /// equal to AdsConfig.AndroidAppId, so replacing the test ID
    /// with a real one is a single edit in AdsConfig.cs.
    /// </summary>
    private static void SyncAdMobManifest()
    {
        const string manifestPath =
            "Assets/Plugins/Android/MahjongAds.androidlib/src/main/AndroidManifest.xml";
        if (!File.Exists(manifestPath)) return;
        string text = File.ReadAllText(manifestPath);
        string updated = Regex.Replace(text,
            "(com\\.google\\.android\\.gms\\.ads\\.APPLICATION_ID\"\\s+android:value=\")[^\"]*(\")",
            "${1}" + AdsConfig.AndroidAppId + "${2}");
        if (updated != text)
        {
            File.WriteAllText(manifestPath, updated);
            AssetDatabase.Refresh();
            Debug.Log("Mahjong: AdMob App ID synced into Android manifest" +
                      (AdsConfig.UseTestAds ? " (test ID)." : "."));
        }
    }

    /// <summary>
    /// Keeps the Play Games APP_ID in the library manifest equal
    /// to PlayGamesConfig.PlayGamesAppId, so pasting the numeric
    /// project ID from Play Console is a single edit there.
    /// </summary>
    private static void SyncPlayGamesManifest()
    {
        const string manifestPath =
            "Assets/Plugins/Android/MahjongAds.androidlib/src/main/AndroidManifest.xml";
        if (!File.Exists(manifestPath)) return;
        string text = File.ReadAllText(manifestPath);
        string updated = Regex.Replace(text,
            "(com\\.google\\.android\\.gms\\.games\\.APP_ID\"\\s+android:value=\")[^\"]*(\")",
            "${1}" + PlayGamesConfig.PlayGamesAppId + "${2}");
        if (updated != text)
        {
            File.WriteAllText(manifestPath, updated);
            AssetDatabase.Refresh();
            Debug.Log("Mahjong: Play Games project ID synced into " +
                      "Android manifest" +
                      (PlayGamesConfig.IsConfigured
                          ? "." : " (placeholder, sign in off)."));
        }
    }

    private static void EnsureUrp()
    {
        UniversalRenderPipelineAsset pipeline = EnsurePipelineAsset();
        if (pipeline == null) return;

        bool changed = false;
        if (GraphicsSettings.defaultRenderPipeline != pipeline)
        {
            GraphicsSettings.defaultRenderPipeline = pipeline;
            changed = true;
        }

        int originalQuality = QualitySettings.GetQualityLevel();
        for (int i = 0; i < QualitySettings.names.Length; i++)
        {
            QualitySettings.SetQualityLevel(i, false);
            if (QualitySettings.renderPipeline != pipeline)
            {
                QualitySettings.renderPipeline = pipeline;
                changed = true;
            }
        }
        QualitySettings.SetQualityLevel(originalQuality, false);
        changed |= EnsureAlwaysIncludedShaders();

        if (changed)
        {
            AssetDatabase.SaveAssets();
            Debug.Log("Mahjong: URP pipeline assigned (Graphics and Quality).");
        }
    }

    private static UniversalRenderPipelineAsset EnsurePipelineAsset()
    {
        var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PipelinePath);
        var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(RendererPath);
        if (pipeline != null && renderer != null) return pipeline;

        if (!AssetDatabase.IsValidFolder(SettingsFolder))
        {
            if (!AssetDatabase.IsValidFolder("Assets/_Project"))
                AssetDatabase.CreateFolder("Assets", "_Project");
            AssetDatabase.CreateFolder("Assets/_Project", "Settings");
        }

        if (renderer == null)
        {
            renderer = ScriptableObject.CreateInstance<UniversalRendererData>();
            AssetDatabase.CreateAsset(renderer, RendererPath);
        }
        if (pipeline == null)
        {
            pipeline = ScriptableObject.CreateInstance<UniversalRenderPipelineAsset>();
            AssetDatabase.CreateAsset(pipeline, PipelinePath);
        }

        var serialized = new SerializedObject(pipeline);
        SerializedProperty rendererList = serialized.FindProperty("m_RendererDataList");
        if (rendererList != null)
        {
            rendererList.arraySize = 1;
            rendererList.GetArrayElementAtIndex(0).objectReferenceValue = renderer;
            SerializedProperty defaultIndex = serialized.FindProperty("m_DefaultRendererIndex");
            if (defaultIndex != null) defaultIndex.intValue = 0;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
        else
        {
            Debug.LogWarning("Mahjong: m_RendererDataList not found on the URP asset; " +
                             "assign MahjongRenderer to it manually in the Inspector.");
        }

        EditorUtility.SetDirty(pipeline);
        EditorUtility.SetDirty(renderer);
        AssetDatabase.SaveAssets();
        Debug.Log("Mahjong: URP assets created under " + SettingsFolder + ".");
        return pipeline;
    }

    private static bool EnsureAlwaysIncludedShaders()
    {
        var wanted = new List<Shader>();
        foreach (string shaderName in new[]
                 {
                     "Universal Render Pipeline/Lit",
                     "Universal Render Pipeline/Unlit",
                     "UI/Default"
                 })
        {
            Shader shader = Shader.Find(shaderName);
            if (shader != null && !wanted.Contains(shader)) wanted.Add(shader);
        }

        UnityEngine.Object graphicsSettings =
            AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(
            "ProjectSettings/GraphicsSettings.asset");
        if (graphicsSettings == null) return false;

        var serialized = new SerializedObject(graphicsSettings);
        SerializedProperty included = serialized.FindProperty("m_AlwaysIncludedShaders");
        if (included == null) return false;

        bool changed = false;
        foreach (Shader shader in wanted)
        {
            bool present = false;
            for (int i = 0; i < included.arraySize; i++)
            {
                if (included.GetArrayElementAtIndex(i).objectReferenceValue == shader)
                {
                    present = true;
                    break;
                }
            }
            if (present) continue;
            included.arraySize++;
            included.GetArrayElementAtIndex(included.arraySize - 1).objectReferenceValue = shader;
            changed = true;
        }

        if (changed)
        {
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(graphicsSettings);
        }
        return changed;
    }
}
