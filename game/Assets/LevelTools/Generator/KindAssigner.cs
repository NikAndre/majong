using System;
using System.Collections.Generic;
using TileMatch.Core.Rules;

namespace TileMatch.LevelTools.Generator
{
    /// <summary>
    /// Назначение видов «от решения»: берётся случайный допустимый порядок снятия плиток (по графу перекрытий
    /// Core, <see cref="Board.Covers(int,int,int,int,int,int)"/>), и тройки раскладываются вдоль него так, что
    /// в лотке одновременно не больше maxOpen незаконченных видов. Этот порядок — выигрышная партия
    /// (после сгорания в лотке ≤ 2·maxOpen ≤ 6), поэтому уровень решаем по построению; солвер проверяет это ещё раз.
    /// Сложность растёт с числом видов, maxOpen и pNew (как часто начинается новая тройка, пока старые не закрыты).
    /// </summary>
    public static class KindAssigner
    {
        public static bool Assign(List<GenTile> tiles, int kindCount, int maxOpen, double pNew, GenRandom rng)
        {
            int n = tiles.Count;
            if (n % 3 != 0 || n / 3 < kindCount || maxOpen < 1 || maxOpen > 3) return false;

            int[] order = RandomRemovalOrder(tiles, rng);

            // Последовательность видов троек: каждый вид хотя бы раз, остальное — случайно.
            int triples = n / 3;
            var tripleKinds = new List<int>(triples);
            for (int k = 0; k < kindCount; k++) tripleKinds.Add(k);
            while (tripleKinds.Count < triples) tripleKinds.Add(rng.Next(kindCount));
            rng.Shuffle(tripleKinds);

            var openKinds = new List<int>(3);
            var openLeft = new List<int>(3);
            int next = 0;
            for (int i = 0; i < n; i++)
            {
                bool canStart = next < triples && openKinds.Count < maxOpen;
                bool mustStart = openKinds.Count == 0;
                if (mustStart || (canStart && rng.Chance(pNew)))
                {
                    // Следующая тройка, чей вид сейчас не открыт (иначе тройки слились бы в лотке).
                    int pick = -1;
                    for (int j = next; j < triples; j++)
                    {
                        if (!openKinds.Contains(tripleKinds[j]))
                        {
                            pick = j;
                            break;
                        }
                    }
                    if (pick >= 0)
                    {
                        int tmp = tripleKinds[next];
                        tripleKinds[next] = tripleKinds[pick];
                        tripleKinds[pick] = tmp;
                        openKinds.Add(tripleKinds[next]);
                        openLeft.Add(3);
                        next++;
                    }
                    else if (mustStart)
                    {
                        return false;
                    }
                }
                int slot = rng.Next(openKinds.Count);
                tiles[order[i]].Kind = openKinds[slot];
                if (--openLeft[slot] == 0)
                {
                    openKinds.RemoveAt(slot);
                    openLeft.RemoveAt(slot);
                }
            }
            return next == triples && openKinds.Count == 0;
        }

        /// <summary>Случайный порядок снятия: каждый раз берётся случайная из открытых плиток.</summary>
        public static int[] RandomRemovalOrder(List<GenTile> tiles, GenRandom rng)
        {
            int n = tiles.Count;
            var coverCount = new int[n];
            var covered = new List<int>[n];
            for (int a = 0; a < n; a++)
            {
                covered[a] = new List<int>();
                for (int b = 0; b < n; b++)
                {
                    if (Board.Covers(tiles[a].X, tiles[a].Y, tiles[a].Z, tiles[b].X, tiles[b].Y, tiles[b].Z))
                    {
                        covered[a].Add(b);
                        coverCount[b]++;
                    }
                }
            }
            var open = new List<int>();
            for (int t = 0; t < n; t++)
            {
                if (coverCount[t] == 0) open.Add(t);
            }
            var order = new int[n];
            for (int i = 0; i < n; i++)
            {
                int idx = rng.Next(open.Count);
                int t = open[idx];
                open[idx] = open[open.Count - 1];
                open.RemoveAt(open.Count - 1);
                order[i] = t;
                foreach (int b in covered[t])
                {
                    if (--coverCount[b] == 0) open.Add(b);
                }
            }
            return order;
        }
    }
}
