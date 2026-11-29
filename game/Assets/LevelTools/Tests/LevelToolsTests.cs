using System.Collections.Generic;
using System.IO;
using System.Text;
using NUnit.Framework;
using TileMatch.Core.Levels;
using TileMatch.Core.Rules;
using TileMatch.LevelTools.Generator;
using TileMatch.LevelTools.Solver;
using TileMatch.LevelTools.Validation;

namespace TileMatch.LevelTools.Tests
{
    public class LevelToolsTests
    {
        private static string RepoRoot => Path.GetFullPath(Path.Combine(UnityEngine.Application.dataPath, "..", ".."));
        private static string Example(string name) => File.ReadAllText(Path.Combine(RepoRoot, "docs", "specs", "examples", name));

        /// <summary>Уровень из списка (x, y, z, kind); плитки сортируются канонически.</summary>
        private static string MakeLevel(int kinds, IEnumerable<(int x, int y, int z, int k)> tiles, bool cannotLose = false,
            string difficulty = "medium")
        {
            var list = new List<(int x, int y, int z, int k)>(tiles);
            list.Sort((a, b) => a.z != b.z ? a.z.CompareTo(b.z) : a.y != b.y ? a.y.CompareTo(b.y) : a.x.CompareTo(b.x));
            var sb = new StringBuilder();
            sb.Append("{\"schemaVersion\":1,\"id\":\"test-0001\",\"revision\":1,\"number\":1,\"difficulty\":\"")
                .Append(difficulty).Append('"');
            if (cannotLose) sb.Append(",\"cannotLose\":true");
            sb.Append(",\"kinds\":{\"count\":").Append(kinds).Append(",\"seed\":1},\"tiles\":[");
            for (int i = 0; i < list.Count; i++)
            {
                if (i > 0) sb.Append(',');
                sb.Append($"{{\"x\":{list[i].x},\"y\":{list[i].y},\"z\":{list[i].z},\"kind\":{list[i].k}}}");
            }
            sb.Append("]}");
            return sb.ToString();
        }

        private static Board LoadBoard(string json)
        {
            LevelLoadResult r = LevelLoader.Load(json);
            Assert.IsTrue(r.IsLoaded, r.ToString());
            return new Board(r.Level);
        }

        [Test]
        public void Example01_FullSearch_512StatesNoLosses()
        {
            ExploreResult r = LevelSolver.Explore(LoadBoard(Example("01-tutorial-basics.json")));
            Assert.IsTrue(r.Complete);
            Assert.AreEqual(512, r.States);
            Assert.AreEqual(0, r.LossStates);
            Assert.IsTrue(r.ProvesCannotLose);
        }

        [Test]
        public void Example04_SolvableAndNoDeadlocks()
        {
            Board board = LoadBoard(Example("04-order-lock.json"));
            Assert.IsTrue(LevelSolver.FindSolution(board).IsSolved);
            ExploreResult r = LevelSolver.Explore(board, 20_000_000);
            Assert.IsTrue(r.Complete);
            Assert.AreEqual(0, r.DeadlockStates);
        }

        [Test]
        public void Solver_SolutionReplaysToWin()
        {
            Board board = LoadBoard(Example("02-shape-tree-illustration.json"));
            SolveResult r = LevelSolver.FindSolution(board);
            Assert.IsTrue(r.IsSolved);
            var state = new GameState(board);
            foreach (int t in r.Solution) Assert.AreNotEqual(TapResult.Ignored, state.Tap(t));
            Assert.AreEqual(GameStatus.Won, state.Status);
        }

