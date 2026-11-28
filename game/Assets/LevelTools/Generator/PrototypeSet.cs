using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using TileMatch.Core.Json;
using TileMatch.Core.Levels;
using TileMatch.Core.Rules;
using TileMatch.LevelTools.Solver;
using TileMatch.LevelTools.Validation;

namespace TileMatch.LevelTools.Generator
{
    /// <summary>Параметры обычного уровня «пилы»: диапазоны, из которых генератор берёт случайные значения.</summary>
    public sealed class RegularParams
    {
        public Silhouette[] Silhouettes = { Silhouette.Rect, Silhouette.Diamond };
        public int MinKinds = 8, MaxKinds = 8;
        public int MinTiles = 36, MaxTiles = 54;
        public int MinLayers = 2, MaxLayers = 3;
        public double MinDensity = 0.5, MaxDensity = 0.8;
        public int MinOpen = 1, MaxOpen = 2;
        public double MinPNew = 0.2, MaxPNew = 0.5;
    }

    /// <summary>Слот последовательности: номер, ступень, как строить и в какую полосу % побед бота попасть.</summary>
    public sealed class LevelSlot
    {
        public int Number;
        public string Difficulty;
        public double MinWin, MaxWin;
        public Func<GenRandom, GenLevel> Build;
        public string Description;
    }

    public sealed class SlotOutcome
    {
        public int Number;
        public bool Found;
        public int Attempts;
        public double WinRate;
        public string File;
        /// <summary>written | unchanged | kept (есть отличающийся файл, без --force не перезаписан) | failed</summary>
        public string Action;
    }

    /// <summary>
    /// 20 уровней прототипа в общей последовательности (Levels/Main, §11), «пилой»:
    /// 1–3 обучение (basics, layers, combo), 1–10 cannotLose (1–5 лемма, 6–10 перебор, башни),
    /// 11–20 по 8+ видов, hard на 15 и 20 (5 от конца блока cannotLose и 5 между hard — п. 20, P2-1).
    /// Каждый слот перебирает сиды генератора детерминированно (сид = f(номер, попытка)), пока уровень
    /// не пройдёт Core, солвер, доказательство cannotLose и не попадёт в полосу % побед бота.
    /// </summary>
    public static class PrototypeSet
    {
        public const int MaxAttempts = 600;

        public static List<LevelSlot> Slots()
        {
            var slots = new List<LevelSlot>
            {
                Template(1, "обучение basics", TutorialTemplates.Basics),
                Template(2, "обучение layers", TutorialTemplates.Layers),
                Template(3, "обучение combo", TutorialTemplates.Combo),
                Lemma(4, Silhouette.Rect, 4, 3, 2),
                Lemma(5, Silhouette.Diamond, 4, 0, 2),
                Towers(6, 4, new[] { 2, 2, 1 }),
                Towers(7, 4, new[] { 2, 2, 2 }),
                Towers(8, 5, new[] { 3, 2, 2 }),
                Towers(9, 5, new[] { 3, 3, 2 }),
                Towers(10, 6, new[] { 3, 3, 3 }),
                Regular(11, "easy", 0.95, 1.0, Easy(36, 45)),
                Regular(12, "easy", 0.90, 0.97, EasyTree()),
                Regular(13, "medium", 0.75, 0.89, Medium(9, 9, 48, 63)),
                Regular(14, "medium", 0.60, 0.80, Medium(9, 10, 54, 72)),
                Regular(15, "hard", 0.25, 0.50, Hard(10, 11, 66, 90)),
                Regular(16, "easy", 0.92, 1.0, Easy(42, 54)),
                Regular(17, "medium", 0.75, 0.89, Medium(9, 10, 54, 69)),
                Regular(18, "medium", 0.65, 0.82, Medium(10, 10, 60, 78)),
                Regular(19, "medium", 0.60, 0.75, Medium(10, 11, 66, 84)),
                Regular(20, "hard", 0.20, 0.45, Hard(11, 12, 75, 99)),
            };
            return slots;
        }

        private static RegularParams Easy(int minTiles, int maxTiles) => new RegularParams
        {
            MinKinds = 8, MaxKinds = 8, MinTiles = minTiles, MaxTiles = maxTiles,
            MinLayers = 2, MaxLayers = 3, MinOpen = 1, MaxOpen = 2, MinPNew = 0.2, MaxPNew = 0.5
        };

        private static RegularParams EasyTree() => new RegularParams
        {
            Silhouettes = new[] { Silhouette.Tree },
            MinKinds = 8, MaxKinds = 8, MinTiles = 36, MaxTiles = 54,
            MinLayers = 2, MaxLayers = 3, MinDensity = 0.4, MaxDensity = 0.7,
            MinOpen = 1, MaxOpen = 2, MinPNew = 0.2, MaxPNew = 0.5
        };

