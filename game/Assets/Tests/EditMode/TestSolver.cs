using System.Collections.Generic;
using System.Text;
using TileMatch.Core.Rules;

namespace TileMatch.Core.Tests
{
    /// <summary>
    /// Минимальный перебор для тестов: проверяет, что API Core (снимок, восстановление, ключ состояния)
    /// достаточен для солвера. Настоящий солвер — у level-designer в LevelTools.
    /// </summary>
    internal static class TestSolver
    {
        public static bool Solve(GameState g, int nodeLimit, out List<int> moves)
        {
            moves = new List<int>();
            var visited = new HashSet<string>();
            int nodes = 0;
            return Dfs(g, visited, moves, ref nodes, nodeLimit);
        }

        private static bool Dfs(GameState g, HashSet<string> visited, List<int> moves, ref int nodes, int limit)
        {
            if (g.Status == GameStatus.Won) return true;
            if (g.Status != GameStatus.Playing) return false;
            if (++nodes > limit) return false;

            var key = new ulong[g.StateKeyLength];
            g.WriteStateKey(key);
            var sb = new StringBuilder();
            foreach (ulong k in key) sb.Append(k).Append(',');
            if (!visited.Add(sb.ToString())) return false;

            var accessible = new int[g.Board.TileCount];
            int n = g.CopyAccessibleTiles(accessible);
            var candidates = new List<int>(n);
            for (int i = 0; i < n; i++) candidates.Add(accessible[i]);
            // Сначала плитки видов, которые уже есть в лотке.
            candidates.Sort((a, b) =>
                g.GetTrayCountOfKind(g.Board.GetKind(b)).CompareTo(g.GetTrayCountOfKind(g.Board.GetKind(a))));

            GameSnapshot snapshot = g.CreateSnapshot();
            foreach (int t in candidates)
            {
                g.Tap(t);
                moves.Add(t);
                if (Dfs(g, visited, moves, ref nodes, limit)) return true;
                moves.RemoveAt(moves.Count - 1);
                g.RestoreFrom(snapshot);
            }
            return false;
        }
    }
}
