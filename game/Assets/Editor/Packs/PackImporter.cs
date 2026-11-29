using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using TileMatch.Core.Packs;
using TileMatch.Game;
using UnityEditor;
using UnityEditor.U2D;
using UnityEngine;
using UnityEngine.U2D;
using Object = UnityEngine.Object;

namespace TileMatch.EditorTools
{
    /// <summary>Режим импорта.</summary>
    public sealed class PackImportOptions
    {
        /// <summary>
        /// Прототип: пак без фона собирается (предупреждение, фон — однотонный palette.dark).
        /// Для релизной сборки — false: нет фона — ошибка.
        /// </summary>
        public bool AllowMissingBackground = true;

        public static PackImportOptions Prototype => new PackImportOptions { AllowMissingBackground = true };
        public static PackImportOptions Release => new PackImportOptions { AllowMissingBackground = false };
    }

    public sealed class PackImportResult
    {
        public string Folder;
        public PackManifest Manifest;
        public readonly List<PackIssue> Issues = new List<PackIssue>();
        public PackDefinition Definition;
        public bool Success => Manifest != null && !Issues.Any(i => i.IsError);
    }

    /// <summary>
    /// Импортёр пака (docs/specs/pack-manifest.md §6–§7): проверяет папку пака, собирает PackDefinition и атлас иконок
    /// в Assets/Generated/Packs/&lt;Id&gt;/. Addressables в проекте нет — группа пака не создаётся (§7, «Зависимость»).
    /// Папку пака не меняет: настройки текстур ставит PackTexturePostprocessor при импорте.
    /// Batchmode: -executeMethod TileMatch.EditorTools.PackImporter.ImportAllBatch (код выхода 1 при ошибках).
    /// </summary>
    public static class PackImporter
    {
        public const string PacksRoot = "Assets/Packs";
        public const string GeneratedRoot = "Assets/Generated/Packs";
        public const string ManifestFile = "pack.json";
        public const int IconSize = 512;

        [MenuItem("Tile Match/Packs/Импортировать паки (прототип: без фона можно)")]
        public static void ImportAllPrototypeMenu() => ImportAll(PackImportOptions.Prototype);

        [MenuItem("Tile Match/Packs/Импортировать паки (релиз: строго)")]
        public static void ImportAllReleaseMenu() => ImportAll(PackImportOptions.Release);

        /// <summary>Batchmode, прототипный режим. Ошибка хоть в одном паке — EditorApplication.Exit(1).</summary>
        public static void ImportAllBatch()
        {
            List<PackImportResult> results = ImportAll(PackImportOptions.Prototype);
            if (Application.isBatchMode && results.Any(r => !r.Success)) EditorApplication.Exit(1);
        }

        public static List<PackImportResult> ImportAll(PackImportOptions options)
        {
            var results = new List<PackImportResult>();
            if (!AssetDatabase.IsValidFolder(PacksRoot)) return results;
            foreach (string folder in AssetDatabase.GetSubFolders(PacksRoot))
            {
                if (!File.Exists(Path.Combine(ToFullPath(folder), ManifestFile))) continue;
                PackImportResult r = Import(folder, options);
                results.Add(r);
                string text = Report(r);
                if (r.Success) Debug.Log(text);
                else Debug.LogError(text);
            }
            return results;
        }

        // ---------------------------------------------------------------- проверка (без AssetDatabase)

        /// <summary>
        /// Проверить папку пака на диске (§6.1, §6.2). Работает с любой папкой, в том числе вне Assets (тесты).
        /// </summary>
        public static PackManifest Validate(string folderFullPath, PackImportOptions options, List<PackIssue> issues)
        {
            string manifestPath = Path.Combine(folderFullPath, ManifestFile);
            if (!File.Exists(manifestPath))
            {
                issues.Add(new PackIssue(PackIssueCode.MissingFile, true, ManifestFile, "нет pack.json в папке пака"));
                return null;
            }
            PackManifest m = PackManifestParser.Parse(File.ReadAllText(manifestPath), issues);
            if (m == null) return null;

            string folderName = Path.GetFileName(folderFullPath.TrimEnd('/', '\\'));
            if (m.Id != folderName)
                issues.Add(new PackIssue(PackIssueCode.FolderNameMismatch, true, "id", $"id {m.Id} не совпадает с папкой {folderName}"));

            var referenced = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ManifestFile };

