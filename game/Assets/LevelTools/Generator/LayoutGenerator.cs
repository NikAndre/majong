using System;
using System.Collections.Generic;

namespace TileMatch.LevelTools.Generator
{
    /// <summary>Силуэт нижнего слоя.</summary>
    public enum Silhouette
    {
        Rect,
        Diamond,
        /// <summary>Ёлка из трёх ярусов со стволом (для пака «Новый год», shape: "tree").</summary>
        Tree
    }

    /// <summary>
    /// Геометрия раскладки на сетке полуплиток (§3.1): нижний слой по силуэту, верхние слои — на опоре
    /// (каждая четверть плитки лежит на плитке слоя ниже), со сдвигами на полплитки и зеркальной симметрией.
    /// Виды не назначает — это <see cref="KindAssigner"/>.
    /// </summary>
    public static class LayoutGenerator
    {
        /// <summary>Позиции нижнего слоя (x, y) в полуплитках.</summary>
        public static List<(int x, int y)> Footprint(Silhouette silhouette, int a, int b)
        {
            var result = new List<(int, int)>();
            switch (silhouette)
            {
                case Silhouette.Rect: // a столбцов × b строк
                    for (int r = 0; r < b; r++)
                        for (int c = 0; c < a; c++)
                            result.Add((2 * c, 2 * r));
                    break;
                case Silhouette.Diamond: // a — ширина средней строки
                    for (int r = 0; r < 2 * a - 1; r++)
                    {
                        int w = r < a ? r + 1 : 2 * a - 1 - r;
                        int x0 = a - w;
                        for (int i = 0; i < w; i++) result.Add((x0 + 2 * i, 2 * r));
                    }
                    break;
                case Silhouette.Tree: // a — число ярусов (3 → ширина 5 плиток, высота 10)
                {
                    int maxW = a + 2;
                    int y = 0;
                    for (int tier = 0; tier < a; tier++)
                    {
                        for (int row = 0; row < 3; row++)
                        {
                            int w = tier + row + 1;
                            int x0 = maxW - w;
                            for (int i = 0; i < w; i++) result.Add((x0 + 2 * i, y));
                            y += 2;
                        }
                    }
                    result.Add((maxW - 1, y)); // ствол
                    break;
                }
            }
            return result;
        }

        /// <summary>
        /// Раскладка: нижний слой по силуэту, затем layers-1 верхних слоёв с плотностью density (доля плиток
        /// слоя ниже). Плиток кратно 3: лишние снимаются с верхнего слоя.
        /// </summary>
        public static List<GenTile> Build(List<(int x, int y)> footprint, int layers, double density, GenRandom rng)
        {
            var tiles = new List<GenTile>();
            foreach ((int x, int y) in footprint) tiles.Add(new GenTile(x, y, 0));
            int axis = AxisSum(footprint);
            var below = new List<GenTile>(tiles);
            for (int z = 1; z < layers; z++)
            {
                List<GenTile> layer = BuildLayer(below, z, density, axis, rng);
                if (layer.Count == 0) break;
                tiles.AddRange(layer);
                below = layer;
            }
            TrimToMultipleOfThree(tiles, rng);
            return tiles;
        }

        private static int AxisSum(List<(int x, int y)> footprint)
        {
            int min = int.MaxValue, max = int.MinValue;
            foreach ((int x, int _) in footprint)
            {
                min = Math.Min(min, x);
                max = Math.Max(max, x);
            }
            return min + max;
        }

        private static List<GenTile> BuildLayer(List<GenTile> below, int z, double density, int axis, GenRandom rng)
        {
            var cells = new HashSet<(int, int)>();
            int minX = int.MaxValue, minY = int.MaxValue, maxX = int.MinValue, maxY = int.MinValue;
            foreach (GenTile t in below)
            {
                cells.Add((t.X, t.Y));
                cells.Add((t.X + 1, t.Y));
                cells.Add((t.X, t.Y + 1));
                cells.Add((t.X + 1, t.Y + 1));
                minX = Math.Min(minX, t.X);
                minY = Math.Min(minY, t.Y);
                maxX = Math.Max(maxX, t.X);
                maxY = Math.Max(maxY, t.Y);
            }
            // Кандидаты: плитка целиком на опоре. Предпочтение — сдвиг на полплитки по обеим осям («кирпич»).
            var below0 = new HashSet<(int, int)>();
            foreach (GenTile t in below) below0.Add((t.X, t.Y));
            var candidates = new List<(int x, int y, double key)>();
            for (int y = minY; y <= maxY; y++)
            {
                for (int x = minX; x <= maxX; x++)
                {
                    if (!cells.Contains((x, y)) || !cells.Contains((x + 1, y)) ||
                        !cells.Contains((x, y + 1)) || !cells.Contains((x + 1, y + 1))) continue;
                    bool stacked = below0.Contains((x, y));
                    candidates.Add((x, y, rng.NextDouble() + (stacked ? 0.6 : 0)));
                }
            }
            candidates.Sort((p, q) => p.key.CompareTo(q.key));
            var candidateSet = new HashSet<(int, int)>();
            foreach (var c in candidates) candidateSet.Add((c.x, c.y));

            int target = Math.Max(1, (int)Math.Round(below.Count * density));
            var layer = new List<GenTile>();
            foreach (var c in candidates)
            {
                if (layer.Count >= target) break;
                var tile = new GenTile(c.x, c.y, z);
                if (Conflicts(layer, tile)) continue;
                int mx = axis - c.x;
                if (mx == c.x)
                {
                    layer.Add(tile);
                    continue;
                }
                var mirror = new GenTile(mx, c.y, z);
                if (!candidateSet.Contains((mx, c.y)) || tile.OverlapsInPlane(mirror) || Conflicts(layer, mirror)) continue;
                layer.Add(tile);
                layer.Add(mirror);
            }
            return layer;
        }

        private static bool Conflicts(List<GenTile> layer, GenTile tile)
        {
            foreach (GenTile o in layer)
            {
                if (o.OverlapsInPlane(tile)) return true;
            }
            return false;
        }

        private static void TrimToMultipleOfThree(List<GenTile> tiles, GenRandom rng)
        {
            while (tiles.Count % 3 != 0)
            {
                int top = 0;
                foreach (GenTile t in tiles) top = Math.Max(top, t.Z);
                var candidates = new List<GenTile>();
                foreach (GenTile t in tiles)
                {
                    if (t.Z == top) candidates.Add(t);
                }
                tiles.Remove(candidates[rng.Next(candidates.Count)]);
            }
        }
    }
}
