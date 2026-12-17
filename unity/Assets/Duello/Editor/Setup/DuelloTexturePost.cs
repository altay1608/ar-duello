// Model dokularının içe aktarma ayarları: normal haritaları NormalMap, veri dokuları doğrusal (sRGB kapalı), en fazla 1024.
using UnityEditor;
using UnityEngine;

namespace Duello.EditorTools
{
    public class DuelloTexturePost : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            if (!assetPath.Contains("/Resources/Models3D/")) return;
            var ti = (TextureImporter)assetImporter;
            var file = System.IO.Path.GetFileNameWithoutExtension(assetPath).ToLowerInvariant();
            ti.maxTextureSize = 1024;
            ti.mipmapEnabled = true;
            ti.textureCompression = TextureImporterCompression.Compressed;
            if (file.StartsWith("normal"))
            {
                ti.textureType = TextureImporterType.NormalMap;
            }
            else
            {
                ti.textureType = TextureImporterType.Default;
                ti.sRGBTexture = !(file.StartsWith("metallicroughness") || file.StartsWith("occlusion") || file.StartsWith("specular"));
            }
        }
    }
}
