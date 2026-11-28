using System;
using TileMatch.Core.Rules;

namespace TileMatch.LevelTools.Solver
{
    /// <summary>Итог поиска выигрышной последовательности (§12.2, п. 7).</summary>
    public enum SolveStatus
    {
        /// <summary>Найдена выигрышная последовательность тапов.</summary>
        Solved,
        /// <summary>Перебор исчерпан без победы: уровень нерешаем.</summary>
        Unsolvable,
        /// <summary>Лимит состояний исчерпан без победы. По §12.2, п. 7 это тоже «нерешаемый».</summary>
        LimitReached
    }

    public sealed class SolveResult
    {
        public SolveStatus Status { get; internal set; }
        /// <summary>Выигрышные тапы по индексам плиток (пусто, если не решён).</summary>
        public int[] Solution { get; internal set; } = Array.Empty<int>();
        /// <summary>Сколько различных состояний посещено.</summary>
        public int States { get; internal set; }
        public bool IsSolved => Status == SolveStatus.Solved;
    }

    /// <summary>Итог полного перебора достижимых состояний (§2.2).</summary>
    public sealed class ExploreResult
    {
        /// <summary>Перебор обошёл все достижимые состояния (не упёрся в лимит и не остановлен на проигрыше).</summary>
        public bool Complete { get; internal set; }
        /// <summary>Различных состояний, включая стартовое и конечные.</summary>
        public int States { get; internal set; }
        public int WonStates { get; internal set; }
        public int OverflowStates { get; internal set; }
        public int DeadlockStates { get; internal set; }
        /// <summary>Ключи состояний хранились точно (до 128 плиток), а не хешем.</summary>
        public bool ExactKeys { get; internal set; }
        /// <summary>Тапы до первого найденного проигрыша (пусто, если проигрышей нет).</summary>
        public int[] FirstLossPath { get; internal set; } = Array.Empty<int>();
        /// <summary>Плитка была доступна для тапа хотя бы в одном состоянии (§12.2, п. 8). null, если не собиралось.</summary>
        public bool[] TileEverAccessible { get; internal set; }

        public int LossStates => OverflowStates + DeadlockStates;

        /// <summary>cannotLose доказан перебором: обойдено всё, проигрышей нет (§12.2, п. 9).</summary>
        public bool ProvesCannotLose => Complete && LossStates == 0;
    }

    /// <summary>
    /// Точный солвер: перебор с мемоизацией по правилам Core. Правил не содержит — только вызывает
    /// <see cref="GameState.Tap"/>, снимки и ключ состояния. Без бустеров и второго шанса (§12.2, п. 7).
    /// Детерминирован: порядок ходов зависит только от уровня.
    /// </summary>
    public static class LevelSolver
    {
        /// <summary>Лимит различных состояний при поиске решения.</summary>
        public const int DefaultSolveLimit = 2_000_000;
        /// <summary>Лимит состояний для доказательства cannotLose перебором (§2.2).</summary>
        public const int DefaultProofLimit = 5_000_000;

