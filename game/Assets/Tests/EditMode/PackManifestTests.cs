using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using NUnit.Framework;
using TileMatch.Core.Icons;
using TileMatch.Core.Packs;
using TileMatch.EditorTools;
using UnityEngine;

namespace TileMatch.Core.Tests
{
    /// <summary>Манифест пака и проверки импортёра (docs/specs/pack-manifest.md §2–§6).</summary>
    public sealed class PackManifestTests
    {
        private static string PacksDir => Path.GetFullPath(Path.Combine(Application.dataPath, "Packs"));
        private static string NewYearDir => Path.Combine(PacksDir, "NewYear");

        /// <summary>Валидный манифест: 24 иконки, группы hue0..hue7 по 3 (ёмкость 16).</summary>
        private static string Manifest(string id = "TestPack", int iconCount = 24, int groups = 8,
            string extraTop = null, string extraPalette = null, IList<string> hues = null)
        {
            var sb = new StringBuilder();
            sb.Append("{ \"schemaVersion\": 1, \"id\": \"").Append(id).Append("\", \"revision\": 1, \"title\": { \"ru\": \"Тест\" },");
            sb.Append(" \"palette\": { \"primary\": \"#C8102E\", \"secondary\": \"#1F6B3A\", \"accent\": \"#F2C14E\", \"light\": \"#F4F8FB\", \"dark\": \"#12233F\"");
            if (extraPalette != null) sb.Append(", ").Append(extraPalette);
            sb.Append(" }, \"tray\": { \"color\": \"#1B3358\" }, \"icons\": [");
            for (int i = 0; i < iconCount; i++)
            {
                string hue = hues != null ? hues[i] : "hue" + (i % groups);
                sb.Append(i == 0 ? "" : ", ").Append($"{{ \"id\": \"icon_{i:00}\", \"hue\": \"{hue}\" }}");
            }
            sb.Append("], \"background\": { \"image\": \"Background/background.png\" }");
            if (extraTop != null) sb.Append(", ").Append(extraTop);
            sb.Append(" }");
            return sb.ToString();
        }

        private static List<PackIssue> Parse(string json, out PackManifest m)
        {
            var issues = new List<PackIssue>();
            m = PackManifestParser.Parse(json, issues);
            return issues;
        }

        private static void AssertError(List<PackIssue> issues, PackIssueCode code) =>
            Assert.That(issues.Any(i => i.IsError && i.Code == code), string.Join("\n", issues));

        // ------------------------------------------------------------ манифест

        [Test]
        public void ValidManifest_Parses()
        {
            List<PackIssue> issues = Parse(Manifest(), out PackManifest m);
            Assert.That(m, Is.Not.Null, string.Join("\n", issues));
            Assert.That(issues.Where(i => i.IsError), Is.Empty);
            Assert.That(m.Icons.Count, Is.EqualTo(24));
            Assert.That(m.Icons[3].File, Is.EqualTo("Icons/icon_03.png"), "file по умолчанию — Icons/<id>.png");
            Assert.That(m.HueCapacity, Is.EqualTo(16));
            Assert.That(m.TileFace.ToString(), Is.EqualTo("#FFF8E8"), "плитка по умолчанию — слоновая кость");
            Assert.That(m.MusicFile, Is.Null);
        }

        [Test]
        public void IconCountMustBe24()
        {
            AssertError(Parse(Manifest(iconCount: 23), out _), PackIssueCode.IconCount);
            AssertError(Parse(Manifest(iconCount: 25), out _), PackIssueCode.IconCount);
        }

        [Test]
        public void DuplicateIconId_IsError()
        {
            string json = Manifest().Replace("\"id\": \"icon_05\"", "\"id\": \"icon_04\"");
            AssertError(Parse(json, out _), PackIssueCode.DuplicateIconId);
        }

        [Test]
        public void HueCapacityBelow15_IsError()
        {
            // 7 групп, одна из них из 1 иконки: ёмкость 6 × 2 + 1 = 13 (как первый вариант «Нового года»).
            var hues = new List<string>();
            for (int i = 0; i < 23; i++) hues.Add("g" + (i % 6));
            hues.Add("orange");
            List<PackIssue> issues = Parse(Manifest(hues: hues), out PackManifest m);
            AssertError(issues, PackIssueCode.HueCapacity);
            Assert.That(m, Is.Null);
        }

        [Test]
        public void LargeHueGroup_IsWarningOnly()
        {
            // 8 групп, в одной 6 иконок (как gold у «Нового года»): ёмкость 16 — собирается с предупреждением №12.
            var hues = new List<string> { "gold", "gold", "gold", "gold", "gold", "gold" };
            for (int i = 0; i < 18; i++) hues.Add("g" + (i % 7));
            List<PackIssue> issues = Parse(Manifest(hues: hues), out PackManifest m);
            Assert.That(m, Is.Not.Null, string.Join("\n", issues));
            Assert.That(issues.Single(i => i.Code == PackIssueCode.LargeHueGroup).IsError, Is.False);
        }

