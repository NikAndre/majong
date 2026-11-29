using System.Collections.Generic;
using System.IO;
using System.Text;
using NUnit.Framework;
using TileMatch.Core.Levels;
using TileMatch.Core.Rules;

namespace TileMatch.Core.Tests
{
    /// <summary>Общие помощники тестов: примеры из docs/specs/examples и сборка небольших уровней.</summary>
    internal static class TestLevels
    {
        public const string Example01 = "01-tutorial-basics.json";
        public const string Example02 = "02-shape-tree-illustration.json";
        public const string Example03 = "03-january-ice-hidden.json";
        public const string Example04 = "04-order-lock.json";

        /// <summary>Папка примеров спецификации: читаем на месте, не копируем.</summary>
        public static string ExamplesDirectory =>
            Path.GetFullPath(Path.Combine(UnityEngine.Application.dataPath, "..", "..", "docs", "specs", "examples"));

        public static string ReadExample(string fileName) => File.ReadAllText(Path.Combine(ExamplesDirectory, fileName));

        public static LevelDefinition LoadExample(string fileName)
        {
            LevelLoadResult result = LevelLoader.Load(ReadExample(fileName));
            Assert.That(result.Status, Is.EqualTo(LevelLoadStatus.Loaded), result.ToString());
            return result.Level;
        }

        /// <summary>Разобрать без структурных проверок — чтобы собрать уровень, обходящий валидатор.</summary>
        public static LevelDefinition ParseOnly(string json)
        {
            var issues = new List<LevelIssue>();
            LevelDefinition level = LevelParser.Parse(json, issues);
            Assert.That(issues, Is.Empty, string.Join("\n", issues));
            return level;
        }

        public static string Tile(int x, int y, int z, int kind, string mods = null)
        {
            string s = $"{{ \"x\": {x}, \"y\": {y}, \"z\": {z}, \"kind\": {kind}";
            if (mods != null) s += $", \"mods\": {mods}";
            return s + " }";
        }

        /// <summary>Собрать JSON уровня. extra — дополнительные поля верхнего уровня через запятую.</summary>
        public static string Level(int kindCount, IEnumerable<string> tiles, string requires = null, string extra = null)
        {
            var sb = new StringBuilder();
            sb.Append("{ \"schemaVersion\": 1, \"id\": \"test-0001\", \"revision\": 1, \"number\": 1, \"difficulty\": \"easy\",");
            sb.Append($" \"kinds\": {{ \"count\": {kindCount}, \"seed\": 1 }},");
            if (requires != null) sb.Append($" \"requires\": {requires},");
            if (extra != null) sb.Append(' ').Append(extra).Append(',');
            sb.Append(" \"tiles\": [").Append(string.Join(", ", tiles)).Append("] }");
            return sb.ToString();
        }

        /// <summary>
        /// Один слой 6×4 = 24 плитки, вид плитки i — i % 8 (8 видов по 3). Индекс плитки i: колонка i % 6, ряд i / 6.
        /// Все плитки открыты. Плитки вида k: k, k + 8, k + 16.
        /// </summary>
        public static string FlatEightKinds(string extra = null)
        {
            var tiles = new List<string>();
            for (int i = 0; i < 24; i++) tiles.Add(Tile((i % 6) * 2, (i / 6) * 2, 0, i % 8));
            return Level(8, tiles, null, extra);
        }

        public static GameState NewGame(LevelDefinition level) => new GameState(new Board(level));
    }

    /// <summary>Слушатель, записывающий события в строку — для проверки порядка событий.</summary>
    internal sealed class RecordingListener : IGameListener
    {
        public readonly List<string> Events = new List<string>();

        public void OnIceBroken(int tile) => Events.Add($"ice {tile}");
        public void OnTileToTray(int tile, int slot) => Events.Add($"tray {tile}@{slot}");
        public void OnTileOpened(int tile) => Events.Add($"open {tile}");
        public void OnTileRevealed(int tile) => Events.Add($"reveal {tile}");
        public void OnTripleBurned(int kind, int a, int b, int c, int firstSlot, int combo) =>
            Events.Add($"burn {kind} [{a},{b},{c}]@{firstSlot} s={combo}");
        public void OnLocksOpened(int keyKind) => Events.Add($"unlock {keyKind}");
        public void OnOverflow() => Events.Add("overflow");
        public void OnWon(bool usedSecondChance, bool usedBoosters) => Events.Add(usedSecondChance || usedBoosters ? $"won sc={usedSecondChance} b={usedBoosters}" : "won");
        public void OnLost(LossReason reason) => Events.Add($"lost {reason}");
        public void OnTileToBuffer(int tile, int bufferSlot) => Events.Add($"buffer {tile}@{bufferSlot}");
        public void OnTileReturned(int tile, int bufferSlot) => Events.Add($"return {tile}@{bufferSlot}");
        public void OnTileClosed(int tile) => Events.Add($"close {tile}");
        public void OnIceRestored(int tile) => Events.Add($"ice-back {tile}");
        public void OnShuffled() => Events.Add("shuffled");
        public void OnTrayCapacityChanged(int capacity) => Events.Add($"capacity {capacity}");
    }

    /// <summary>Пустой слушатель для теста аллокаций.</summary>
    internal sealed class NullListener : IGameListener
    {
        public int Count;
        public void OnIceBroken(int tile) => Count++;
        public void OnTileToTray(int tile, int slot) => Count++;
        public void OnTileOpened(int tile) => Count++;
        public void OnTileRevealed(int tile) => Count++;
        public void OnTripleBurned(int kind, int a, int b, int c, int firstSlot, int combo) => Count++;
        public void OnLocksOpened(int keyKind) => Count++;
        public void OnOverflow() => Count++;
        public void OnWon(bool usedSecondChance, bool usedBoosters) => Count++;
        public void OnLost(LossReason reason) => Count++;
        public void OnTileToBuffer(int tile, int bufferSlot) => Count++;
        public void OnTileReturned(int tile, int bufferSlot) => Count++;
        public void OnTileClosed(int tile) => Count++;
        public void OnIceRestored(int tile) => Count++;
        public void OnShuffled() => Count++;
        public void OnTrayCapacityChanged(int capacity) => Count++;
    }
}