            // Иконки (§6.1, п. 7; §6.2, п. 11).
            for (int i = 0; i < m.Icons.Count; i++)
            {
                PackIconEntry icon = m.Icons[i];
                referenced.Add(icon.File);
                string full = Path.Combine(folderFullPath, icon.File);
                string where = $"icons[{i}] {icon.File}";
                if (!File.Exists(full))
                {
                    issues.Add(new PackIssue(PackIssueCode.MissingFile, true, where, "файла иконки нет"));
                    continue;
                }
                CheckIcon(File.ReadAllBytes(full), where, issues);
            }

            // Фон (§6.1, п. 8): в прототипе можно без него.
            referenced.Add(m.BackgroundImage);
            string bg = Path.Combine(folderFullPath, m.BackgroundImage);
            if (!File.Exists(bg))
            {
                issues.Add(new PackIssue(PackIssueCode.MissingBackground, !options.AllowMissingBackground, "background.image",
                    options.AllowMissingBackground
                        ? $"фона {m.BackgroundImage} нет — прототип: фон однотонный palette.dark"
                        : $"фона {m.BackgroundImage} нет"));
            }
            else
            {
                CheckPngSize(File.ReadAllBytes(bg), "background.image", 1080, 2400, issues);
            }

            CheckOptionalFile(folderFullPath, m.TrayDecoration, "tray.decoration", referenced, issues);
            if (m.Particles != null) CheckOptionalFile(folderFullPath, m.Particles.Texture, "background.particles.texture", referenced, issues);
            CheckOptionalFile(folderFullPath, m.MusicFile, "music.file", referenced, issues);
            foreach (var pair in m.Sfx) CheckOptionalFile(folderFullPath, pair.Value, "sfx." + pair.Key, referenced, issues);
            for (int i = 0; i < m.Illustrations.Count; i++)
                CheckOptionalFile(folderFullPath, m.Illustrations[i], $"illustrations[{i}]", referenced, issues);

            // §6.2, п. 14: файлы, на которые манифест не ссылается.
            foreach (string file in Directory.GetFiles(folderFullPath, "*", SearchOption.AllDirectories))
            {
                string rel = file.Substring(folderFullPath.Length).TrimStart('/', '\\').Replace('\\', '/');
                if (rel.EndsWith(".meta", StringComparison.OrdinalIgnoreCase)) continue;
                if (rel.Split('/').Any(p => p.EndsWith("~"))) continue;
                if (!referenced.Contains(rel))
                    issues.Add(new PackIssue(PackIssueCode.UnreferencedFile, false, rel, "файл не упомянут в pack.json и в сборку не попадёт"));
            }
            return m;
        }

        private static void CheckOptionalFile(string folder, string rel, string where, HashSet<string> referenced, List<PackIssue> issues)
        {
            if (string.IsNullOrEmpty(rel)) return;
            referenced.Add(rel);
            if (!File.Exists(Path.Combine(folder, rel)))
                issues.Add(new PackIssue(PackIssueCode.MissingFile, true, where, $"файла {rel} нет"));
        }