        private static RegularParams Medium(int minKinds, int maxKinds, int minTiles, int maxTiles) => new RegularParams
        {
            MinKinds = minKinds, MaxKinds = maxKinds, MinTiles = minTiles, MaxTiles = maxTiles,
            MinLayers = 3, MaxLayers = 4, MinDensity = 0.5, MaxDensity = 0.85,
            MinOpen = 2, MaxOpen = 3, MinPNew = 0.4, MaxPNew = 0.8
        };

        private static RegularParams Hard(int minKinds, int maxKinds, int minTiles, int maxTiles) => new RegularParams
        {
            MinKinds = minKinds, MaxKinds = maxKinds, MinTiles = minTiles, MaxTiles = maxTiles,
            MinLayers = 3, MaxLayers = 5, MinDensity = 0.55, MaxDensity = 0.9,
            MinOpen = 3, MaxOpen = 3, MinPNew = 0.6, MaxPNew = 0.95
        };

        private static LevelSlot Template(int number, string description, Func<GenLevel> build) => new LevelSlot
        {
            Number = number, Difficulty = "easy", MinWin = 1.0, MaxWin = 1.0, Description = description,
            Build = _ => build()
        };

        private static LevelSlot Lemma(int number, Silhouette silhouette, int a, int b, int layers) => new LevelSlot
        {
            Number = number, Difficulty = "easy", MinWin = 1.0, MaxWin = 1.0,
            Description = $"cannotLose по лемме, 3 вида, {silhouette}",
            Build = rng =>
            {
                List<GenTile> tiles = LayoutGenerator.Build(LayoutGenerator.Footprint(silhouette, a, b), layers,
                    0.5 + 0.3 * rng.NextDouble(), rng);
                if (!KindAssigner.Assign(tiles, 3, 2, 0.5, rng)) return null;
                var level = new GenLevel { CannotLose = true, KindCount = 3, GeneratorName = "lemma" };
                level.Tiles.AddRange(tiles);
                level.Silhouette = silhouette.ToString().ToLowerInvariant();
                level.GeneratorParams = $"silhouette={silhouette};a={a};b={b};layers={layers}";
                return level;
            }
        };

        private static LevelSlot Towers(int number, int kinds, int[] elements) => new LevelSlot
        {
            Number = number, Difficulty = "easy", MinWin = 1.0, MaxWin = 1.0,
            Description = $"cannotLose перебором, {kinds} видов, башни {string.Join("/", elements)}",
            Build = rng =>
            {
                var level = new GenLevel { CannotLose = true, KindCount = kinds, GeneratorName = "towers" };
                level.Tiles.AddRange(TowerBuilder.Build(elements, kinds, rng));
                level.GeneratorParams = $"kinds={kinds};elements={string.Join("/", elements)}";
                return level;
            }
        };

        private static LevelSlot Regular(int number, string difficulty, double minWin, double maxWin, RegularParams p) =>
            new LevelSlot
            {
                Number = number, Difficulty = difficulty, MinWin = minWin, MaxWin = maxWin,
                Description = $"{difficulty}, {p.MinKinds}–{p.MaxKinds} видов, {p.MinTiles}–{p.MaxTiles} плиток",
                Build = rng => BuildRegular(p, rng)
            };

        public static GenLevel BuildRegular(RegularParams p, GenRandom rng)
        {
            Silhouette s = p.Silhouettes[rng.Next(p.Silhouettes.Length)];
            int a, b;
            switch (s)
            {
                case Silhouette.Diamond: a = rng.Range(4, 5); b = 0; break;
                case Silhouette.Tree: a = 3; b = 0; break;
                default: a = rng.Range(4, 8); b = rng.Range(4, 8); break;
            }
            int layers = rng.Range(p.MinLayers, p.MaxLayers);
            double density = p.MinDensity + (p.MaxDensity - p.MinDensity) * rng.NextDouble();
            List<GenTile> tiles = LayoutGenerator.Build(LayoutGenerator.Footprint(s, a, b), layers, density, rng);
            if (tiles.Count < p.MinTiles || tiles.Count > p.MaxTiles) return null;
            int kinds = rng.Range(p.MinKinds, p.MaxKinds);
            int maxOpen = rng.Range(p.MinOpen, p.MaxOpen);
            double pNew = p.MinPNew + (p.MaxPNew - p.MinPNew) * rng.NextDouble();
            if (!KindAssigner.Assign(tiles, kinds, maxOpen, pNew, rng)) return null;
            var level = new GenLevel { KindCount = kinds, GeneratorName = "regular" };
            level.Tiles.AddRange(tiles);
            level.Silhouette = s.ToString().ToLowerInvariant();
            level.GeneratorParams = string.Format(CultureInfo.InvariantCulture,
                "silhouette={0};a={1};b={2};layers={3};density={4:0.00};kinds={5};maxOpen={6};pNew={7:0.00}",
                s, a, b, layers, density, kinds, maxOpen, pNew);
            return level;
        }