        /// <summary>Столбик из 7 разных видов сверху: первые 7 ходов вынуждены и переполняют лоток.</summary>
        [Test]
        public void Solver_ForcedSevenKinds_Unsolvable()
        {
            var tiles = new List<(int, int, int, int)>();
            for (int i = 0; i < 7; i++) tiles.Add((1, 1, 14 - i, i)); // z 14..8, сверху вид 0
            (int x, int y)[] under = { (0, 0), (2, 0), (0, 2), (2, 2) };
            int placed = 0;
            for (int z = 0; z < 4 && placed < 14; z++)
                foreach ((int x, int y) in under)
                {
                    if (placed >= 14) break;
                    tiles.Add((x, y, z, placed / 2));
                    placed++;
                }
            SolveResult r = LevelSolver.FindSolution(LoadBoard(MakeLevel(7, tiles)));
            Assert.AreEqual(SolveStatus.Unsolvable, r.Status);
        }

        [Test]
        public void Validator_CannotLoseWithoutProof_IsError()
        {
            // 4 вида по 3, всё открыто: 2+2+2+1 = 7 → переполнение возможно.
            var tiles = new List<(int, int, int, int)>();
            for (int i = 0; i < 12; i++) tiles.Add((2 * (i % 4), 2 * (i / 4), 0, i % 4));
            LevelReport r = LevelValidator.Validate("t", MakeLevel(4, tiles, true, "easy"), new ValidatorOptions { BotGames = 0 });
            Assert.AreEqual(CannotLoseProof.NotProven, r.ProofKind);
            Assert.IsTrue(r.HasErrors);
            Assert.IsTrue(r.ToolIssues.Exists(i => i.Rule == "9" && i.IsError));
        }

        [Test]
        public void Validator_KindCountBelow8_IsErrorForRegularLevel()
        {
            var tiles = new List<(int, int, int, int)>();
            for (int i = 0; i < 9; i++) tiles.Add((2 * (i % 3), 2 * (i / 3), 0, i % 3));
            LevelReport r = LevelValidator.Validate("t", MakeLevel(3, tiles), new ValidatorOptions { BotGames = 0 });
            Assert.IsTrue(r.ToolIssues.Exists(i => i.Rule == "5" && i.IsError));
        }

        [Test]
        public void Validator_ReservedMechanic_ReportsNotImplemented()
        {
            string json = Example("01-tutorial-basics.json").Replace("\"cannotLose\": true,", "\"cannotLose\": true, \"requires\": [\"bomb\"],");
            LevelReport r = LevelValidator.Validate("t", json, new ValidatorOptions { BotGames = 0 });
            Assert.IsTrue(r.ToolIssues.Exists(i => i.Rule == "15" && i.IsError));
        }

        [Test]
        public void Validator_ComboTutorialWithComboOff_IsError()
        {
            string json = Example("01-tutorial-basics.json").Replace("\"topic\": \"basics\"", "\"topic\": \"combo\"");
            LevelReport r = LevelValidator.Validate("t", json, new ValidatorOptions { BotGames = 0 });
            Assert.IsTrue(r.ToolIssues.Exists(i => i.Rule == "P2-3" && i.IsError));
        }

        [Test]
        public void Bot_IsDeterministicBySeed()
        {
            Board board = LoadBoard(Example("02-shape-tree-illustration.json"));
            BotRunResult a = new AveragePlayerBot(board).Run("ny-012", 200);
            BotRunResult b = new AveragePlayerBot(board).Run("ny-012", 200);
            Assert.AreEqual(a.Wins, b.Wins);
            Assert.AreEqual(a.OverflowLosses, b.OverflowLosses);
        }

        [Test]
        public void RandomBot_DeterministicAndNeverLosesCannotLose()
        {
            Board tree = LoadBoard(Example("02-shape-tree-illustration.json"));
            BotRunResult a = new RandomBot(tree).Run("ny-012", 300);
            BotRunResult b = new RandomBot(tree).Run("ny-012", 300);
            Assert.AreEqual(a.Wins, b.Wins);
            Assert.AreEqual(300, new RandomBot(LoadBoard(Example("01-tutorial-basics.json"))).Run("ny-001", 300).Wins);
        }

        [Test]
        public void Bot_NeverLosesCannotLoseExample()
        {
            BotRunResult r = new AveragePlayerBot(LoadBoard(Example("01-tutorial-basics.json"))).Run("ny-001", 300);
            Assert.AreEqual(300, r.Wins);
        }

