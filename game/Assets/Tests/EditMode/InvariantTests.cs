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
        /// <summary>
        /// Сверить всё, что GameState хранит инкрементально, с пересчётом с нуля.
        /// brokenIce != null — строгий режим для партий только из тапов (лёд и «?» однозначны);
        /// null — общий режим для партий с бустерами, вторым шансом и «Отменой».
        /// </summary>
        internal static void AssertInvariants(GameState g, ISet<int> brokenIce, string where)
        {
            Board b = g.Board;
            int n = b.TileCount;
            int onBoard = 0, accessible = 0;
            var total = new int[Board.MaxKinds];
            var onBoardOfKind = new int[Board.MaxKinds];
            var bufferOfKind = new int[Board.MaxKinds];
            var currentKinds = new int[Board.MaxKinds];
            for (int t = 0; t < n; t++)
            {
                total[b.GetKind(t)]++;
                currentKinds[g.GetKind(t)]++;
                Assert.That(g.IsOnBoard(t) && g.IsInBuffer(t), Is.False, $"{where}: плитка {t} и на поле, и в буфере");
                if (g.IsInBuffer(t)) bufferOfKind[g.GetKind(t)]++;
                if (!g.IsOnBoard(t)) continue;
                onBoard++;
                onBoardOfKind[g.GetKind(t)]++;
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

                if (brokenIce != null)
                {
                    // Только тапы: перекрытие лишь убывает — «?» рубашкой вверх ⇔ скрытая и всё ещё закрыта.
                    Assert.That(g.IsFaceDown(t), Is.EqualTo(b.IsHidden(t) && cover > 0), $"{where}: «?» плитки {t}");
                    Assert.That(g.HasIntactIce(t), Is.EqualTo(b.HasIce(t) && !brokenIce.Contains(t)), $"{where}: лёд плитки {t}");
                }
                else
                {
                    // С «Отменой» перевёрнутая «?» может снова оказаться закрытой, но открытая рубашкой вверх не бывает.
                    if (g.IsFaceDown(t)) Assert.That(b.IsHidden(t) && cover > 0, $"{where}: «?» плитки {t}");
                    if (g.HasIntactIce(t)) Assert.That(b.HasIce(t), $"{where}: лёд плитки {t}");
                }
            }
            Assert.That(g.TilesOnBoard, Is.EqualTo(onBoard), $"{where}: TilesOnBoard");
            Assert.That(g.AccessibleCount, Is.EqualTo(accessible), $"{where}: AccessibleCount");
            Assert.That(currentKinds, Is.EqualTo(total), $"{where}: набор видов изменился");

            // Буфер.
            Assert.That(g.BufferCount, Is.InRange(0, GameState.BufferCapacity));
            for (int i = 0; i < g.BufferCount; i++)
                Assert.That(g.IsInBuffer(g.GetBufferTile(i)), $"{where}: буфер[{i}]");
            int inBufferFlags = 0;
            for (int t = 0; t < n; t++) if (g.IsInBuffer(t)) inBufferFlags++;
            Assert.That(inBufferFlags, Is.EqualTo(g.BufferCount), $"{where}: BufferCount");

            // Лоток: виды подряд, не больше 2 каждого, баланс видов.
            Assert.That(g.TrayCount, Is.InRange(0, g.TrayCapacity));
            var seenKinds = new HashSet<int>();
            int prevKind = -1;
            var trayOfKind = new int[Board.MaxKinds];
            for (int s = 0; s < g.TrayCount; s++)
            {
                int k = g.GetKind(g.GetTrayTile(s));
                trayOfKind[k]++;
                Assert.That(g.IsOnBoard(g.GetTrayTile(s)) || g.IsInBuffer(g.GetTrayTile(s)), Is.False, $"{where}: плитка лотка на поле");
                if (k != prevKind)
                {
                    Assert.That(seenKinds.Add(k), Is.True, $"{where}: вид {k} в лотке не подряд");
                    prevKind = k;
                }
            }
            int trayTotal = 0;
            for (int k = 0; k < Board.MaxKinds; k++)
            {
                trayTotal += g.GetTrayCountOfKind(k);
                Assert.That(g.GetTrayCountOfKind(k), Is.EqualTo(trayOfKind[k]), $"{where}: счётчик лотка вида {k}");
                Assert.That(trayOfKind[k], Is.LessThanOrEqualTo(2), $"{where}: в лотке 3 плитки вида {k}");
                Assert.That(onBoardOfKind[k] + trayOfKind[k] + bufferOfKind[k] + 3 * g.GetBurnedTriples(k), Is.EqualTo(total[k]),
                    $"{where}: баланс вида {k}");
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
        /// Случайные партии со всеми действиями §7.6: тап (поле и буфер), «Отмена», «Подсказка», «Перемешать», «+1 слот»,
        /// второй шанс, отказ. После каждого действия — полный пересчёт; снимок посреди партии восстанавливается точно.
        /// </summary>
        [TestCase(TestLevels.Example01)]
        [TestCase(TestLevels.Example02)]
        [TestCase(TestLevels.Example03)]
        [TestCase(TestLevels.Example04)]
        public void RandomGamesWithBoosters_CountersMatchFullRecount(string file)
        {
            var board = new Board(TestLevels.LoadExample(file));
            var g = new GameState(board) { SecondChanceLimit = 2 };
            var rng = new Random(77);
            var shuffleRng = new SplitMixRandom(77);
            var buffer = new int[board.TileCount];
            var keyA = new ulong[g.StateKeyLength];
            var keyB = new ulong[g.StateKeyLength];
            GameSnapshot snap = g.CreateSnapshot();
            var outcomes = new Dictionary<GameStatus, int>();

            for (int game = 0; game < 40; game++)
            {
                g.Reset();
                int step = 0;
                bool snapped = false;
                int snapTray = 0, snapBuffer = 0, snapUndo = 0;
                while ((g.Status == GameStatus.Playing || g.Status == GameStatus.Overflow) && step < 400)
                {
                    step++;
                    string where = $"партия {game}, шаг {step}";
                    if (g.Status == GameStatus.Overflow)
                    {
                        int r = rng.Next(3);
                        if (r == 0 && g.CanUseSecondChance) g.UseSecondChance();
                        else if (r == 1 && g.CanUseExtraSlot) g.UseExtraSlot();
                        else if (!g.UseSecondChance() && !g.UseExtraSlot()) g.DeclineRescue();
                        AssertInvariants(g, null, where + " (Overflow)");
                        continue;
                    }
                    int roll = rng.Next(100);
                    if (roll < 8 && g.CanUndo) g.Undo();
                    else if (roll < 12 && g.CanUseHint) g.UseHint();
                    else if (roll < 15 && g.CanShuffle) g.Shuffle(shuffleRng);
                    else if (roll < 17 && g.CanUseExtraSlot) g.UseExtraSlot();
                    else if (g.BufferCount > 0 && roll < 40) g.Tap(g.GetBufferTile(rng.Next(g.BufferCount)));
                    else
                    {
                        int n = g.CopyAccessibleTiles(buffer);
                        if (n == 0) Assert.That(g.BufferCount, Is.GreaterThan(0), where + ": нет хода в Playing");
                        else g.Tap(buffer[rng.Next(n)]);
                    }
                    AssertInvariants(g, null, where);
                    if (g.Status == GameStatus.Playing && g.UsedBoosters)
                        Assert.That(g.AreLockKeysReachable(), where + ": ключи замков недостижимы");

                    if (!snapped && step == 6 && g.Status == GameStatus.Playing)
                    {
                        g.CaptureTo(snap);
                        g.WriteStateKey(keyA);
                        snapTray = g.TrayCount; snapBuffer = g.BufferCount; snapUndo = g.UndoDepth;
                        snapped = true;
                    }
                }
                outcomes.TryGetValue(g.Status, out int c);
                outcomes[g.Status] = c + 1;
                if (snapped)
                {
                    g.RestoreFrom(snap);
                    g.WriteStateKey(keyB);
                    Assert.That(keyB, Is.EqualTo(keyA));
                    Assert.That(g.TrayCount, Is.EqualTo(snapTray));
                    Assert.That(g.BufferCount, Is.EqualTo(snapBuffer));
                    Assert.That(g.UndoDepth, Is.EqualTo(snapUndo));
                    AssertInvariants(g, null, $"партия {game}, RestoreFrom");
                }
            }
            TestContext.WriteLine($"{file}: " + string.Join(", ", outcomes));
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
