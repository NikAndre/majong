using System.Collections.Generic;

namespace TileMatch.LevelTools.Generator
{
    /// <summary>
    /// Обучающие уровни прототипа (§2.3), собраны вручную: 3 вида, cannotLose по лемме §2.2.
    /// basics — тап → лоток → тройка сгорает; layers — закрытые и открытые плитки; combo — серия троек.
    /// Шаги ссылаются на плитки; индексы пересчитываются при записи (§3.3), прогон шагов проверяет Core (§12.2, п. 14).
    /// </summary>
    public static class TutorialTemplates
    {
        /// <summary>Как пример 01: поле 3×3, рука ведёт по трём плиткам вида 0.</summary>
        public static GenLevel Basics()
        {
            var level = new GenLevel { TutorialTopic = "basics", ComboEnabled = false, KindCount = 3, CannotLose = true };
            int[,] kinds = { { 0, 1, 2 }, { 1, 2, 0 }, { 2, 0, 1 } };
            for (int r = 0; r < 3; r++)
                for (int c = 0; c < 3; c++)
                    level.Tiles.Add(new GenTile(2 * c, 2 * r, 0) { Kind = kinds[r, c] });
            foreach (GenTile t in level.Tiles)
            {
                if (t.Kind == 0) level.TutorialSteps.Add(t);
            }
            level.GeneratorName = "template-basics";
            return level;
        }

        /// <summary>
        /// Сетка 3×3 и треугольник из трёх плиток сверху. Рука: верхняя плитка → открывшаяся под ней →
        /// вторая верхняя; три плитки вида 0 сгорают.
        /// </summary>
        public static GenLevel Layers()
        {
            var level = new GenLevel { TutorialTopic = "layers", ComboEnabled = false, KindCount = 3, CannotLose = true };
            var grid = new GenTile[3, 3];
            for (int r = 0; r < 3; r++)
                for (int c = 0; c < 3; c++)
                {
                    grid[r, c] = new GenTile(2 * c, 2 * r, 0);
                    level.Tiles.Add(grid[r, c]);
                }
            var topLeft = new GenTile(1, 1, 1) { Kind = 0 };
            var topRight = new GenTile(3, 1, 1) { Kind = 0 };
            var topBottom = new GenTile(2, 3, 1) { Kind = 1 };
            level.Tiles.Add(topLeft);
            level.Tiles.Add(topRight);
            level.Tiles.Add(topBottom);

            // (0,0) перекрыта только левой верхней — открывается первым же шагом.
            grid[0, 0].Kind = 0;
            int[,] rest = { { -1, 2, 1 }, { 2, 2, 2 }, { 1, 2, 2 } };
            for (int r = 0; r < 3; r++)
                for (int c = 0; c < 3; c++)
                    if (rest[r, c] >= 0) grid[r, c].Kind = rest[r, c];

            level.TutorialSteps.Add(topLeft);
            level.TutorialSteps.Add(grid[0, 0]);
            level.TutorialSteps.Add(topRight);
            level.GeneratorName = "template-layers";
            return level;
        }

        /// <summary>
        /// Сетка 4×3 и ряды по 3 плитки сверху. Рука: три плитки вида 0 (лоток пуст после сгорания, s = 1),
        /// затем три плитки вида 1 (s = 2). Комбо включено — с этого уровня оно включено во всех (§12.2, п. 21).
        /// </summary>
        public static GenLevel Combo()
        {
            var level = new GenLevel { TutorialTopic = "combo", ComboEnabled = true, KindCount = 3, CannotLose = true };
            int[,] bottom = { { 2, 0, 2, 1 }, { 2, 1, 2, 2 }, { 0, 2, 1, 0 } };
            for (int r = 0; r < 3; r++)
                for (int c = 0; c < 4; c++)
                    level.Tiles.Add(new GenTile(2 * c, 2 * r, 0) { Kind = bottom[r, c] });
            var top = new List<GenTile>();
            for (int r = 0; r < 2; r++)
                for (int c = 0; c < 3; c++)
                {
                    var t = new GenTile(2 * c + 1, 2 * r + 1, 1) { Kind = r };
                    top.Add(t);
                    level.Tiles.Add(t);
                }
            level.TutorialSteps.AddRange(top);
            level.GeneratorName = "template-combo";
            return level;
        }
    }
}
