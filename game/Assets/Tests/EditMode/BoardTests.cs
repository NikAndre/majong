using NUnit.Framework;
using TileMatch.Core.Levels;
using TileMatch.Core.Rules;

namespace TileMatch.Core.Tests
{
    /// <summary>Перекрытие, доступность и видимые четверти (§3.2, §13).</summary>
    public sealed class BoardTests
    {
        [TestCase(1, 1, 1, 0, 0, 0, true, TestName = "Covers_QuarterOverlap")]
        [TestCase(0, 1, 1, 0, 0, 0, true, TestName = "Covers_HalfOverlap")]
        [TestCase(0, 0, 2, 0, 0, 0, true, TestName = "Covers_TwoLayersAbove")]
        [TestCase(2, 0, 1, 0, 0, 0, false, TestName = "Covers_EdgeTouchIsNot")]
        [TestCase(2, 2, 1, 0, 0, 0, false, TestName = "Covers_CornerTouchIsNot")]
        [TestCase(1, 1, 0, 0, 0, 1, false, TestName = "Covers_LowerLayerIsNot")]
        [TestCase(1, 1, 1, 0, 0, 1, false, TestName = "Covers_SameLayerIsNot")]
        public void Covers(int ax, int ay, int az, int bx, int by, int bz, bool expected)
        {
            Assert.That(Board.Covers(ax, ay, az, bx, by, bz), Is.EqualTo(expected));
        }

        /// <summary>Квадрат 2×2 в слое 0 и плитка на стыке в слое 1 (пример из §3.1).</summary>
        private static LevelDefinition Pyramid() => TestLevels.ParseOnly(TestLevels.Level(2, new[]
        {
            TestLevels.Tile(0, 0, 0, 0), // 0
            TestLevels.Tile(2, 0, 0, 0), // 1
            TestLevels.Tile(0, 2, 0, 0), // 2
            TestLevels.Tile(2, 2, 0, 1), // 3
            TestLevels.Tile(4, 0, 0, 1), // 4 — касается плитки 5 только краем
            TestLevels.Tile(1, 1, 1, 1)  // 5
        }));

        [Test]
        public void Graph_BuiltOnce_CoverersAndCovered()
        {
            var board = new Board(Pyramid());
            for (int t = 0; t < 4; t++)
            {
                Assert.That(board.GetInitialCoverCount(t), Is.EqualTo(1), $"плитка {t}");
                Assert.That(board.GetCoverers(t)[0], Is.EqualTo(5));
            }
            Assert.That(board.GetInitialCoverCount(4), Is.EqualTo(0));
            Assert.That(board.GetInitialCoverCount(5), Is.EqualTo(0));
            Assert.That(board.GetCovered(5).ToArray(), Is.EqualTo(new[] { 0, 1, 2, 3 }));
            Assert.That(board.Width, Is.EqualTo(6));
            Assert.That(board.Height, Is.EqualTo(4));
            Assert.That(board.LayerCount, Is.EqualTo(2));
        }

        [Test]
        public void Accessibility_OpenAndClosed_ThenOpensAfterTake()
        {
            var listener = new RecordingListener();
            GameState g = TestLevels.NewGame(Pyramid());
            g.Listener = listener;

            Assert.That(g.IsAccessible(5), Is.True);
            Assert.That(g.IsAccessible(4), Is.True, "касание краем не закрывает");
            for (int t = 0; t < 4; t++) Assert.That(g.IsOpen(t), Is.False);
            Assert.That(g.AccessibleCount, Is.EqualTo(2));

            Assert.That(g.Tap(0), Is.EqualTo(TapResult.Blocked));
            Assert.That(g.TrayCount, Is.EqualTo(0));
            Assert.That(listener.Events, Is.Empty, "тап по закрытой ничего не меняет");

            Assert.That(g.Tap(5), Is.EqualTo(TapResult.Taken));
            for (int t = 0; t < 4; t++) Assert.That(g.IsAccessible(t), Is.True);
            Assert.That(g.AccessibleCount, Is.EqualTo(5));
            Assert.That(listener.Events, Is.EqualTo(new[] { "tray 5@0", "open 0", "open 1", "open 2", "open 3" }));
            Assert.That(g.Tap(5), Is.EqualTo(TapResult.NotOnBoard));
        }

        [Test]
        public void VisibleQuarters_PartialCover()
        {
            // Плитка 0 (0,0) под плиткой 1 (1,1,z1) — накрыта правая нижняя четверть;
            // плитка 2 (0,1,z2) накрывает нижнюю половину плитки 0 и левый столбец плитки 1.
            LevelDefinition level = TestLevels.ParseOnly(TestLevels.Level(1, new[]
            {
                TestLevels.Tile(0, 0, 0, 0),
                TestLevels.Tile(1, 1, 1, 0),
                TestLevels.Tile(0, 1, 2, 0)
            }));
            GameState g = TestLevels.NewGame(level);
            Assert.That(g.GetCoveredQuartersMask(0), Is.EqualTo(4 | 8));
            Assert.That(g.GetUncoveredQuarters(0), Is.EqualTo(2));
            Assert.That(g.GetCoveredQuartersMask(1), Is.EqualTo(1 | 4), "плитка 2 (0,1) накрывает левый столбец плитки 1 (1,1)");
            Assert.That(g.GetUncoveredQuarters(1), Is.EqualTo(2));
            Assert.That(g.GetUncoveredQuarters(2), Is.EqualTo(4));

            Assert.That(g.Tap(2), Is.EqualTo(TapResult.Taken));
            Assert.That(g.GetCoveredQuartersMask(0), Is.EqualTo(8), "снятые плитки не накрывают");
            Assert.That(g.GetUncoveredQuarters(0), Is.EqualTo(3));
            Assert.That(g.GetUncoveredQuarters(1), Is.EqualTo(4));
        }

        [Test]
        public void VisibleQuarters_FullCoverIsZero()
        {
            LevelDefinition level = TestLevels.ParseOnly(TestLevels.Level(1, new[]
            {
                TestLevels.Tile(0, 0, 0, 0),
                TestLevels.Tile(2, 0, 0, 0),
                TestLevels.Tile(0, 0, 1, 0)
            }));
            GameState g = TestLevels.NewGame(level);
            Assert.That(g.GetUncoveredQuarters(0), Is.EqualTo(0));
            Assert.That(g.IsKindKnown(0), Is.True, "обычная плитка не «?»: вид известен, но бот её не видит по четвертям");
        }

        [Test]
        public void Example02_InitialAccessibleTiles()
        {
            GameState g = TestLevels.NewGame(TestLevels.LoadExample(TestLevels.Example02));
            var buf = new int[64];
            int n = g.CopyAccessibleTiles(buf);
            for (int i = 0; i < n; i++)
            {
                int t = buf[i];
                foreach (int c in g.Board.GetCoverers(t).ToArray()) Assert.Fail($"доступная плитка {t} перекрыта плиткой {c}");
            }
            // Все плитки верхнего слоя (z = 2) доступны.
            for (int t = 29; t <= 32; t++) Assert.That(g.IsAccessible(t), Is.True, $"плитка {t}");
            Assert.That(g.IsAccessible(0), Is.False, "плитку 0 (5,0) перекрывает плитка 22 (5,1,z1)");
            Assert.That(n, Is.EqualTo(g.AccessibleCount));
        }
    }
}
