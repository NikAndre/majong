using System;
using System.Collections.Generic;
using NUnit.Framework;
using TileMatch.Core.Levels;
using TileMatch.Core.Rules;

namespace TileMatch.Core.Tests
{
    /// <summary>
    /// Инкрементные счётчики GameState против полного пересчёта (P1-2 отчёта QA 2026-11-28-core-prototype):
    /// после каждого тапа, RestoreFrom и Reset. Случайные партии с фиксированным сидом на всех примерах.
    /// </summary>
    public sealed class InvariantTests
    {
        /// <summary>Сверить всё, что GameState хранит инкрементально, с пересчётом с нуля.</summary>
        internal static void AssertInvariants(GameState g, ISet<int> brokenIce, string where)
        {
            Board b = g.Board;
            int n = b.TileCount;
            int onBoard = 0, accessible = 0;
            var takenOfKind = new int[Board.MaxKinds];
            for (int t = 0; t < n; t++)
            {
                if (!g.IsOnBoard(t))
                {
                    takenOfKind[b.GetKind(t)]++;
                    continue;
                }
                onBoard++;
                int cover = 0;
                foreach (int c in b.GetCoverers(t).ToArray())
                {
                    if (g.IsOnBoard(c)) cover++;
                }
                Assert.That(g.GetCoverCount(t), Is.EqualTo(cover), $"{where}: счётчик перекрытий плитки {t}");

                int key = b.GetLockKeyKind(t);
                bool locked = key >= 0 && g.GetBurnedTriples(key) == 0;
                Assert.That(g.IsLockedNow(t), Is.EqualTo(locked), $"{where}: замок плитки {t}");
                bool acc = cover == 0 && !locked;
                Assert.That(g.IsAccessible(t), Is.EqualTo(acc), $"{where}: доступность плитки {t}");
                if (acc) accessible++;

                // Без «Отмены» перекрытие только убывает: «?» рубашкой вверх ⇔ скрытая и всё ещё закрыта.
                Assert.That(g.IsFaceDown(t), Is.EqualTo(b.IsHidden(t) && cover > 0), $"{where}: «?» плитки {t}");
                Assert.That(g.HasIntactIce(t), Is.EqualTo(b.HasIce(t) && !brokenIce.Contains(t)), $"{where}: лёд плитки {t}");
            }
            Assert.That(g.TilesOnBoard, Is.EqualTo(onBoard), $"{where}: TilesOnBoard");
            Assert.That(g.AccessibleCount, Is.EqualTo(accessible), $"{where}: AccessibleCount");

            // Лоток: виды подряд, счётчики по видам, сгоревшие тройки.
            int trayTotal = 0;
            var seenKinds = new HashSet<int>();
            int prevKind = -1;
            for (int s = 0; s < g.TrayCount; s++)
            {
                int k = b.GetKind(g.GetTrayTile(s));
                if (k != prevKind)
                {
                    Assert.That(seenKinds.Add(k), Is.True, $"{where}: вид {k} в лотке не подряд");
                    prevKind = k;
                }
            }
            for (int k = 0; k < Board.MaxKinds; k++)
            {
                trayTotal += g.GetTrayCountOfKind(k);
                Assert.That(g.GetTrayCountOfKind(k), Is.EqualTo(takenOfKind[k] % 3), $"{where}: в лотке вида {k}");
                Assert.That(g.GetBurnedTriples(k), Is.EqualTo(takenOfKind[k] / 3), $"{where}: сгорело троек вида {k}");
            }
            Assert.That(g.TrayCount, Is.EqualTo(trayTotal), $"{where}: TrayCount");
        }

        private static ISet<int> BrokenIce(GameState g)
        {
            var set = new HashSet<int>();
            for (int t = 0; t < g.Board.TileCount; t++)
            {
                if (g.Board.HasIce(t) && !g.HasIntactIce(t)) set.Add(t);
            }
            return set;
        }

