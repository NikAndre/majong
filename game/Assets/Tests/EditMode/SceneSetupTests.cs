using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace TileMatch.Core.Tests
{
    /// <summary>
    /// Сцена прототипа ссылается на ассет настроек и на уровни (P1-1 QA 2026-11-28-prototype-scene):
    /// иначе ассет настроек ни на что не влияет. Проверка по тексту сцены (Force Text).
    /// </summary>
    public sealed class SceneSetupTests
    {
        private static string ProjectPath(string relative) =>
            Path.GetFullPath(Path.Combine(UnityEngine.Application.dataPath, "..", relative));

        private static string GuidOf(string assetPath)
        {
            Match m = Regex.Match(File.ReadAllText(ProjectPath(assetPath + ".meta")), @"guid: ([0-9a-f]{32})");
            Assert.That(m.Success, "нет guid в " + assetPath + ".meta");
            return m.Groups[1].Value;
        }

        [Test]
        public void PrototypeScene_ReferencesViewSettingsAsset()
        {
            string scene = File.ReadAllText(ProjectPath("Assets/Scenes/Prototype.unity"));
            string guid = GuidOf("Assets/Scenes/PrototypeViewSettings.asset");
            Assert.That(scene, Does.Not.Contain("_settings: {fileID: 0}"), "ссылка на ViewSettings пустая");
            Assert.That(scene, Does.Contain("_settings: {fileID: 11400000, guid: " + guid),
                "PrototypeApp._settings не указывает на PrototypeViewSettings.asset");
        }

        [Test]
        public void PrototypeScene_HasLevels()
        {
            string scene = File.ReadAllText(ProjectPath("Assets/Scenes/Prototype.unity"));
            Match block = Regex.Match(scene, @"_levels:\r?\n((?:\s+- \{[^\n]*\}\r?\n)+)");
            Assert.That(block.Success, "в сцене нет списка уровней");
            MatchCollection items = Regex.Matches(block.Groups[1].Value, @"- \{fileID: (\d+)");
            Assert.That(items.Count, Is.GreaterThan(0));
            foreach (Match item in items) Assert.That(item.Groups[1].Value, Is.Not.EqualTo("0"), "пустая ссылка на уровень");
        }
    }
}