        [Test]
        public void UnknownField_IsError_TopAndNested()
        {
            AssertError(Parse(Manifest(extraTop: "\"musik\": {}"), out _), PackIssueCode.UnknownField);
            AssertError(Parse(Manifest(extraPalette: "\"extra\": \"#000000\""), out _), PackIssueCode.UnknownField);
        }

        [Test]
        public void BadColor_BadPath_UnknownPreset()
        {
            AssertError(Parse(Manifest().Replace("\"#1B3358\"", "\"blue\""), out _), PackIssueCode.BadColor);
            AssertError(Parse(Manifest().Replace("Background/background.png", "../outside.png"), out _), PackIssueCode.BadPath);
            string particles = Manifest().Replace("\"image\": \"Background/background.png\"",
                "\"image\": \"Background/background.png\", \"particles\": { \"preset\": \"fireworks\" }");
            AssertError(Parse(particles, out _), PackIssueCode.UnknownParticlePreset);
        }

        [Test]
        public void NewerSchemaVersion_IsError()
        {
            AssertError(Parse(Manifest().Replace("\"schemaVersion\": 1", "\"schemaVersion\": 2"), out _), PackIssueCode.UnsupportedSchemaVersion);
        }

        [Test]
        public void NewYearManifest_ParsesWithCapacity16()
        {
            List<PackIssue> issues = Parse(File.ReadAllText(Path.Combine(NewYearDir, "pack.json")), out PackManifest m);
            Assert.That(m, Is.Not.Null, string.Join("\n", issues));
            Assert.That(m.Id, Is.EqualTo("NewYear"));
            Assert.That(m.HueCapacity, Is.GreaterThanOrEqualTo(15));
            Assert.That(issues.Any(i => i.Code == PackIssueCode.LargeHueGroup && !i.IsError), "gold из 6 иконок — предупреждение");
        }

        [Test]
        public void NewYear_15KindLevel_GetsIconsWithoutHueWarnings()
        {
            PackManifest m = PackManifestParser.Parse(File.ReadAllText(Path.Combine(NewYearDir, "pack.json")), new List<PackIssue>());
            PackIcon[] icons = m.ToPackIcons();
            for (uint seed = 0; seed < 100; seed++)
            {
                var warnings = new List<string>();
                string[] ids = IconAssignment.Assign(15, seed, null, icons, warnings);
                Assert.That(warnings, Is.Empty, $"seed {seed}");
                var hueOf = icons.ToDictionary(i => i.Id, i => i.Hue);
                Assert.That(ids.GroupBy(id => hueOf[id]).Max(g => g.Count()), Is.LessThanOrEqualTo(2), $"seed {seed}");
            }
        }

        // ------------------------------------------------------------ импортёр: файлы

        private string _tempRoot;