        [TestCase(TestLevels.Example01)]
        [TestCase(TestLevels.Example02)]
        [TestCase(TestLevels.Example03)]
        [TestCase(TestLevels.Example04)]
        public void RandomGames_CountersMatchFullRecount(string file)
        {
            GameState g = TestLevels.NewGame(TestLevels.LoadExample(file));
            var rng = new Random(20261128);
            var buffer = new int[g.Board.TileCount];
            var brokenIce = new HashSet<int>();
            AssertInvariants(g, brokenIce, "старт");

            for (int game = 0; game < 60; game++)
            {
                GameSnapshot snap = null;
                ISet<int> snapIce = null;
                int step = 0;
                while (g.Status == GameStatus.Playing)
                {
                    int count = g.CopyAccessibleTiles(buffer);
                    int t = buffer[rng.Next(count)];
                    if (g.Tap(t) == TapResult.IceBroken) brokenIce.Add(t);
                    step++;
                    AssertInvariants(g, brokenIce, $"партия {game}, ход {step}");
                    if (step == 4)
                    {
                        snap = g.CreateSnapshot();
                        snapIce = new HashSet<int>(brokenIce);
                    }
                }
                if (snap != null)
                {
                    g.RestoreFrom(snap);
                    brokenIce = new HashSet<int>(snapIce);
                    AssertInvariants(g, brokenIce, $"партия {game}, RestoreFrom");
                    Assert.That(BrokenIce(g), Is.EquivalentTo(brokenIce));
                }
                g.Reset();
                brokenIce.Clear();
                AssertInvariants(g, brokenIce, $"партия {game}, Reset");
            }
        }

        /// <summary>
        /// Сценарий P1-1: 3 открытые плитки вида 1 и 3 открытые плитки вида 0, запертые ключом 1.
        /// После сгоревшего ключа Reset должен снова считать замки закрытыми.
        /// </summary>
        [Test]
        public void Reset_AfterKeyBurned_LocksClosedAgain()
        {
            var tiles = new List<string>
            {
                TestLevels.Tile(0, 0, 0, 1), TestLevels.Tile(2, 0, 0, 1), TestLevels.Tile(4, 0, 0, 1),
                TestLevels.Tile(0, 2, 0, 0, "{ \"lock\": { \"keyKind\": 1 } }"),
                TestLevels.Tile(2, 2, 0, 0, "{ \"lock\": { \"keyKind\": 1 } }"),
                TestLevels.Tile(4, 2, 0, 0, "{ \"lock\": { \"keyKind\": 1 } }")
            };
            GameState g = TestLevels.NewGame(TestLevels.ParseOnly(TestLevels.Level(2, tiles, "[\"lock\"]")));
            Assert.That(g.AccessibleCount, Is.EqualTo(3));
            g.Tap(0); g.Tap(1); g.Tap(2);
            Assert.That(g.AccessibleCount, Is.EqualTo(3), "замки открылись, ключи ушли");

            g.Reset();
            Assert.That(g.IsLockedNow(3), Is.True);
            Assert.That(g.AccessibleCount, Is.EqualTo(3), "после Reset доступны только 3 ключа");
            AssertInvariants(g, new HashSet<int>(), "Reset");

            g.Tap(0); g.Tap(1); g.Tap(2);
            Assert.That(g.AccessibleCount, Is.EqualTo(3), "замки открываются второй раз без двойного счёта");
            AssertInvariants(g, new HashSet<int>(), "второе сгорание ключа");
        }

        /// <summary>Запертая плитка открывается (перекрытие снято) уже после своего замка — ветка UncoverBelow.</summary>
        [Test]
        public void LockedTile_UncoveredAfterLockOpened_BecomesAccessible()
        {
            var tiles = new List<string>
            {
                TestLevels.Tile(0, 0, 0, 1), TestLevels.Tile(2, 0, 0, 1), TestLevels.Tile(4, 0, 0, 1),
                TestLevels.Tile(0, 4, 0, 0, "{ \"lock\": { \"keyKind\": 1 } }"), // 3, под плиткой 6
                TestLevels.Tile(2, 4, 0, 0, "{ \"lock\": { \"keyKind\": 1 } }"),
                TestLevels.Tile(4, 4, 0, 0, "{ \"lock\": { \"keyKind\": 1 } }"),
                TestLevels.Tile(0, 4, 1, 2)                                       // 6, накрывает 3
            };
            GameState g = TestLevels.NewGame(TestLevels.ParseOnly(TestLevels.Level(3, tiles, "[\"lock\"]")));
            g.Tap(0); g.Tap(1); g.Tap(2); // замки открыты, плитка 3 ещё закрыта
            Assert.That(g.IsLockedNow(3), Is.False);
            Assert.That(g.IsAccessible(3), Is.False);
            AssertInvariants(g, new HashSet<int>(), "после ключа");

            g.Tap(6);
            Assert.That(g.IsAccessible(3), Is.True);
            AssertInvariants(g, new HashSet<int>(), "после снятия перекрытия");
            Assert.That(g.AccessibleCount, Is.EqualTo(3));
        }
    }
}
