// Model dokularının içe aktarma ayarları: normal haritaları NormalMap, veri dokuları doğrusal (sRGB kapalı), en fazla 1024.
using UnityEditor;
using UnityEngine;

namespace Duello.EditorTools
{
    public class DuelloTexturePost : AssetPostprocessor
    {
        // arayüz kaplaması: ad -> 9 dilim kenarı (piksel, 256'lık dokuda)
        static readonly System.Collections.Generic.Dictionary<string, int> UiBorders = new()
        {
            { "panel", 64 }, { "btn_dark", 60 }, { "btn_gold", 60 }, { "btn_blue", 60 }, { "btn_red", 60 },
            { "card", 56 }, { "card_sel", 56 }, { "card_gold", 56 }, { "box", 60 }, { "box_on", 60 },
            { "bar_fill", 12 }, { "bar_bg", 12 },
        };

        void OnPreprocessTexture()
        {
            if (assetPath.Contains("/Resources/UI/"))
            {
                var ui = (TextureImporter)assetImporter;
                var n = System.IO.Path.GetFileNameWithoutExtension(assetPath);
                ui.textureType = TextureImporterType.Sprite;
                ui.spriteImportMode = SpriteImportMode.Single;
                ui.mipmapEnabled = false;
                ui.alphaIsTransparency = true;
                ui.npotScale = TextureImporterNPOTScale.None;
                ui.textureCompression = TextureImporterCompression.Uncompressed;
                ui.filterMode = FilterMode.Bilinear;
                ui.wrapMode = n == "grid" ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
                ui.spritePixelsPerUnit = n == "grid" ? 100 : 200;
                var set = new TextureImporterSettings(); ui.ReadTextureSettings(set);
                set.spriteMeshType = SpriteMeshType.FullRect; ui.SetTextureSettings(set);
                var b = UiBorders.TryGetValue(n, out var px) ? px : 0;
                ui.spriteBorder = new Vector4(b, b, b, b);
                return;
            }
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