        [Test]
        public void Towers_ProvedBySearch()
        {
            for (int seed = 0; seed < 5; seed++)
            {
                var level = new GenLevel { Id = "test-0001", Number = 1, CannotLose = true, KindCount = 6, Difficulty = "easy" };
                level.Tiles.AddRange(TowerBuilder.Build(new[] { 3, 3, 3 }, 6, new GenRandom((ulong)seed)));
                LevelLoadResult load = LevelLoader.Load(LevelJsonWriter.Write(level, 1));
                if (!load.IsLoaded) continue; // редкий случай: вид выпал из набора — генератор такой отбрасывает
                ExploreResult r = LevelSolver.Explore(new Board(load.Level));
                Assert.IsTrue(r.ProvesCannotLose, $"seed {seed}: {r.States} состояний, проигрышей {r.LossStates}");
            }
        }

        [Test]
        public void KindAssigner_LevelsAreSolvable()
        {
            var p = new RegularParams { MinKinds = 10, MaxKinds = 10, MinTiles = 60, MaxTiles = 90, MinLayers = 3, MaxLayers = 4, MinOpen = 3, MaxOpen = 3 };
            int checkedCount = 0;
            for (int seed = 0; seed < 40 && checkedCount < 5; seed++)
            {
                GenLevel level = PrototypeSet.BuildRegular(p, new GenRandom((ulong)seed));
                if (level == null) continue;
                level.Id = "test-0001";
                level.Number = 1;
                level.Difficulty = "medium";
                LevelLoadResult load = LevelLoader.Load(LevelJsonWriter.Write(level, 1));
                Assert.IsTrue(load.IsLoaded, load.ToString());
                Assert.IsTrue(LevelSolver.FindSolution(new Board(load.Level)).IsSolved);
                checkedCount++;
            }
            Assert.Greater(checkedCount, 0);
        }

        [Test]
        public void TreeSilhouette_FitsSoftBoundsAndLoads()
        {
            var level = new GenLevel { Id = "test-0001", Number = 1, KindCount = 8, Difficulty = "medium" };
            var rng = new GenRandom(7);
            level.Tiles.AddRange(LayoutGenerator.Build(LayoutGenerator.Footprint(Silhouette.Tree, 3, 0), 3, 0.6, rng));
            Assert.IsTrue(KindAssigner.Assign(level.Tiles, 8, 2, 0.4, rng));
            LevelLoadResult load = LevelLoader.Load(LevelJsonWriter.Write(level, 1));
            Assert.IsTrue(load.IsLoaded, load.ToString());
            var board = new Board(load.Level);
            Assert.LessOrEqual(board.Width, 16);
            Assert.LessOrEqual(board.Height, 20);
        }

        [Test]
        public void SetValidator_GapAndSawAndComboIntroduction()
        {
            var reports = new List<LevelReport>();
            string[] diffs = { "easy", "easy", "hard" };
            for (int i = 0; i < 3; i++)
            {
                int number = i == 2 ? 4 : i + 1; // пропуск номера 3
                var tiles = new List<(int, int, int, int)>();
                for (int t = 0; t < 24; t++) tiles.Add((2 * (t % 6), 2 * (t / 6), 0, t % 8));
                string json = MakeLevel(8, tiles, i == 0, diffs[i]).Replace("\"id\":\"test-0001\"", $"\"id\":\"test-000{number}\"")
                    .Replace("\"number\":1", $"\"number\":{number}");
                reports.Add(LevelValidator.Validate("t" + i, json, new ValidatorOptions { BotGames = 0 }));
            }
            List<SetIssue> issues = LevelSetValidator.Validate(reports, null, false);
            Assert.IsTrue(issues.Exists(i => i.Rule == "18" && i.IsError), "пропуск номера");
            Assert.IsTrue(issues.Exists(i => i.Rule == "19" && i.IsError), "cannotLose у неучебного уровня");
            Assert.IsTrue(issues.Exists(i => i.Rule == "21" && i.IsError), "комбо включено без обучающего уровня");
        }

