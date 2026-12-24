using UnityEditor;

/// <summary>Import settings for the Microsoft Rocketbox people and their animations.</summary>
public class RocketboxImporter : AssetPostprocessor
{
    private bool Mine => assetPath.StartsWith("Assets/Rocketbox/");
    private bool IsAnimation => assetPath.Contains("/Animations/");

    private void OnPreprocessTexture()
    {
        if (!Mine) return;
        var importer = (TextureImporter)assetImporter;
        if (assetPath.Contains("_normal")) importer.textureType = TextureImporterType.NormalMap;
        importer.maxTextureSize = 2048;
        importer.anisoLevel = 4;

        // Smaller textures keep phone downloads and memory reasonable.
        foreach (var platform in new[] { "Android", "iPhone" })
        {
            var settings = importer.GetPlatformTextureSettings(platform);
            settings.overridden = true;
            settings.maxTextureSize = 1024;
            settings.format = TextureImporterFormat.ASTC_6x6;
            importer.SetPlatformTextureSettings(settings);
        }
    }

    private void OnPreprocessModel()
    {
        if (!Mine) return;
        var importer = (ModelImporter)assetImporter;
        importer.animationType = ModelImporterAnimationType.Human;
        importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        importer.importAnimation = IsAnimation;
        importer.importCameras = false;
        importer.importLights = false;
        importer.importBlendShapes = !IsAnimation;
    }

    private void OnPreprocessAnimation()
    {
        if (!Mine || !IsAnimation) return;
        var importer = (ModelImporter)assetImporter;
        var clips = importer.defaultClipAnimations;
        foreach (var clip in clips)
        {
            clip.loopTime = true;
            clip.loopPose = true;
            clip.lockRootRotation = true;
            clip.lockRootHeightY = true;
            clip.lockRootPositionXZ = true;
            clip.keepOriginalOrientation = false;
            clip.keepOriginalPositionY = true;
            clip.keepOriginalPositionXZ = false;
        }
        importer.clipAnimations = clips;
    }
}