        /// <summary>Найти выигрышную последовательность (DFS, сначала ходы, ведущие к сгоранию).</summary>
        public static SolveResult FindSolution(Board board, int stateLimit = DefaultSolveLimit)
        {
            var result = new SolveResult();
            var state = new GameState(board);
            if (state.Status == GameStatus.Won)
            {
                result.Status = SolveStatus.Solved;
                return result;
            }
            if (state.Status != GameStatus.Playing)
            {
                result.Status = SolveStatus.Unsolvable;
                return result;
            }

            var search = new Search(board, state);
            var visited = new StateKeySet(state);
            visited.Add(state);

            int depth = 0;
            state.CaptureTo(search.Snapshots[0]);
            search.GenerateOrderedMoves(0);
            while (depth >= 0)
            {
                if (search.MoveIndex[depth] >= search.MoveCount[depth])
                {
                    depth--;
                    continue;
                }
                int t = search.Moves[depth][search.MoveIndex[depth]++];
                state.RestoreFrom(search.Snapshots[depth]);
                state.Tap(t);
                search.Path[depth] = t;
                if (state.Status == GameStatus.Won)
                {
                    result.Status = SolveStatus.Solved;
                    result.Solution = new int[depth + 1];
                    Array.Copy(search.Path, result.Solution, depth + 1);
                    result.States = visited.Count + 1;
                    return result;
                }
                if (state.Status != GameStatus.Playing) continue;
                if (!visited.Add(state)) continue;
                if (visited.Count > stateLimit)
                {
                    result.Status = SolveStatus.LimitReached;
                    result.States = visited.Count;
                    return result;
                }
                depth++;
                state.CaptureTo(search.Snapshots[depth]);
                search.GenerateOrderedMoves(depth);
            }
            result.Status = SolveStatus.Unsolvable;
            result.States = visited.Count;
            return result;
        }

        /// <summary>
        /// Полный перебор всех достижимых состояний тапами (§2.2). Конечные состояния (победа, переполнение,
        /// тупик) считаются, но не раскрываются. stopOnLoss — остановиться на первом проигрыше.
        /// </summary>
        public static ExploreResult Explore(Board board, int stateLimit = DefaultProofLimit, bool stopOnLoss = false,
            bool trackAccessible = false)
        {
            var result = new ExploreResult();
            if (trackAccessible) result.TileEverAccessible = new bool[board.TileCount];
            var state = new GameState(board);
            var visited = new StateKeySet(state);
            result.ExactKeys = visited.IsExact;
            visited.Add(state);
            if (state.Status != GameStatus.Playing)
            {
                Count(result, state);
                result.States = visited.Count;
                result.Complete = !(stopOnLoss && result.LossStates > 0);
                return result;
            }

            var search = new Search(board, state);
            int depth = 0;
            state.CaptureTo(search.Snapshots[0]);
            search.GenerateAllMoves(0);
            MarkAccessible(result, search, 0);
            while (depth >= 0)
            {
                if (search.MoveIndex[depth] >= search.MoveCount[depth])
                {
                    depth--;
                    continue;
                }
                int t = search.Moves[depth][search.MoveIndex[depth]++];
                state.RestoreFrom(search.Snapshots[depth]);
                state.Tap(t);
                search.Path[depth] = t;
                if (!visited.Add(state)) continue;
                if (visited.Count > stateLimit)
                {
                    result.States = visited.Count;
                    result.Complete = false;
                    return result;
                }
                if (state.Status != GameStatus.Playing)
                {
                    Count(result, state);
                    if (state.Status != GameStatus.Won && result.FirstLossPath.Length == 0)
                    {
                        result.FirstLossPath = new int[depth + 1];
                        Array.Copy(search.Path, result.FirstLossPath, depth + 1);
                        if (stopOnLoss)
                        {
                            result.States = visited.Count;
                            result.Complete = false;
                            return result;
                        }
                    }
                    continue;
                }
                depth++;
                state.CaptureTo(search.Snapshots[depth]);
                search.GenerateAllMoves(depth);
                MarkAccessible(result, search, depth);
            }
            result.States = visited.Count;
            result.Complete = true;
            return result;
        }

        private static void MarkAccessible(ExploreResult result, Search search, int depth)
        {
            if (result.TileEverAccessible == null) return;
            int[] moves = search.Moves[depth];
            for (int i = 0; i < search.MoveCount[depth]; i++) result.TileEverAccessible[moves[i]] = true;
        }

        private static void Count(ExploreResult result, GameState state)
        {
            switch (state.Status)
            {
                case GameStatus.Won: result.WonStates++; break;
                case GameStatus.Overflow: result.OverflowStates++; break;
                case GameStatus.Lost:
                    if (state.LossReason == LossReason.Deadlock) result.DeadlockStates++;
                    else result.OverflowStates++;
                    break;
            }
        }

