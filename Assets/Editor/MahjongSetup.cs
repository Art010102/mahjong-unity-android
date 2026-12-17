using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using Mahjong.Ads;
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
        PlayerSettings.companyName = "Art010102";
        PlayerSettings.productName = "Mahjong: Garten der Steine";
        PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android,
            "com.artemiev.mahjongsadplitok");
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
        PlayerSettings.allowedAutorotateToPortrait = true;
        PlayerSettings.allowedAutorotateToPortraitUpsideDown = true;
        PlayerSettings.allowedAutorotateToLandscapeLeft = true;
        PlayerSettings.allowedAutorotateToLandscapeRight = true;
        // API 26 is the minimum Unity supports now; ARM64 needs IL2CPP.
        // Target SDK stays on Automatic, the highest installed, so the
        // build always supports the newest Android in the editor.
        PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
        PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevelAuto;
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android,
            ScriptingImplementation.IL2CPP);
        Debug.Log("Mahjong: Android settings applied (IL2CPP, ARM64, " +
                  "min API 26, target SDK automatic highest).");
    }

    private static void EnsureSetup(bool openSceneIfUntitled)
    {
        EnsureUrp();
        ConfigureAndroid();
        SyncAdMobManifest();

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

        Object graphicsSettings = AssetDatabase.LoadAssetAtPath<Object>(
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
