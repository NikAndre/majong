using System.Collections.Generic;
using TileMatch.Core.Json;
using TileMatch.Core.Levels;
using TileMatch.Core.Rules;
using TileMatch.LevelTools.Solver;

namespace TileMatch.LevelTools.Validation
{
    public sealed class ValidatorOptions
    {
        /// <summary>Партий бота на уровень (0 — бот не запускается).</summary>
        public int BotGames = AveragePlayerBot.DefaultGames;
        public int SolveLimit = LevelSolver.DefaultSolveLimit;
        public int ProofLimit = LevelSolver.DefaultProofLimit;
        /// <summary>Мягкие пределы поля (§3.4).</summary>
        public int MaxWidth = 16;
        public int MaxHeight = 20;
        /// <summary>Лимит компактного размера (§11, §12.2, п. 16).</summary>
        public int MaxCompactBytes = 16 * 1024;
        /// <summary>Потолок % побед случайного бота вне обучения (решение владельца 28.11, level-tools.md §3a).</summary>
        public const double MaxRandomWinRate = 0.70;
    }

    /// <summary>
    /// Валидатор редактора для одного уровня: структурные пункты §12.2 (1–4, 10–14) берёт из Core
    /// (<see cref="LevelParser"/> + <see cref="LevelStructureValidator"/>), сам проверяет пп. 5–9, 15–17
    /// и правила P2-3 из отчёта QA (обучение combo и boosters). Набор целиком — <see cref="LevelSetValidator"/>.
    /// </summary>
    public static class LevelValidator
    {
        private static readonly string[] ReservedMechanics = { "bomb", "glue", "sideStack" };
        private static readonly string[] ReservedTopFields = { "links", "sideStacks" };

        public static LevelReport Validate(string path, string json, ValidatorOptions options = null)
        {
            options = options ?? new ValidatorOptions();
            var report = new LevelReport { Path = path };

            // Сырой JSON: id и номер для проверок набора, хеш и размер, зарезервированные механики.
            JsonNode root = null;
            if (JsonParser.TryParse(json, out JsonNode parsed, out _) && parsed.Kind == JsonKind.Object) root = parsed;
            if (root != null) ReadRaw(root, report, options);

            // Core: разбор + §12.2, пп. 1–4, 10–14.
            LevelDefinition level = LevelParser.Parse(json, report.CoreIssues);
            if (level != null) LevelStructureValidator.Validate(level, report.CoreIssues);
            if (level == null || report.CoreIssues.Count > 0) return report;

            report.Level = level;
            report.Id = level.Id;
            report.Number = level.Number;
            report.Revision = level.Revision;
            report.Sequence = level.Pack ?? "Main";
            report.ComboEnabled = level.ComboEnabled;
            var board = new Board(level);
            report.Board = board;

            CheckKindCount(level, report);          // п. 5
            CheckBounds(board, report, options);    // п. 6
            CheckShape(level, report);              // п. 17
            CheckTutorialTopics(level, report);     // P2-3

            // п. 7: решаемость.
            report.Solve = LevelSolver.FindSolution(board, options.SolveLimit);
            if (report.Solve.Status == SolveStatus.Unsolvable)
                report.Error("7", $"уровень нерешаем: перебор исчерпан, {report.Solve.States} состояний");
            else if (report.Solve.Status == SolveStatus.LimitReached)
                report.Error("7", $"решение не найдено за лимит {options.SolveLimit} состояний — считается нерешаемым");

            // п. 8: для order каждая плитка может стать доступной (для clearBoard следует из п. 7).
            if (level.Goal.Type == GoalType.Order) CheckOrderReachability(board, report, options);

            // п. 9: cannotLose.
            CheckCannotLose(level, board, report, options);

            if (options.BotGames > 0)
            {
                report.Bot = new AveragePlayerBot(board).Run(level.Id, options.BotGames);
                report.RandomBot = new RandomBot(board).Run(level.Id, options.BotGames);
                FlagSuspicious(level, report);
            }
            return report;
        }

        private static void ReadRaw(JsonNode root, LevelReport report, ValidatorOptions options)
        {
            JsonNode id = root.Get("id");
            if (id != null && id.Kind == JsonKind.String) report.Id = id.StringValue;
            JsonNode number = root.Get("number");
            if (number != null && number.IsInteger) report.Number = (int)number.NumberValue;
            JsonNode revision = root.Get("revision");
            if (revision != null && revision.IsInteger) report.Revision = (int)revision.NumberValue;
            JsonNode pack = root.Get("pack");
            report.Sequence = pack != null && pack.Kind == JsonKind.String ? pack.StringValue : "Main";

            string compact = CompactJson.Write(root);
            report.CompactBytes = CompactJson.Utf8Size(compact);
            report.ContentHash = CompactJson.ContentHash(compact);
            if (report.CompactBytes > options.MaxCompactBytes)
                report.Error("16", $"компактный размер {report.CompactBytes} Б > {options.MaxCompactBytes} Б");

            // п. 15: зарезервированные механики.
            JsonNode requires = root.Get("requires");
            if (requires != null && requires.Kind == JsonKind.Array)
            {
                for (int i = 0; i < requires.Items.Count; i++)
                {
                    JsonNode item = requires.Items[i];
                    if (item.Kind != JsonKind.String) continue;
                    report.RequiresIds.Add(item.StringValue);
                    if (System.Array.IndexOf(ReservedMechanics, item.StringValue) >= 0)
                        report.Error("15", $"механика {item.StringValue} не реализована (§9)");
                }
            }
            for (int i = 0; i < ReservedTopFields.Length; i++)
            {
                if (root.Get(ReservedTopFields[i]) != null)
                    report.Error("15", $"поле {ReservedTopFields[i]} зарезервировано, механика не реализована (§9)");
            }
            JsonNode tiles = root.Get("tiles");
            if (tiles != null && tiles.Kind == JsonKind.Array)
            {
                for (int i = 0; i < tiles.Items.Count; i++)
                {
                    JsonNode mods = tiles.Items[i].Get("mods");
                    if (mods != null && mods.Get("bomb") != null)
                        report.Error("15", $"tiles[{i}].mods.bomb: механика не реализована (§9)");
                }
            }
        }

