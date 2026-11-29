using System.Collections.Generic;
using TileMatch.Core.Levels;
using TileMatch.Core.Rules;
using TileMatch.LevelTools.Solver;

namespace TileMatch.LevelTools.Validation
{
    /// <summary>Как доказан cannotLose (§2.2, §12.2, п. 9). Колонка levels.csv (P2-12).</summary>
    public enum CannotLoseProof
    {
        /// <summary>Флага нет.</summary>
        None,
        /// <summary>Условие леммы: ≤ 3 видов, в requires только ice, hidden, order.</summary>
        Lemma,
        /// <summary>Полный перебор уложился в лимит, проигрышей нет.</summary>
        Search,
        /// <summary>Флаг стоит, но доказать не удалось — ошибка валидатора.</summary>
        NotProven
    }

    /// <summary>Проблема уровня или набора, найденная валидатором редактора (дополняет <see cref="LevelIssue"/> Core).</summary>
    public sealed class ToolIssue
    {
        /// <summary>Пункт §12.2 (или «P2-3» и т. п.).</summary>
        public string Rule { get; }
        public bool IsError { get; }
        public string Message { get; }

        public ToolIssue(string rule, bool isError, string message)
        {
            Rule = rule;
            IsError = isError;
            Message = message;
        }

        public override string ToString() => $"{(IsError ? "ERROR" : "WARN")} п. {Rule}: {Message}";
    }

    /// <summary>Всё, что валидатор и солвер узнали об одном файле уровня.</summary>
    public sealed class LevelReport
    {
        public string Path { get; internal set; }
        public string Id { get; internal set; }
        /// <summary>pack или «Main» для общей последовательности.</summary>
        public string Sequence { get; internal set; }
        public int Number { get; internal set; }
        public int Revision { get; internal set; }
        public LevelDefinition Level { get; internal set; }
        public Board Board { get; internal set; }
        public string ContentHash { get; internal set; } = "";
        public int CompactBytes { get; internal set; }

        public SolveResult Solve { get; internal set; }
        public ExploreResult Proof { get; internal set; }
        public CannotLoseProof ProofKind { get; internal set; }
        public BotRunResult Bot { get; internal set; }
        /// <summary>Случайный бот (<see cref="RandomBot"/>) на том же числе партий.</summary>
        public BotRunResult RandomBot { get; internal set; }

        public List<string> RequiresIds { get; } = new List<string>();
        public bool ComboEnabled { get; internal set; }

        public List<LevelIssue> CoreIssues { get; } = new List<LevelIssue>();
        public List<ToolIssue> ToolIssues { get; } = new List<ToolIssue>();

        public bool HasErrors
        {
            get
            {
                if (CoreIssues.Count > 0 || Level == null) return true;
                for (int i = 0; i < ToolIssues.Count; i++)
                {
                    if (ToolIssues[i].IsError) return true;
                }
                return false;
            }
        }

        public bool IsSolved => Solve != null && Solve.IsSolved;

        internal void Error(string rule, string message) => ToolIssues.Add(new ToolIssue(rule, true, message));
        internal void Warn(string rule, string message) => ToolIssues.Add(new ToolIssue(rule, false, message));
    }
}
