using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Stud.Game;
using UnityEditor;
using UnityEditor.Android;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Creates the materials, character prefabs, scene, icon and settings, and builds the game.
/// Use the "Five Card Stud" menu in the Unity editor.
/// </summary>
public static class ProjectSetup
{
    private const string Box = "Assets/Rocketbox";
    private const string ScenePath = "Assets/Scenes/Main.unity";

    // folder, name shown at the table, woman
    private static readonly (string folder, string name, bool female)[] People =
    {
        ("Male_Adult_01", "Marcus", false), ("Female_Adult_01", "Elena", true), ("Male_Adult_05", "Victor", false),
        ("Female_Adult_05", "Priya", true), ("Male_Adult_08", "Sam", false), ("Female_Adult_08", "Nadia", true)
    };

    [MenuItem("Five Card Stud/Set Up Project")]
    public static void Run()
    {
        AssetDatabase.Refresh();
        Directory.CreateDirectory("Assets/Resources");
        Directory.CreateDirectory(Box + "/Materials");
        Directory.CreateDirectory(Box + "/Prefabs");
        AssetDatabase.Refresh();

        var data = AssetDatabase.LoadAssetAtPath<GameAssets>("Assets/Resources/GameAssets.asset");
        if (data == null)
        {
            data = ScriptableObject.CreateInstance<GameAssets>();
            AssetDatabase.CreateAsset(data, "Assets/Resources/GameAssets.asset");
        }

        data.lit = Material("Base_Lit", null, null, false);
        data.cutout = Material("Base_Cutout", null, null, true);
        data.glow = Material("Base_Glow", null, null, false);
        data.glow.EnableKeyword("_EMISSION");
        data.glow.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        data.glow.SetColor("_BaseColor", Color.black);
        data.glow.SetColor("_EmissionColor", new Color(1f, 0.72f, 0.4f) * 1.6f);

        data.characters = People.Select(p => new CharacterEntry
        {
            displayName = p.name,
            female = p.female,
            prefab = Prefab(p.folder)
        }).ToArray();
        data.femaleClips = Clips("f");
        data.maleClips = Clips("m");
        EditorUtility.SetDirty(data);
        AssetDatabase.SaveAssets();

        IconArt.Create();
        Settings();
        Scene();
        AssetDatabase.SaveAssets();
        Unity.CodeEditor.CodeEditor.CurrentEditor.SyncAll();
        Debug.Log("SETUP DONE");
    }

