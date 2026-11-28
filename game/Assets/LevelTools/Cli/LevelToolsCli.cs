using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using TileMatch.LevelTools.Generator;
using TileMatch.LevelTools.Solver;
using TileMatch.LevelTools.Validation;
using UnityEditor;
using UnityEngine;

namespace TileMatch.LevelTools.Cli
{
    /// <summary>
    /// Точки входа для batchmode (-executeMethod). Пути в аргументах — от корня репозитория.
    ///
    /// Валидатор + солвер + бот по папке → levels.csv; код выхода 1, если есть невалидные или нерешаемые уровни:
    ///   Unity.exe -batchmode -quit -projectPath game -executeMethod TileMatch.LevelTools.Cli.LevelToolsCli.Validate
    ///     -logFile ../reports/levels/solver.log -- [--levels game/Assets/Levels] [--csv reports/levels/levels.csv]
    ///     [--games 1000] [--release]
    /// Генерация набора прототипа в game/Assets/Levels/Main (существующие отличающиеся файлы — только с --force):
    ///   ... -executeMethod TileMatch.LevelTools.Cli.LevelToolsCli.Generate -- [--out game/Assets/Levels/Main] [--force]
    /// Сверка с отчётом QA по примерам docs/specs/examples:
    ///   ... -executeMethod TileMatch.LevelTools.Cli.LevelToolsCli.CheckExamples
    /// </summary>
    public static class LevelToolsCli
    {
        public const string LogPrefix = "[LevelTools] ";

        public static string RepoRoot => Path.GetFullPath(Path.Combine(Application.dataPath, "..", ".."));

        // ------------------------------------------------------------------ batchmode

        public static void Validate()
        {
            int code;
            try
            {
                Dictionary<string, string> args = ParseArgs();
                code = RunValidation(
                    Resolve(Get(args, "levels", "game/Assets/Levels")),
                    Resolve(Get(args, "csv", "reports/levels/levels.csv")),
                    int.Parse(Get(args, "games", AveragePlayerBot.DefaultGames.ToString())),
                    args.ContainsKey("release"),
                    Log);
            }
            catch (Exception e)
            {
                Log("ошибка: " + e);
                code = 3;
            }
            EditorApplication.Exit(code);
        }

        public static void Generate()
        {
            int code;
            try
            {
                Dictionary<string, string> args = ParseArgs();
                List<SlotOutcome> outcomes = PrototypeSet.Generate(
                    Resolve(Get(args, "out", "game/Assets/Levels/Main")), args.ContainsKey("force"), Log);
                code = outcomes.TrueForAll(o => o.Found) ? 0 : 1;
            }
            catch (Exception e)
            {
                Log("ошибка: " + e);
                code = 3;
            }
            EditorApplication.Exit(code);
        }

        public static void CheckExamples()
        {
            int code;
            try
            {
                code = RunExamples(Path.Combine(RepoRoot, "docs", "specs", "examples"), Log);
            }
            catch (Exception e)
            {
                Log("ошибка: " + e);
                code = 3;
            }
            EditorApplication.Exit(code);
        }

        // ------------------------------------------------------------------ общая логика (и для меню)

        /// <summary>Валидатор и солвер по всем *.json в папке (рекурсивно), проверки набора, levels.csv.</summary>
        public static int RunValidation(string levelsDir, string csvPath, int games, bool release, Action<string> log)
        {
            var files = new List<string>(Directory.GetFiles(levelsDir, "*.json", SearchOption.AllDirectories));
            files.Sort(StringComparer.Ordinal);
            log($"валидация {files.Count} файлов из {levelsDir}, бот {AveragePlayerBot.Version} × {games}");

            var options = new ValidatorOptions { BotGames = games };
            var reports = new List<LevelReport>();
            foreach (string file in files)
            {
                var sw = Stopwatch.StartNew();
                LevelReport r = LevelValidator.Validate(file, File.ReadAllText(file), options);
                reports.Add(r);
                log(Summary(r) + $" ({sw.ElapsedMilliseconds} мс)");
                foreach (var issue in r.CoreIssues) log("    ERROR Core " + issue);
                foreach (ToolIssue issue in r.ToolIssues) log("    " + issue);
            }

            Dictionary<string, PublishedLevel> published = LevelsCsv.ReadPublished(csvPath);
            List<SetIssue> setIssues = LevelSetValidator.Validate(reports, published, release);
            foreach (SetIssue issue in setIssues) log("набор: " + issue);

            bool revisionErrors = setIssues.Exists(i => i.IsError && i.Rule == "22");
            if (revisionErrors)
                log($"levels.csv НЕ перезаписан: есть ошибки п. 22 (содержимое изменилось без нового revision)");
            else
            {
                LevelsCsv.Write(csvPath, reports);
                log($"записано {reports.Count} строк в {csvPath}");
            }

            int invalid = reports.FindAll(r => r.HasErrors).Count;
            int unsolved = reports.FindAll(r => r.Level != null && !r.IsSolved).Count;
            int setErrors = setIssues.FindAll(i => i.IsError).Count;
            log($"итог: уровней {reports.Count}, невалидных {invalid}, нерешаемых {unsolved}, ошибок набора {setErrors}, " +
                $"предупреждений набора {setIssues.Count - setErrors}");
            return invalid + unsolved + setErrors > 0 ? 1 : 0;
        }