        /// <summary>5–7 видов — только у 3 уровней сразу после обучения (без обучения в наборе — номера 1–3).</summary>
        [Test]
        public void SetValidator_RampUpKinds_OnlyRightAfterTutorials()
        {
            var reports = new List<LevelReport>();
            for (int number = 1; number <= 5; number++)
            {
                var tiles = new List<(int, int, int, int)>();
                for (int t = 0; t < 15; t++) tiles.Add((2 * (t % 5), 2 * (t / 5), 0, t % 5));
                string json = MakeLevel(5, tiles, false, "easy").Replace("\"id\":\"test-0001\"", $"\"id\":\"test-000{number}\"")
                    .Replace("\"number\":1", $"\"number\":{number}");
                LevelReport r = LevelValidator.Validate("t" + number, json, new ValidatorOptions { BotGames = 0 });
                Assert.IsFalse(r.ToolIssues.Exists(i => i.Rule == "5"), "5 видов уровень сам по себе не отклоняет");
                reports.Add(r);
            }
            List<SetIssue> issues = LevelSetValidator.Validate(reports, null, false);
            Assert.IsFalse(issues.Exists(i => i.Rule == "5" && (i.Subject == "test-0002" || i.Subject == "test-0003")));
            Assert.IsTrue(issues.Exists(i => i.Rule == "5" && i.IsError && i.Subject == "test-0004"));
            Assert.IsTrue(issues.Exists(i => i.Rule == "5" && i.IsError && i.Subject == "test-0005"));
        }

        [Test]
        public void SetValidator_RevisionNotBumped_IsError()
        {
            LevelReport r = LevelValidator.Validate("t", Example("01-tutorial-basics.json"), new ValidatorOptions { BotGames = 0 });
            var published = new Dictionary<string, PublishedLevel> { { "ny-001", new PublishedLevel(1, "0000000000000000") } };
            List<SetIssue> issues = LevelSetValidator.Validate(new List<LevelReport> { r }, published, false);
            Assert.IsTrue(issues.Exists(i => i.Rule == "22" && i.IsError));
        }

        [Test]
        public void CompactJson_HashIgnoresSchemaAndEditor()
        {
            string a = Example("02-shape-tree-illustration.json");
            string b = a.Replace("\"name\": \"manual\"", "\"name\": \"other\"").Replace("../level.schema.json", "x.json");
            LevelReport ra = LevelValidator.Validate("a", a, new ValidatorOptions { BotGames = 0 });
            LevelReport rb = LevelValidator.Validate("b", b, new ValidatorOptions { BotGames = 0 });
            Assert.AreEqual(ra.ContentHash, rb.ContentHash);
            Assert.Less(ra.CompactBytes, 16 * 1024);
        }

        /// <summary>Регрессия: все уровни в game/Assets/Levels проходят валидатор и солвер (без бота — быстро).</summary>
        [Test]
        public void AllLevelsInRepository_AreValidAndSolvable()
        {
            string dir = Path.Combine(UnityEngine.Application.dataPath, "Levels");
            if (!Directory.Exists(dir)) Assert.Ignore("папки Levels нет");
            var reports = new List<LevelReport>();
            foreach (string file in Directory.GetFiles(dir, "*.json", SearchOption.AllDirectories))
            {
                LevelReport r = LevelValidator.Validate(file, File.ReadAllText(file), new ValidatorOptions { BotGames = 0 });
                Assert.IsFalse(r.HasErrors, file + ": " + string.Join("; ", r.ToolIssues) + string.Join("; ", r.CoreIssues));
                Assert.IsTrue(r.IsSolved, file);
                reports.Add(r);
            }
            List<SetIssue> set = LevelSetValidator.Validate(reports, null, false);
            Assert.IsFalse(set.Exists(i => i.IsError), string.Join("; ", set));
        }
    }
}
