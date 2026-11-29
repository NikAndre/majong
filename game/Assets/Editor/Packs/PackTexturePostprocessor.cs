using UnityEditor;

namespace TileMatch.EditorTools
{
    /// <summary>
    /// Настройки импорта текстур паков (pack-manifest.md §7, п. 2): иконки — max 256 и ASTC 6×6 на Android, без mip-карт;
    /// фон — max 4096 (чтобы 2400 не ужалось до 2048); иллюстрации — max 2048. Всё ASTC 6×6 на Android.
    /// Настройки ставятся при импорте (OnPreprocessTexture), .meta файлов пака не переписываются —
    /// папка пака остаётся зоной art-director. Новая версия постпроцессора переимпортирует текстуры паков.
    /// </summary>
    public sealed class PackTexturePostprocessor : AssetPostprocessor
    {
        private const uint Version = 1;

        public override uint GetVersion() => Version;

        private void OnPreprocessTexture()
        {
            string path = assetPath.Replace('\\', '/');
            if (!path.StartsWith(PackImporter.PacksRoot + "/")) return;
            var importer = (TextureImporter)assetImporter;

            int maxSize;
            if (path.Contains("/Icons/")) maxSize = 256;
            else if (path.Contains("/Background/")) maxSize = 4096;
            else if (path.Contains("/Illustration/")) maxSize = 2048;
            else return;

            if (importer.textureType != TextureImporterType.Sprite)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
            }
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.sRGBTexture = true;
            importer.maxTextureSize = maxSize;
            importer.SetPlatformTextureSettings(new TextureImporterPlatformSettings
            {
                name = "Android",
                overridden = true,
                maxTextureSize = maxSize,
                format = TextureImporterFormat.ASTC_6x6,
                compressionQuality = 50
            });
        }
    }
}