        /// <summary>Иконка: PNG 512×512 RGBA, прозрачная рамка 4 px, ≥ 15 % непрозрачных; рамка содержимого — предупреждения.</summary>
        public static void CheckIcon(byte[] png, string where, List<PackIssue> issues)
        {
            if (!TryReadPngHeader(png, out int w, out int h, out int bitDepth, out int colorType))
            {
                issues.Add(new PackIssue(PackIssueCode.BadImage, true, where, "не PNG"));
                return;
            }
            if (w != IconSize || h != IconSize || bitDepth != 8 || colorType != 6)
            {
                issues.Add(new PackIssue(PackIssueCode.BadImage, true, where,
                    $"нужен PNG {IconSize}×{IconSize}, 8 бит RGBA; сейчас {w}×{h}, глубина {bitDepth}, тип цвета {colorType}"));
                return;
            }

            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                if (!tex.LoadImage(png))
                {
                    issues.Add(new PackIssue(PackIssueCode.BadImage, true, where, "PNG не читается"));
                    return;
                }
                Color32[] px = tex.GetPixels32();
                int border = 4, borderOpaque = 0, opaque = 0;
                int minX = w, minY = h, maxX = -1, maxY = -1;
                for (int y = 0; y < h; y++)
                {
                    for (int x = 0; x < w; x++)
                    {
                        byte a = px[y * w + x].a;
                        bool isBorder = x < border || y < border || x >= w - border || y >= h - border;
                        if (isBorder && a > 8) borderOpaque++;
                        if (a >= 128)
                        {
                            opaque++;
                            if (x < minX) minX = x;
                            if (x > maxX) maxX = x;
                            if (y < minY) minY = y;
                            if (y > maxY) maxY = y;
                        }
                    }
                }
                // Больше половины рамки непрозрачно — фон не вырезан (ошибка). Меньше — рисунок упирается в край
                // холста и, вероятно, обрезан (предупреждение): на плитке это видно как срез.
                int borderTotal = w * h - (w - 2 * border) * (h - 2 * border);
                if (borderOpaque * 2 > borderTotal)
                    issues.Add(new PackIssue(PackIssueCode.IconBackgroundNotTransparent, true, where,
                        $"фон не вырезан: непрозрачны {borderOpaque} из {borderTotal} пикселей рамки 4 px"));
                else if (borderOpaque > 0)
                    issues.Add(new PackIssue(PackIssueCode.IconTouchesEdge, false, where,
                        $"рисунок упирается в край холста: {borderOpaque} пикселей рамки 4 px непрозрачны — возможно, обрезан"));
                double share = opaque / (double)(w * h);
                if (share < 0.15)
                {
                    issues.Add(new PackIssue(PackIssueCode.IconTooEmpty, true, where, $"непрозрачных пикселей {share:P0} < 15 %"));
                    return;
                }
                double cx = (minX + maxX) / 2.0 / w - 0.5, cy = (minY + maxY) / 2.0 / h - 0.5;
                if (Math.Abs(cx) > 0.06 || Math.Abs(cy) > 0.06)
                    issues.Add(new PackIssue(PackIssueCode.IconOffCenter, false, where, $"содержимое смещено на ({cx:P0}, {cy:P0}) стороны"));
                double fill = Math.Max(maxX - minX + 1, maxY - minY + 1) / (double)w;
                if (fill < 0.60 || fill > 0.95)
                    issues.Add(new PackIssue(PackIssueCode.IconFill, false, where, $"содержимое занимает {fill:P0} стороны (норма 60–95 %)"));
            }
            finally
            {
                Object.DestroyImmediate(tex);
            }
        }

        private static void CheckPngSize(byte[] png, string where, int width, int height, List<PackIssue> issues)
        {
            if (!TryReadPngHeader(png, out int w, out int h, out _, out _))
                issues.Add(new PackIssue(PackIssueCode.BadImage, true, where, "не PNG"));
            else if (w != width || h != height)
                issues.Add(new PackIssue(PackIssueCode.BadImage, true, where, $"нужно {width}×{height}, сейчас {w}×{h}"));
        }

        /// <summary>Заголовок PNG (IHDR): ширина, высота, глубина, тип цвета (6 = RGBA).</summary>
        public static bool TryReadPngHeader(byte[] data, out int width, out int height, out int bitDepth, out int colorType)
        {
            width = height = bitDepth = colorType = 0;
            byte[] sig = { 137, 80, 78, 71, 13, 10, 26, 10 };
            if (data == null || data.Length < 33) return false;
            for (int i = 0; i < 8; i++) if (data[i] != sig[i]) return false;
            if (data[12] != 'I' || data[13] != 'H' || data[14] != 'D' || data[15] != 'R') return false;
            width = (data[16] << 24) | (data[17] << 16) | (data[18] << 8) | data[19];
            height = (data[20] << 24) | (data[21] << 16) | (data[22] << 8) | data[23];
            bitDepth = data[24];
            colorType = data[25];
            return true;
        }

        // ---------------------------------------------------------------- сборка

        public static PackImportResult Import(string folder, PackImportOptions options)
        {
            var result = new PackImportResult { Folder = folder };
            string full = ToFullPath(folder);
            result.Manifest = Validate(full, options, result.Issues);
            if (!result.Success) return result;
            PackManifest m = result.Manifest;

            string outFolder = EnsureFolder(GeneratedRoot + "/" + m.Id);
            string defPath = outFolder + "/PackDefinition.asset";
            string atlasPath = outFolder + "/Icons.spriteatlasv2";
            string hash = ContentHash(full, m);

            // Спрайты иконок (настройки импорта — PackTexturePostprocessor).
            var icons = new PackDefinition.Icon[m.Icons.Count];
            var textures = new List<Object>();
            for (int i = 0; i < m.Icons.Count; i++)
            {
                string assetPath = folder + "/" + m.Icons[i].File;
                Sprite sprite = LoadSprite(assetPath);
                if (sprite == null)
                {
                    result.Issues.Add(new PackIssue(PackIssueCode.BadImage, true, $"icons[{i}]",
                        $"{assetPath} не импортирован как Sprite"));
                    continue;
                }
                icons[i] = new PackDefinition.Icon { Id = m.Icons[i].Id, Hue = m.Icons[i].Hue, Sprite = sprite };
                textures.Add(AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath));
            }
            if (!result.Success) return result;

            Sprite background = LoadSprite(folder + "/" + m.BackgroundImage);
            Sprite decoration = string.IsNullOrEmpty(m.TrayDecoration) ? null : LoadSprite(folder + "/" + m.TrayDecoration);

            var def = AssetDatabase.LoadAssetAtPath<PackDefinition>(defPath);
            bool created = def == null;
            string oldHash = created ? null : def.ContentHash;
            if (created) def = ScriptableObject.CreateInstance<PackDefinition>();
            else if (def.ContentHash != hash && def.Revision == m.Revision)
                result.Issues.Add(new PackIssue(PackIssueCode.RevisionNotIncreased, false, "revision",
                    $"содержимое изменилось, а revision остался {m.Revision}"));

            PackParticles particles = m.Particles;
            def.EditorFill(m.Id, m.Revision, m.TitleRu, hash,
                ToColor(m.Palette.Primary), ToColor(m.Palette.Secondary), ToColor(m.Palette.Accent),
                ToColor(m.Palette.Light), ToColor(m.Palette.Dark),
                ToColor(m.TileFace), m.TileEdge.HasValue, m.TileEdge.HasValue ? ToColor(m.TileEdge.Value) : Color.clear, m.TileGlow,
                ToColor(m.TrayColor), ToColor(m.TraySlotColor), decoration, m.TrayGlow,
                icons, background,
                particles?.Preset, particles != null ? ToColor(particles.Color) : Color.white, particles != null ? (float)particles.Density : 0f);
            if (created) AssetDatabase.CreateAsset(def, defPath);
            EditorUtility.SetDirty(def);

            // Атлас иконок пересобирается, только если его нет или изменилось содержимое пака.
            if (!File.Exists(ToFullPath(atlasPath)) || oldHash != hash)
                TryBuildAtlas(atlasPath, textures, result.Issues);

            AssetDatabase.SaveAssets();
            result.Definition = def;
            File.WriteAllText(ToFullPath(outFolder + "/import-report.md"), Report(result), new UTF8Encoding(false));
            AssetDatabase.ImportAsset(outFolder + "/import-report.md");
            return result;
        }

        private static void TryBuildAtlas(string atlasPath, List<Object> textures, List<PackIssue> issues)
        {
            try
            {
                if (File.Exists(ToFullPath(atlasPath))) AssetDatabase.DeleteAsset(atlasPath);
                var atlas = new SpriteAtlasAsset();
                atlas.Add(textures.ToArray());
                SpriteAtlasAsset.Save(atlas, atlasPath);
                AssetDatabase.ImportAsset(atlasPath);
                if (AssetImporter.GetAtPath(atlasPath) is SpriteAtlasImporter importer)
                {
                    importer.packingSettings = new SpriteAtlasPackingSettings
                    {
                        padding = 4,
                        enableRotation = false,
                        enableTightPacking = false,
                        enableAlphaDilation = true
                    };
                    importer.textureSettings = new SpriteAtlasTextureSettings
                    {
                        generateMipMaps = false,
                        sRGB = true,
                        filterMode = FilterMode.Bilinear,
                        readable = false
                    };
                    importer.SetPlatformSettings(new TextureImporterPlatformSettings
                    {
                        name = "Android",
                        overridden = true,
                        maxTextureSize = 2048,
                        format = TextureImporterFormat.ASTC_6x6,
                        compressionQuality = 50
                    });
                    importer.SaveAndReimport();
                }
            }
            catch (Exception e)
            {
                issues.Add(new PackIssue(PackIssueCode.BadImage, false, atlasPath, "атлас не собран: " + e.Message));
            }
        }

        private static Sprite LoadSprite(string assetPath)
        {
            Sprite main = AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
            if (main != null) return main;
            return AssetDatabase.LoadAllAssetsAtPath(assetPath).OfType<Sprite>().FirstOrDefault();
        }

        /// <summary>SHA-256 манифеста и всех файлов пака, на которые он ссылается, в порядке манифеста.</summary>
        public static string ContentHash(string folderFullPath, PackManifest m)
        {
            using (var sha = SHA256.Create())
            {
                var files = new List<string> { ManifestFile };
                files.AddRange(m.Icons.Select(i => i.File));
                files.Add(m.BackgroundImage);
                if (!string.IsNullOrEmpty(m.TrayDecoration)) files.Add(m.TrayDecoration);
                if (m.Particles?.Texture != null) files.Add(m.Particles.Texture);
                if (m.MusicFile != null) files.Add(m.MusicFile);
                files.AddRange(m.Sfx.Values);
                files.AddRange(m.Illustrations);
                foreach (string rel in files)
                {
                    byte[] name = Encoding.UTF8.GetBytes(rel + "\n");
                    sha.TransformBlock(name, 0, name.Length, null, 0);
                    string path = Path.Combine(folderFullPath, rel);
                    if (!File.Exists(path)) continue;
                    byte[] data = File.ReadAllBytes(path);
                    sha.TransformBlock(data, 0, data.Length, null, 0);
                }
                sha.TransformFinalBlock(Array.Empty<byte>(), 0, 0);
                return BitConverter.ToString(sha.Hash).Replace("-", "").ToLowerInvariant();
            }
        }

        public static string Report(PackImportResult r)
        {
            var sb = new StringBuilder();
            PackManifest m = r.Manifest;
            sb.Append("# Импорт пака ").Append(m?.Id ?? r.Folder).Append('\n').Append('\n');
            sb.Append("- Итог: ").Append(r.Success ? "собран" : "НЕ собран (есть ошибки)").Append('\n');
            if (m != null)
            {
                sb.Append("- revision: ").Append(m.Revision).Append(", иконок: ").Append(m.Icons.Count)
                  .Append(", ёмкость оттенков: ").Append(m.HueCapacity).Append(" (нужно ≥ ").Append(PackManifest.RequiredHueCapacity).Append(")\n");
                sb.Append("- группы: ").Append(string.Join(", ", m.Icons.GroupBy(i => i.Hue).Select(g => $"{g.Key} {g.Count()}"))).Append('\n');
            }
            sb.Append("- ошибок: ").Append(r.Issues.Count(i => i.IsError)).Append(", предупреждений: ").Append(r.Issues.Count(i => !i.IsError)).Append('\n');
            if (r.Issues.Count > 0)
            {
                sb.Append('\n');
                foreach (PackIssue i in r.Issues.OrderBy(i => i.IsError ? 0 : 1)) sb.Append("- ").Append(i).Append('\n');
            }
            return sb.ToString();
        }

        private static Color ToColor(RgbColor c) => new Color32(c.R, c.G, c.B, 255);

        private static string ToFullPath(string assetPath) =>
            Path.GetFullPath(Path.Combine(Application.dataPath, "..", assetPath));

        private static string EnsureFolder(string assetFolder)
        {
            string[] parts = assetFolder.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = current + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(current, parts[i]);
                current = next;
            }
            return assetFolder;
        }
    }
}
