using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using TileMatch.Core.Levels;
using TileMatch.LevelTools.Solver;

namespace TileMatch.LevelTools.Validation
{
    /// <summary>
    /// reports/levels/levels.csv — колонки §14 и P2-12 из отчёта QA. Одна строка на уровень, порядок —
    /// последовательность, затем number. Разделитель — запятая, текст в кавычках при необходимости.
    /// </summary>
    public static class LevelsCsv
    {
        public static readonly string[] Columns =
        {
            "id", "sequence", "number", "revision", "contentHash", "botVersion", "botGames", "winRatePct", "randomWinRatePct",
            "difficulty", "hard", "tiles", "layers", "kinds", "requires", "tutorialTopic", "combo",
            "solver", "solverStates", "cannotLose", "cannotLoseProof", "proofStates", "valid", "errors", "warnings"
        };

        public static string Header => string.Join(",", Columns);

        public static void Write(string path, IReadOnlyList<LevelReport> reports)
        {
            var sorted = new List<LevelReport>(reports);
            sorted.Sort((a, b) =>
            {
                int c = string.CompareOrdinal(a.Sequence ?? "", b.Sequence ?? "");
                return c != 0 ? c : a.Number.CompareTo(b.Number);
            });
            var sb = new StringBuilder();
            sb.Append(Header).Append('\n');
            foreach (LevelReport r in sorted) sb.Append(Row(r)).Append('\n');
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));
        }

        private static string Row(LevelReport r)
        {
            var errors = new List<string>();
            var warnings = new List<string>();
            foreach (var issue in r.CoreIssues) errors.Add(issue.ToString());
            foreach (ToolIssue issue in r.ToolIssues) (issue.IsError ? errors : warnings).Add($"п. {issue.Rule}: {issue.Message}");

            var l = r.Level;
            var cells = new[]
            {
                r.Id ?? "",
                r.Sequence ?? "",
                I(r.Number),
                I(r.Revision),
                r.ContentHash,
                r.Bot != null ? AveragePlayerBot.Version : "",
                r.Bot != null ? I(r.Bot.Games) : "",
                r.Bot != null ? (100.0 * r.Bot.WinRate).ToString("0.0", CultureInfo.InvariantCulture) : "",
                r.RandomBot != null ? (100.0 * r.RandomBot.WinRate).ToString("0.0", CultureInfo.InvariantCulture) : "",
                l != null ? l.Difficulty.ToString().ToLowerInvariant() : "",
                l != null ? (l.Difficulty == Difficulty.Hard ? "yes" : "no") : "",
                r.Board != null ? I(r.Board.TileCount) : "",
                r.Board != null ? I(r.Board.LayerCount) : "",
                l != null ? I(l.Kinds.Count) : "",
                string.Join(";", r.RequiresIds),
                l?.Tutorial?.Topic ?? "",
                l != null ? (l.ComboEnabled ? "on" : "off") : "",
                r.Solve == null ? "" : r.Solve.Status == SolveStatus.Solved ? "solved"
                    : r.Solve.Status == SolveStatus.Unsolvable ? "unsolvable" : "limit",
                r.Solve != null ? I(r.Solve.States) : "",
                l != null ? (l.CannotLose ? "yes" : "no") : "",
                r.ProofKind.ToString().ToLowerInvariant(),
                r.Proof != null ? I(r.Proof.States) : "",
                r.HasErrors ? "no" : "yes",
                string.Join(" | ", errors),
                string.Join(" | ", warnings),
            };
            var sb = new StringBuilder();
            for (int i = 0; i < cells.Length; i++)
            {
                if (i > 0) sb.Append(',');
                sb.Append(Escape(cells[i]));
            }
            return sb.ToString();
        }

        /// <summary>Прочитать id → (revision, hash) из прошлой таблицы для §12.2, п. 22.</summary>
        public static Dictionary<string, PublishedLevel> ReadPublished(string path)
        {
            var result = new Dictionary<string, PublishedLevel>();
            if (!File.Exists(path)) return result;
            string[] lines = File.ReadAllLines(path);
            if (lines.Length == 0) return result;
            List<string> header = Split(lines[0]);
            int idCol = header.IndexOf("id"), revCol = header.IndexOf("revision"), hashCol = header.IndexOf("contentHash");
            if (idCol < 0 || revCol < 0 || hashCol < 0) return result;
            for (int i = 1; i < lines.Length; i++)
            {
                if (lines[i].Length == 0) continue;
                List<string> cells = Split(lines[i]);
                if (cells.Count <= hashCol || cells.Count <= revCol) continue;
                if (!int.TryParse(cells[revCol], NumberStyles.Integer, CultureInfo.InvariantCulture, out int rev)) continue;
                if (cells[idCol].Length == 0 || cells[hashCol].Length == 0) continue;
                result[cells[idCol]] = new PublishedLevel(rev, cells[hashCol]);
            }
            return result;
        }

        private static string I(int v) => v.ToString(CultureInfo.InvariantCulture);

        private static string Escape(string s)
        {
            if (s.IndexOfAny(new[] { ',', '"', '\n', '\r' }) < 0) return s;
            return "\"" + s.Replace("\"", "\"\"").Replace("\r", " ").Replace("\n", " ") + "\"";
        }

        private static List<string> Split(string line)
        {
            var cells = new List<string>();
            var sb = new StringBuilder();
            bool quoted = false;
            for (int i = 0; i < line.Length; i++)
            {
                char c = line[i];
                if (quoted)
                {
                    if (c == '"' && i + 1 < line.Length && line[i + 1] == '"')
                    {
                        sb.Append('"');
                        i++;
                    }
                    else if (c == '"') quoted = false;
                    else sb.Append(c);
                }
                else if (c == '"') quoted = true;
                else if (c == ',')
                {
                    cells.Add(sb.ToString());
                    sb.Clear();
                }
                else sb.Append(c);
            }
            cells.Add(sb.ToString());
            return cells;
        }
    }
}
