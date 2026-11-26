// 为世界及角色图像设置像素导入规则，并提供重导入与美术预览构建命令。
using UnityEditor;
using UnityEngine;

namespace Suixingtan.Editor
{
    public class WorldArtImport : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith("Assets/Resources/世界美术/") && !assetPath.StartsWith("Assets/Resources/角色素材/") && !assetPath.StartsWith("Assets/Resources/关卡地图/"))
                return;
            var t = (TextureImporter)assetImporter;
            if (!assetPath.Contains("/关卡地图/"))
                t.textureType = TextureImporterType.Default;
            t.isReadable = assetPath.Contains("/世界美术/") || assetPath.Contains("/关卡地图/");
            t.filterMode = FilterMode.Point;
            t.mipmapEnabled = false;
            t.alphaIsTransparency = true;
            t.textureCompression = TextureImporterCompression.Uncompressed;
            t.maxTextureSize = 8192;
            t.wrapMode = TextureWrapMode.Clamp;
        }

        [MenuItem("东方碎星谭/构建美术预览版")]
        public static void BuildArt()
        {
            SuixingtanSetup.Setup();
            System.IO.Directory.CreateDirectory("游戏构建/美术预览");
            var r = BuildPipeline.BuildPlayer(EditorBuildSettings.scenes, "游戏构建/美术预览/东方碎星谭.exe", BuildTarget.StandaloneWindows64, BuildOptions.Development);
            Debug.Log("SXT_ART_BUILD_" + r.summary.result);
        }

        [MenuItem("东方碎星谭/配置像素贴图导入")]
        public static void ReimportArt()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[]{"Assets/Resources/世界美术", "Assets/Resources/角色素材"}))
                AssetDatabase.ImportAsset(AssetDatabase.GUIDToAssetPath(guid), ImportAssetOptions.ForceUpdate);
            Debug.Log("SXT_PIXEL_IMPORT_OK");
        }
    }
}
