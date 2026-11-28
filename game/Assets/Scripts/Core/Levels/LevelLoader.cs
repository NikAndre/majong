using System.Collections.Generic;

namespace TileMatch.Core.Levels
{
    /// <summary>Итог загрузки уровня.</summary>
    public enum LevelLoadStatus
    {
        /// <summary>Уровень разобран и прошёл структурные проверки.</summary>
        Loaded,
        /// <summary>Клиент не поддерживает уровень (§10.3): новая schemaVersion, незнакомая механика, модификатор, цель, шаг.</summary>
        Unsupported,
        /// <summary>Уровень испорчен: формат или структурные правила §12.2.</summary>
        Invalid
    }

    public sealed class LevelLoadResult
    {
        public LevelLoadStatus Status { get; }
        /// <summary>Уровень; null, если Status не Loaded.</summary>
        public LevelDefinition Level { get; }
        public IReadOnlyList<LevelIssue> Issues { get; }

        public LevelLoadResult(LevelLoadStatus status, LevelDefinition level, IReadOnlyList<LevelIssue> issues)
        {
            Status = status;
            Level = level;
            Issues = issues;
        }

        public bool IsLoaded => Status == LevelLoadStatus.Loaded;

        public override string ToString()
        {
            var sb = new System.Text.StringBuilder();
            sb.Append(Status);
            for (int i = 0; i < Issues.Count; i++) sb.Append("\n  ").Append(Issues[i]);
            return sb.ToString();
        }
    }

    /// <summary>
    /// Загрузка уровня: разбор (§10.3) и структурные проверки §12.2, пп. 1–4, 10–14.
    /// Одна точка входа для игры, редактора и солвера. Не горячий путь.
    /// </summary>
    public static class LevelLoader
    {
        public static LevelLoadResult Load(string json)
        {
            var issues = new List<LevelIssue>();
            LevelDefinition level = LevelParser.Parse(json, issues);
            if (level != null) LevelStructureValidator.Validate(level, issues);

            if (issues.Count == 0) return new LevelLoadResult(LevelLoadStatus.Loaded, level, issues);

            LevelLoadStatus status = LevelLoadStatus.Invalid;
            for (int i = 0; i < issues.Count; i++)
            {
                if (issues[i].IsUnsupported)
                {
                    status = LevelLoadStatus.Unsupported;
                    break;
                }
            }
            return new LevelLoadResult(status, null, issues);
        }
    }
}