        /// <summary>Нижняя граница видов для уровней разгона (§12.2, п. 5, решение владельца 29.11).</summary>
        public const int RampUpMinKinds = 5;

        private static void CheckKindCount(LevelDefinition level, LevelReport report)
        {
            int count = level.Kinds.Count;
            bool exempt = level.Tutorial != null || level.CannotLose;
            // 5–7 видов допустимы только уровням разгона — их положение проверяет LevelSetValidator.
            if (!exempt && (count < RampUpMinKinds || count > 15))
                report.Error("5", $"kinds.count = {count}, нужно 8–15 (5–7 — только уровни разгона после обучения; меньше — tutorial или cannotLose)");
        }

        private static void CheckBounds(Board board, LevelReport report, ValidatorOptions options)
        {
            if (board.Width > options.MaxWidth || board.Height > options.MaxHeight)
                report.Error("6", $"габарит {board.Width}×{board.Height} полуплиток > {options.MaxWidth}×{options.MaxHeight}");
        }

        private static void CheckShape(LevelDefinition level, LevelReport report)
        {
            if (level.Shape != null && level.Pack == null)
                report.Warn("17", $"shape \"{level.Shape}\" задан без pack (§8.2)");
        }

        /// <summary>P2-3 из отчёта QA: обучение combo — при включённом комбо; обучение boosters — с шагами-бустерами.</summary>
        private static void CheckTutorialTopics(LevelDefinition level, LevelReport report)
        {
            TutorialDefinition tutorial = level.Tutorial;
            if (tutorial == null) return;
            if (tutorial.Topic == "combo" && !level.ComboEnabled)
                report.Error("P2-3", "tutorial.topic = combo, а combo.enabled = false");
            if (tutorial.Topic == "boosters")
            {
                bool any = false;
                for (int i = 0; i < tutorial.Steps.Count; i++)
                {
                    if (!tutorial.Steps[i].IsTile) any = true;
                }
                if (!any) report.Error("P2-3", "tutorial.topic = boosters без шагов { \"booster\": … }");
            }
        }

        private static void CheckOrderReachability(Board board, LevelReport report, ValidatorOptions options)
        {
            ExploreResult explore = LevelSolver.Explore(board, options.ProofLimit, false, true);
            if (!explore.Complete)
            {
                report.Error("8", $"достижимость плиток не доказана: перебор упёрся в лимит {options.ProofLimit}");
                return;
            }
            for (int t = 0; t < board.TileCount; t++)
            {
                if (!explore.TileEverAccessible[t])
                    report.Error("8", $"плитка {t} не становится доступной ни в одной партии");
            }
        }

        private static void CheckCannotLose(LevelDefinition level, Board board, LevelReport report, ValidatorOptions options)
        {
            if (!level.CannotLose)
            {
                report.ProofKind = CannotLoseProof.None;
                return;
            }
            // Лемма §2.2 — то же условие, что проверяет Game (свойство Core).
            if (level.SatisfiesCannotLoseLemma)
            {
                report.ProofKind = CannotLoseProof.Lemma;
                return;
            }
            ExploreResult proof = LevelSolver.Explore(board, options.ProofLimit, true);
            report.Proof = proof;
            if (proof.ProvesCannotLose && proof.ExactKeys)
            {
                report.ProofKind = CannotLoseProof.Search;
                return;
            }
            report.ProofKind = CannotLoseProof.NotProven;
            if (proof.LossStates > 0)
                report.Error("9", $"cannotLose опровергнут: проигрыш после тапов [{string.Join(", ", proof.FirstLossPath)}]");
            else if (!proof.ExactKeys)
                report.Error("9", "cannotLose: перебор с хешированными ключами (> 128 плиток) не считается доказательством");
            else
                report.Error("9", $"cannotLose не доказан: перебор упёрся в лимит {options.ProofLimit} состояний");
        }

        /// <summary>Подозрительные % побед (скилл level-authoring): предупреждения, не ошибки.</summary>
        private static void FlagSuspicious(LevelDefinition level, LevelReport report)
        {
            double w = report.Bot.WinRate;
            if (level.Difficulty == Difficulty.Easy && w < 0.9)
                report.Warn("bot", $"easy, а бот выигрывает {w:P1} (< 90%)");
            if (level.Difficulty == Difficulty.Hard && (w > 0.6 || w < 0.1))
                report.Warn("bot", $"hard, а бот выигрывает {w:P1} (вне 10–60%)");
            if (level.CannotLose && report.Bot.Wins != report.Bot.Games)
                report.Error("9", $"cannotLose, а бот проиграл {report.Bot.Games - report.Bot.Wins} партий");
            // Решение владельца 28.11: вне обучения уровень не должен проходиться случайными тапами.
            if (level.Tutorial == null && report.RandomBot != null && report.RandomBot.WinRate > ValidatorOptions.MaxRandomWinRate)
                report.Warn("random", $"случайный бот выигрывает {report.RandomBot.WinRate:P1} (> {ValidatorOptions.MaxRandomWinRate:P0}): " +
                                      "уровень проходится тапами наугад");
            if (level.Tutorial == null && level.Difficulty == Difficulty.Easy && report.Bot.Wins == report.Bot.Games)
                report.Warn("bot", "easy вне обучения, а средний бот выигрывает 100% — думать не нужно");
        }
    }
}