    private static Material Material(string name, Texture colour, Texture normal, bool cutout)
    {
        string path = $"{Box}/Materials/{name}.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(material, path);
        }
        material.SetFloat("_Smoothness", 0.22f);
        if (colour != null) material.SetTexture("_BaseMap", colour);
        if (normal != null)
        {
            material.SetTexture("_BumpMap", normal);
            material.EnableKeyword("_NORMALMAP");
        }
        if (cutout)
        {
            // Hair, lashes and card corners: see-through pixels, visible from both sides.
            material.SetFloat("_AlphaClip", 1);
            material.SetFloat("_Cutoff", 0.4f);
            material.SetFloat("_Cull", 0);
            material.doubleSidedGI = true;
            material.EnableKeyword("_ALPHATEST_ON");
            material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
        }
        EditorUtility.SetDirty(material);
        return material;
    }

    private static GameObject Prefab(string folder)
    {
        string model = $"{Box}/Avatars/{folder}/Export/{folder}_facial.fbx";
        var source = AssetDatabase.LoadAssetAtPath<GameObject>(model);
        if (source == null) throw new FileNotFoundException("Missing avatar", model);

        var textures = Directory.GetFiles($"{Box}/Avatars/{folder}/Textures", "*.tga")
            .ToDictionary(f => Path.GetFileNameWithoutExtension(f).ToLowerInvariant(),
                f => AssetDatabase.LoadAssetAtPath<Texture2D>(f.Replace('\\', '/')));

        var instance = (GameObject)PrefabUtility.InstantiatePrefab(source);
        foreach (var renderer in instance.GetComponentsInChildren<Renderer>())
        {
            renderer.sharedMaterials = renderer.sharedMaterials.Select(original =>
            {
                string name = original.name.ToLowerInvariant();
                textures.TryGetValue(name + "_color", out var colour);
                textures.TryGetValue(name + "_normal", out var normal);
                if (colour == null) Debug.LogWarning($"No texture for material {original.name} of {folder}");
                var made = Material(folder + "_" + original.name, colour, normal, name.Contains("opacity"));
                if (name.Contains("opacity"))
                {
                    // Shine on flat hair cards shows up as bluish blotches, so hair is kept matte.
                    made.SetFloat("_Smoothness", 0);
                    made.SetFloat("_SpecularHighlights", 0);
                    made.SetFloat("_EnvironmentReflections", 0);
                    made.SetFloat("_Cutoff", 0.3f);
                    made.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
                    made.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
                    // Thin hair layers shadow each other into black patches, so they take no shadows
                    // and get a little light of their own.
                    made.SetFloat("_ReceiveShadows", 0);
                    made.EnableKeyword("_RECEIVE_SHADOWS_OFF");
                    made.SetTexture("_EmissionMap", colour);
                    made.SetColor("_EmissionColor", Color.white * 0.45f);
                    made.EnableKeyword("_EMISSION");
                    made.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                }
                return made;
            }).ToArray();
        }
        var prefab = PrefabUtility.SaveAsPrefabAsset(instance, $"{Box}/Prefabs/{folder}.prefab");
        UnityEngine.Object.DestroyImmediate(instance);
        return prefab;
    }

    private static AnimationClip[] Clips(string sex)
    {
        // The first is the resting pose; "thoughtful" is index 1 and "look around" index 2.
        string[] names = { "idle_neutral_01", "gestic_thoughtful", "idle_look_around", "gestic_shrug_01", "idle_neutral_02" };
        var clips = new List<AnimationClip>();
        foreach (var n in names)
        {
            string path = $"{Box}/Animations/{sex}_sit_chair_{n}.max.fbx";
            var clip = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>()
                .FirstOrDefault(c => !c.name.StartsWith("__preview"));
            if (clip != null) clips.Add(clip);
            else Debug.LogWarning("No animation at " + path);
        }
        if (clips.Count == 0) throw new InvalidOperationException("No sitting animations for " + sex);
        return clips.ToArray();
    }

    private static void Settings()
    {
        PlayerSettings.productName = "Five Card Stud 3D";
        PlayerSettings.companyName = "WilBrown Creative";
        PlayerSettings.bundleVersion = "1.0";
        foreach (var target in new[] { NamedBuildTarget.Android, NamedBuildTarget.iOS, NamedBuildTarget.Standalone })
            PlayerSettings.SetApplicationIdentifier(target, "net.wilbrown.fivecardstud3d");

        PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
        PlayerSettings.allowedAutorotateToPortrait = false;
        PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
        PlayerSettings.allowedAutorotateToLandscapeLeft = true;
        PlayerSettings.allowedAutorotateToLandscapeRight = true;
        PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
        PlayerSettings.resizableWindow = true;
        PlayerSettings.runInBackground = true;
        PlayerSettings.SplashScreen.showUnityLogo = false;
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
        PlayerSettings.Android.forceInternetPermission = true;   // hosting and joining tables

        var icon = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Icon/AppIcon.png");
        PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);

        var back = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Icon/AdaptiveBack.png");
        var front = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Icon/AdaptiveFront.png");
        var adaptive = PlayerSettings.GetPlatformIcons(NamedBuildTarget.Android, AndroidPlatformIconKind.Adaptive);
        foreach (var slot in adaptive) slot.SetTextures(back, front);
        PlayerSettings.SetPlatformIcons(NamedBuildTarget.Android, AndroidPlatformIconKind.Adaptive, adaptive);
    }

    private static void Scene()
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var camera = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
        camera.tag = "MainCamera";
        camera.transform.SetPositionAndRotation(new Vector3(0, 2.5f, -2.75f), Quaternion.Euler(33, 0, 0));
        Directory.CreateDirectory("Assets/Scenes");
        EditorSceneManager.SaveScene(scene, ScenePath);
        AssetDatabase.DeleteAsset("Assets/Scenes/SampleScene.unity");
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
    }

    [MenuItem("Five Card Stud/Build/Windows")]
    public static void BuildWindows() => Build(BuildTarget.StandaloneWindows64, "Builds/Windows/FiveCardStud3D.exe");

    [MenuItem("Five Card Stud/Build/Android APK")]
    public static void BuildAndroid() => Build(BuildTarget.Android, "Builds/Android/FiveCardStud3D.apk");

    [MenuItem("Five Card Stud/Build/macOS")]
    public static void BuildMac() => Build(BuildTarget.StandaloneOSX, "Builds/macOS/FiveCardStud3D.app");

    [MenuItem("Five Card Stud/Build/iOS (Xcode project)")]
    public static void BuildIOS() => Build(BuildTarget.iOS, "Builds/iOS");

    private static void Build(BuildTarget target, string output)
    {
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { ScenePath },
            target = target,
            locationPathName = output
        });
        Debug.Log($"BUILD {target}: {report.summary.result}, errors {report.summary.totalErrors}");
        if (report.summary.result != BuildResult.Succeeded && Application.isBatchMode) EditorApplication.Exit(1);
    }
}