        [SetUp]
        public void SetUp()
        {
            _tempRoot = Path.Combine(Application.temporaryCachePath, "pack-tests");
            if (Directory.Exists(_tempRoot)) Directory.Delete(_tempRoot, true);
            Directory.CreateDirectory(_tempRoot);
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_tempRoot)) Directory.Delete(_tempRoot, true);
        }

        /// <summary>Пак во временной папке с настоящими иконками «Нового года» (только чтение исходной папки).</summary>
        private string MakePackFolder(string id = "TestPack", bool withBackground = false)
        {
            string dir = Path.Combine(_tempRoot, id);
            Directory.CreateDirectory(Path.Combine(dir, "Icons"));
            string[] real = Directory.GetFiles(Path.Combine(NewYearDir, "Icons"), "*.png").OrderBy(f => f).ToArray();
            for (int i = 0; i < 24; i++) File.Copy(real[i], Path.Combine(dir, "Icons", $"icon_{i:00}.png"));
            File.WriteAllText(Path.Combine(dir, "pack.json"), Manifest(id));
            if (withBackground)
            {
                Directory.CreateDirectory(Path.Combine(dir, "Background"));
                File.WriteAllBytes(Path.Combine(dir, "Background", "background.png"), Png(1080, 2400, 255));
            }
            return dir;
        }

        private static byte[] Png(int w, int h, byte alpha)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var px = new Color32[w * h];
            for (int i = 0; i < px.Length; i++) px[i] = new Color32(200, 30, 30, alpha);
            tex.SetPixels32(px);
            tex.Apply();
            byte[] png = tex.EncodeToPNG();
            Object.DestroyImmediate(tex);
            return png;
        }

        private static List<PackIssue> Validate(string dir, PackImportOptions options)
        {
            var issues = new List<PackIssue>();
            PackImporter.Validate(dir, options, issues);
            return issues;
        }

        [Test]
        public void Importer_ValidPack_WithBackground_NoErrors()
        {
            List<PackIssue> issues = Validate(MakePackFolder(withBackground: true), PackImportOptions.Release);
            Assert.That(issues.Where(i => i.IsError), Is.Empty, string.Join("\n", issues));
        }

        [Test]
        public void Importer_MissingBackground_WarningInPrototype_ErrorInRelease()
        {
            string dir = MakePackFolder();
            PackIssue proto = Validate(dir, PackImportOptions.Prototype).Single(i => i.Code == PackIssueCode.MissingBackground);
            Assert.That(proto.IsError, Is.False);
            PackIssue release = Validate(dir, PackImportOptions.Release).Single(i => i.Code == PackIssueCode.MissingBackground);
            Assert.That(release.IsError, Is.True);
        }

        [Test]
        public void Importer_MissingIconFile_IsError()
        {
            string dir = MakePackFolder();
            File.Delete(Path.Combine(dir, "Icons", "icon_07.png"));
            AssertError(Validate(dir, PackImportOptions.Prototype), PackIssueCode.MissingFile);
        }

        [Test]
        public void Importer_FolderNameMustMatchId()
        {
            string dir = MakePackFolder("OtherName");
            File.WriteAllText(Path.Combine(dir, "pack.json"), Manifest("TestPack"));
            AssertError(Validate(dir, PackImportOptions.Prototype), PackIssueCode.FolderNameMismatch);
        }

        [Test]
        public void Importer_IconChecks()
        {
            string dir = MakePackFolder();
            File.WriteAllBytes(Path.Combine(dir, "Icons", "icon_01.png"), Png(512, 512, 255)); // непрозрачный фон
            File.WriteAllBytes(Path.Combine(dir, "Icons", "icon_02.png"), Png(256, 256, 0));   // не тот размер
            File.WriteAllBytes(Path.Combine(dir, "Icons", "icon_03.png"), Png(512, 512, 0));   // пустая
            List<PackIssue> issues = Validate(dir, PackImportOptions.Prototype);
            AssertError(issues, PackIssueCode.IconBackgroundNotTransparent);
            AssertError(issues, PackIssueCode.BadImage);
            AssertError(issues, PackIssueCode.IconTooEmpty);
        }

        [Test]
        public void Importer_UnreferencedFile_IsWarning()
        {
            string dir = MakePackFolder();
            File.WriteAllText(Path.Combine(dir, "Icons", "notes.txt"), "x");
            Directory.CreateDirectory(Path.Combine(dir, "Source~"));
            File.WriteAllText(Path.Combine(dir, "Source~", "raw.txt"), "x");
            List<PackIssue> issues = Validate(dir, PackImportOptions.Prototype);
            Assert.That(issues.Count(i => i.Code == PackIssueCode.UnreferencedFile), Is.EqualTo(1), "Source~ не считается");
            Assert.That(issues.Single(i => i.Code == PackIssueCode.UnreferencedFile).IsError, Is.False);
        }

        [Test]
        public void Importer_RealNewYear_PassesInPrototypeMode()
        {
            List<PackIssue> issues = Validate(NewYearDir, PackImportOptions.Prototype);
            Assert.That(issues.Where(i => i.IsError), Is.Empty, string.Join("\n", issues));
            TestContext.WriteLine("NewYear:\n" + string.Join("\n", issues));
            // Только правила, а не состояние арта: предупреждения по конкретным иконкам меняются вместе с паком.
            PackManifest m = PackManifestParser.Parse(File.ReadAllText(Path.Combine(NewYearDir, "pack.json")), new List<PackIssue>());
            Assert.That(m.HueCapacity, Is.GreaterThanOrEqualTo(PackManifest.RequiredHueCapacity));
        }

        /// <summary>Правило рамки на синтетической иконке: рисунок касается края — предупреждение, не ошибка.</summary>
        [Test]
        public void IconTouchingEdge_IsWarningOnly()
        {
            var issues = new List<PackIssue>();
            PackImporter.CheckIcon(DiskPng(512, 256, 130, 130), "edge.png", issues);
            string all = string.Join("; ", issues);
            Assert.That(issues.Where(i => i.IsError), Is.Empty, all);
            Assert.That(issues.Any(i => i.Code == PackIssueCode.IconTouchesEdge && !i.IsError), all);

            issues.Clear();
            PackImporter.CheckIcon(DiskPng(512, 256, 256, 180), "center.png", issues);
            Assert.That(issues.Any(i => i.Code == PackIssueCode.IconTouchesEdge), Is.False, string.Join("; ", issues));
        }

        /// <summary>Прозрачный PNG size×size с непрозрачным кругом радиуса r в (cx, cy).</summary>
        private static byte[] DiskPng(int size, int cx, int cy, int r)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    int dx = x - cx, dy = y - cy;
                    px[y * size + x] = dx * dx + dy * dy <= r * r ? new Color32(30, 120, 200, 255) : new Color32(0, 0, 0, 0);
                }
            tex.SetPixels32(px);
            tex.Apply();
            byte[] png = tex.EncodeToPNG();
            Object.DestroyImmediate(tex);
            return png;
        }

        [Test]
        public void PngHeader_Reads()
        {
            Assert.That(PackImporter.TryReadPngHeader(Png(16, 8, 0), out int w, out int h, out int depth, out int type), Is.True);
            Assert.That((w, h, depth, type), Is.EqualTo((16, 8, 8, 6)));
            Assert.That(PackImporter.TryReadPngHeader(new byte[40], out _, out _, out _, out _), Is.False);
        }
    }
}
