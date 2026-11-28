using System.Collections.Generic;

namespace TileMatch.LevelTools.Generator
{
    /// <summary>
    /// Уровни cannotLose с 4+ видами (§2.2, перебор). Поле — не больше трёх «башен». Башня — стопка элементов
    /// по 3 плитки одного вида, сверху вниз чередуются «треугольник» (3 плитки в одном слое вокруг центра)
    /// и «столбик» (3 плитки друг над другом в центре). Каждая плитка элемента перекрыта всеми тремя
    /// плитками элемента над ней, поэтому следующий вид башни открывается только когда предыдущий взят целиком.
    /// В лотке после сгорания — только незаконченные элементы, не больше одного на башню: ≤ 3 × 2 = 6 &lt; 7.
    /// Это замысел; доказательство — полный перебор валидатора (§12.2, п. 9).
    /// </summary>
    public static class TowerBuilder
    {
        private static readonly (int x, int y)[][] Arrangements =
        {
            new[] { (1, 1), (5, 1), (9, 1) },   // в ряд
            new[] { (1, 1), (5, 1), (3, 5) },   // треугольником вниз
            new[] { (3, 1), (1, 5), (5, 5) },   // треугольником вверх
        };

        /// <summary>
        /// elements — сколько элементов в каждой башне (до 3 башен). kindCount — сколько видов, каждый хотя бы
        /// в одном элементе; соседние элементы одной башни разных видов.
        /// </summary>
        public static List<GenTile> Build(int[] elements, int kindCount, GenRandom rng)
        {
            int total = 0;
            foreach (int e in elements) total += e;
            var kinds = new List<int>();
            for (int k = 0; k < kindCount; k++) kinds.Add(k);
            while (kinds.Count < total) kinds.Add(rng.Next(kindCount));
            rng.Shuffle(kinds);

            (int x, int y)[] centers = Arrangements[rng.Next(Arrangements.Length)];
            var tiles = new List<GenTile>();
            int used = 0;
            for (int tower = 0; tower < elements.Length; tower++)
            {
                int count = elements[tower];
                var towerKinds = kinds.GetRange(used, count);
                used += count;
                FixAdjacentRepeats(towerKinds, kindCount, rng);
                bool topIsTriangle = rng.Chance(0.5);
                // Высота башни: треугольник — 1 слой, столбик — 3.
                var isTriangle = new bool[count];
                int layers = 0;
                for (int e = 0; e < count; e++)
                {
                    isTriangle[e] = (e % 2 == 0) == topIsTriangle;
                    layers += isTriangle[e] ? 1 : 3;
                }
                int z = layers - 1;
                (int cx, int cy) = centers[tower];
                for (int e = 0; e < count; e++)
                {
                    int kind = towerKinds[e];
                    if (isTriangle[e])
                    {
                        bool pointsDown = rng.Chance(0.5);
                        if (pointsDown)
                        {
                            tiles.Add(new GenTile(cx - 1, cy - 1, z) { Kind = kind });
                            tiles.Add(new GenTile(cx + 1, cy - 1, z) { Kind = kind });
                            tiles.Add(new GenTile(cx, cy + 1, z) { Kind = kind });
                        }
                        else
                        {
                            tiles.Add(new GenTile(cx, cy - 1, z) { Kind = kind });
                            tiles.Add(new GenTile(cx - 1, cy + 1, z) { Kind = kind });
                            tiles.Add(new GenTile(cx + 1, cy + 1, z) { Kind = kind });
                        }
                        z -= 1;
                    }
                    else
                    {
                        for (int i = 0; i < 3; i++) tiles.Add(new GenTile(cx, cy, z--) { Kind = kind });
                    }
                }
            }
            return tiles;
        }

        private static void FixAdjacentRepeats(List<int> kinds, int kindCount, GenRandom rng)
        {
            for (int i = 1; i < kinds.Count; i++)
            {
                if (kinds[i] != kinds[i - 1]) continue;
                // Заменить на другой вид — счёт видов не ломается: каждый вид остаётся кратен 3 (элемент = 3 плитки).
                for (int attempt = 0; attempt < 16; attempt++)
                {
                    int k = rng.Next(kindCount);
                    if (k != kinds[i - 1] && (i + 1 >= kinds.Count || k != kinds[i + 1]))
                    {
                        kinds[i] = k;
                        break;
                    }
                }
            }
        }
    }
}