        public static ulong AttemptSeed(int number, int attempt) =>
            (ulong)number * 1_000_003UL + (ulong)attempt * 7_919UL + 12_345UL;

        /// <summary>Сгенерировать набор в папку. force — перезаписать отличающиеся файлы с revision + 1.</summary>
        public static List<SlotOutcome> Generate(string directory, bool force, Action<string> log, int botGames = AveragePlayerBot.DefaultGames)
        {
            Directory.CreateDirectory(directory);
            var outcomes = new List<SlotOutcome>();
            foreach (LevelSlot slot in Slots())
            {
                var outcome = new SlotOutcome { Number = slot.Number, Action = "failed" };
                outcomes.Add(outcome);
                string id = $"main-{slot.Number:0000}";
                string file = Path.Combine(directory, id + ".json");
                outcome.File = file;
                for (int attempt = 0; attempt < MaxAttempts; attempt++)
                {
                    outcome.Attempts = attempt + 1;
                    ulong seed = AttemptSeed(slot.Number, attempt);
                    GenLevel level = slot.Build(new GenRandom(seed));
                    if (level == null) continue;
                    level.Id = id;
                    level.Number = slot.Number;
                    level.Difficulty = slot.Difficulty;
                    level.KindSeed = (uint)(slot.Number * 7919 + 101);
                    level.GeneratorSeed = seed;
                    level.Notes = slot.Description;
                    string json = LevelJsonWriter.Write(level, 1);
                    if (!Accept(json, id, slot, botGames, out double win)) continue;
                    outcome.Found = true;
                    outcome.WinRate = win;
                    outcome.Action = WriteFile(file, level, json, force);
                    break;
                }
                log?.Invoke($"слот {slot.Number:00} ({slot.Description}): " +
                            (outcome.Found
                                ? $"найден с попытки {outcome.Attempts}, бот {outcome.WinRate:P1}, файл {outcome.Action}"
                                : $"НЕ НАЙДЕН за {MaxAttempts} попыток"));
            }
            return outcomes;
        }

        /// <summary>Быстрая проверка кандидата тем же кодом, что и валидатор: Core, солвер, cannotLose, бот.</summary>
        private static bool Accept(string json, string id, LevelSlot slot, int botGames, out double win)
        {
            win = 0;
            LevelLoadResult load = LevelLoader.Load(json);
            if (!load.IsLoaded) return false;
            LevelDefinition level = load.Level;
            var board = new Board(level);
            if (board.Width > 16 || board.Height > 20) return false;
            if (!level.CannotLose || !level.SatisfiesCannotLoseLemma)
            {
                if (level.CannotLose)
                {
                    ExploreResult proof = LevelSolver.Explore(board, LevelSolver.DefaultProofLimit, true);
                    if (!proof.ProvesCannotLose || !proof.ExactKeys) return false;
                }
                else if (!LevelSolver.FindSolution(board).IsSolved) return false;
            }
            BotRunResult bot = new AveragePlayerBot(board).Run(id, botGames);
            win = bot.WinRate;
            return win >= slot.MinWin - 1e-9 && win <= slot.MaxWin + 1e-9;
        }

        private static string WriteFile(string file, GenLevel level, string json, bool force)
        {
            if (!File.Exists(file))
            {
                File.WriteAllText(file, json);
                return "written";
            }
            string old = File.ReadAllText(file);
            if (!JsonParser.TryParse(old, out JsonNode oldRoot, out _) || oldRoot.Kind != JsonKind.Object)
            {
                if (!force) return "kept";
                File.WriteAllText(file, json);
                return "written";
            }
            int oldRevision = oldRoot.Get("revision") != null ? (int)oldRoot.Get("revision").NumberValue : 1;
            string sameRevision = LevelJsonWriter.Write(level, oldRevision);
            JsonParser.TryParse(sameRevision, out JsonNode newRoot, out _);
            if (CompactJson.Write(newRoot) == CompactJson.Write(oldRoot))
            {
                if (old != sameRevision) File.WriteAllText(file, sameRevision); // поменялось только editor/$schema
                return "unchanged";
            }
            if (!force) return "kept";
            File.WriteAllText(file, LevelJsonWriter.Write(level, oldRevision + 1));
            return $"written (revision {oldRevision + 1})";
        }
    }
}