        /// <summary>Стек перебора: снимок и список ходов на каждую глубину, всё создаётся заранее.</summary>
        private sealed class Search
        {
            public readonly GameSnapshot[] Snapshots;
            public readonly int[][] Moves;
            public readonly int[] MoveCount;
            public readonly int[] MoveIndex;
            public readonly int[] Path;

            private readonly Board _board;
            private readonly GameState _state;
            private readonly int[] _accessible;
            private readonly int[] _priority;

            public Search(Board board, GameState state)
            {
                _board = board;
                _state = state;
                int n = board.TileCount;
                int ice = 0;
                for (int t = 0; t < n; t++)
                {
                    if (board.HasIce(t)) ice++;
                }
                int maxDepth = n + ice + 2;
                Snapshots = new GameSnapshot[maxDepth];
                Moves = new int[maxDepth][];
                for (int d = 0; d < maxDepth; d++)
                {
                    Snapshots[d] = new GameSnapshot(board);
                    Moves[d] = new int[n];
                }
                MoveCount = new int[maxDepth];
                MoveIndex = new int[maxDepth];
                Path = new int[maxDepth];
                _accessible = new int[n];
                _priority = new int[n];
            }

            public void GenerateAllMoves(int depth)
            {
                MoveCount[depth] = _state.CopyAccessibleTiles(Moves[depth]);
                MoveIndex[depth] = 0;
            }

            /// <summary>
            /// Ходы для поиска решения. Порядок: дополняет пару в лотке → дополняет одиночку → прочие
            /// (больше открывает — раньше). Отсечение симметрии: из доступных плиток одного вида без льда,
            /// которые ничего на поле не перекрывают, берётся только первая — остальные дают изоморфные партии.
            /// </summary>
            public void GenerateOrderedMoves(int depth)
            {
                int count = _state.CopyAccessibleTiles(_accessible);
                int[] moves = Moves[depth];
                int m = 0;
                int leafKindsSeen = 0; // битовая маска видов, для которых «пустая» плитка уже взята в список
                for (int i = 0; i < count; i++)
                {
                    int t = _accessible[i];
                    int kind = _board.GetKind(t);
                    bool ice = _state.HasIntactIce(t);
                    bool coversSomething = false;
                    ReadOnlySpan<int> covered = _board.GetCovered(t);
                    for (int c = 0; c < covered.Length; c++)
                    {
                        if (_state.IsOnBoard(covered[c]))
                        {
                            coversSomething = true;
                            break;
                        }
                    }
                    if (!ice && !coversSomething)
                    {
                        int bit = 1 << kind;
                        if ((leafKindsSeen & bit) != 0) continue;
                        leafKindsSeen |= bit;
                    }
                    int inTray = _state.GetTrayCountOfKind(kind);
                    int opens = 0;
                    for (int c = 0; c < covered.Length; c++)
                    {
                        int u = covered[c];
                        if (_state.IsOnBoard(u) && _state.GetCoverCount(u) == 1) opens++;
                    }
                    int p = inTray == 2 ? 0 : inTray == 1 ? 100 : 200;
                    if (ice) p += 50;
                    p -= opens * 10;
                    moves[m] = t;
                    _priority[m] = p;
                    m++;
                }
                // Вставками: ходов мало, порядок устойчивый (детерминизм).
                for (int i = 1; i < m; i++)
                {
                    int tv = moves[i], pv = _priority[i];
                    int j = i - 1;
                    while (j >= 0 && _priority[j] > pv)
                    {
                        moves[j + 1] = moves[j];
                        _priority[j + 1] = _priority[j];
                        j--;
                    }
                    moves[j + 1] = tv;
                    _priority[j + 1] = pv;
                }
                MoveCount[depth] = m;
                MoveIndex[depth] = 0;
            }
        }
    }
}
