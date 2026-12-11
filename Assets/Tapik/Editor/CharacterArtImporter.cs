// Imports every image dropped into Assets/Resources/Characters as a single, uncompressed-quality UI sprite, so a
// character's full-body combat art (named by character id: kapre.png, tikbalang.png ...) works with no manual setup.
using UnityEditor;
using UnityEngine;

namespace Tapik.EditorTools
{
    public class CharacterArtImporter : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            if (!assetPath.Replace('\\', '/').StartsWith("Assets/Resources/Characters/")) return;
            var ti = (TextureImporter)assetImporter;
            ti.textureType = TextureImporterType.Sprite;
            ti.spriteImportMode = SpriteImportMode.Single;
            ti.alphaIsTransparency = true;
            ti.mipmapEnabled = false;
            ti.maxTextureSize = 2048;
            ti.textureCompression = TextureImporterCompression.CompressedHQ;
        }
    }
}