        /// <summary>Сверка с отчётом QA от 28.11: 01 — 512 состояний без проигрышей, 04 — без тупиков, все решаемы.</summary>
        public static int RunExamples(string examplesDir, Action<string> log)
        {
            int failures = 0;
            var files = new List<string>(Directory.GetFiles(examplesDir, "*.json"));
            files.Sort(StringComparer.Ordinal);
            foreach (string file in files)
            {
                string name = Path.GetFileName(file);
                LevelReport r = LevelValidator.Validate(file, File.ReadAllText(file), new ValidatorOptions());
                log(name + ": " + Summary(r));
                foreach (var issue in r.CoreIssues) log("    ERROR Core " + issue);
                foreach (ToolIssue issue in r.ToolIssues) log("    " + issue);
                if (r.HasErrors || !r.IsSolved) failures++;
                if (r.Board == null) continue;

                var sw = Stopwatch.StartNew();
                ExploreResult all = LevelSolver.Explore(r.Board, 20_000_000, false, true);
                int neverAccessible = 0;
                for (int t = 0; t < r.Board.TileCount; t++)
                {
                    if (!all.TileEverAccessible[t]) neverAccessible++;
                }
                log($"    полный перебор: {(all.Complete ? "завершён" : "упёрся в лимит")}, состояний {all.States}, " +
                    $"побед {all.WonStates}, переполнений {all.OverflowStates}, тупиков {all.DeadlockStates}, " +
                    $"ни разу не доступных плиток {neverAccessible}, ключи {(all.ExactKeys ? "точные" : "хеш")} " +
                    $"({sw.ElapsedMilliseconds} мс)");

                if (name.StartsWith("01"))
                {
                    bool ok = all.Complete && all.States == 512 && all.LossStates == 0 && r.ProofKind == CannotLoseProof.Lemma;
                    log($"    сверка с QA (01: лемма, 512 состояний, 0 проигрышей): {(ok ? "совпадает" : "НЕ СОВПАДАЕТ")}");
                    if (!ok) failures++;
                }
                if (name.StartsWith("04"))
                {
                    bool ok = all.Complete && all.DeadlockStates == 0 && r.IsSolved && neverAccessible == 0;
                    log($"    сверка с QA (04: решаем, 0 тупиков, все плитки достижимы; у QA 485 316 состояний): " +
                        $"{(ok ? "совпадает" : "НЕ СОВПАДАЕТ")}, состояний {all.States}");
                    if (!ok) failures++;
                }
            }
            log($"примеры: {files.Count}, расхождений и ошибок {failures}");
            return failures > 0 ? 1 : 0;
        }

        private static string Summary(LevelReport r)
        {
            string solve = r.Solve == null ? "—" : $"{r.Solve.Status} ({r.Solve.States} сост.)";
            string bot = r.Bot == null ? "—" : $"{100.0 * r.Bot.WinRate:0.0}% ({r.Bot.Wins}/{r.Bot.Games})";
            string proof = r.ProofKind == CannotLoseProof.None ? "" :
                $", cannotLose: {r.ProofKind}{(r.Proof != null ? $" ({r.Proof.States} сост.)" : "")}";
            string shape = r.Board == null ? "" : $", {r.Board.TileCount} пл., {r.Board.LayerCount} сл., {r.Level.Kinds.Count} видов";
            string diff = r.Level == null ? "" : $", {r.Level.Difficulty.ToString().ToLowerInvariant()}";
            return $"{r.Id ?? Path.GetFileName(r.Path)}{diff}{shape}: {(r.HasErrors ? "НЕВАЛИДЕН" : "ок")}, " +
                   $"солвер {solve}, бот {bot}{proof}";
        }

        private static void Log(string message) => UnityEngine.Debug.Log(LogPrefix + message);

        private static string Resolve(string path) => Path.IsPathRooted(path) ? path : Path.GetFullPath(Path.Combine(RepoRoot, path));

        private static string Get(Dictionary<string, string> args, string key, string fallback) =>
            args.TryGetValue(key, out string v) && !string.IsNullOrEmpty(v) ? v : fallback;

        /// <summary>Аргументы после «--»: «--key value» или флаг «--key».</summary>
        private static Dictionary<string, string> ParseArgs()
        {
            string[] all = Environment.GetCommandLineArgs();
            var result = new Dictionary<string, string>();
            int start = Array.IndexOf(all, "--");
            if (start < 0) return result;
            for (int i = start + 1; i < all.Length; i++)
            {
                if (!all[i].StartsWith("--")) continue;
                string key = all[i].Substring(2);
                string value = i + 1 < all.Length && !all[i + 1].StartsWith("--") ? all[++i] : "";
                result[key] = value;
            }
            return result;
        }
    }

    /// <summary>Простое меню редактора: то же, что CLI, без выхода из Unity.</summary>
    public static class LevelToolsMenu
    {
        [MenuItem("Tools/Tile Match/Validate Levels (bot × 1000)")]
        public static void ValidateLevels()
        {
            string root = LevelToolsCli.RepoRoot;
            int code = LevelToolsCli.RunValidation(Path.Combine(root, "game", "Assets", "Levels"),
                Path.Combine(root, "reports", "levels", "levels.csv"), AveragePlayerBot.DefaultGames, false,
                m => UnityEngine.Debug.Log(LevelToolsCli.LogPrefix + m));
            EditorUtility.DisplayDialog("Tile Match", code == 0 ? "Все уровни валидны и решаемы." : "Есть ошибки — см. Console.", "OK");
        }

        [MenuItem("Tools/Tile Match/Check Spec Examples")]
        public static void CheckExamples()
        {
            LevelToolsCli.RunExamples(Path.Combine(LevelToolsCli.RepoRoot, "docs", "specs", "examples"),
                m => UnityEngine.Debug.Log(LevelToolsCli.LogPrefix + m));
        }
    }
}
