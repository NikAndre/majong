using System.Collections.Generic;
using NUnit.Framework;
using TileMatch.Core.Levels;
using TileMatch.Core.Rules;

namespace TileMatch.Core.Tests
{
    /// <summary>Лоток, сгорание, состояния партии, тупик и механики (§6, §7).</summary>
    public sealed class GameRulesTests
    {
        private static int[] Tray(GameState g)
        {
            var r = new int[g.TrayCount];
            for (int i = 0; i < r.Length; i++) r[i] = g.GetTrayTile(i);
            return r;
        }

        // ------------------------------------------------------------ лоток и сгорание

        [Test]
        public void Tray_SameKindStaysTogether_ElseAppendsRight()
        {
            // Плитки вида k: k, k+8, k+16.
            GameState g = TestLevels.NewGame(TestLevels.ParseOnly(TestLevels.FlatEightKinds()));
            var listener = new RecordingListener();
            g.Listener = listener;

            g.Tap(0);  // A
            g.Tap(1);  // B
            g.Tap(8);  // A встаёт за A
            Assert.That(Tray(g), Is.EqualTo(new[] { 0, 8, 1 }));
            g.Tap(2);  // C в конец
            g.Tap(9);  // B за B
            Assert.That(Tray(g), Is.EqualTo(new[] { 0, 8, 1, 9, 2 }));
            Assert.That(listener.Events[listener.Events.Count - 1], Is.EqualTo("tray 9@3"));

            g.Tap(16); // третья A — сгорает, остальные сдвигаются влево
            Assert.That(Tray(g), Is.EqualTo(new[] { 1, 9, 2 }));
            Assert.That(g.GetTrayCountOfKind(0), Is.EqualTo(0));
            Assert.That(g.GetBurnedTriples(0), Is.EqualTo(1));
            Assert.That(listener.Events, Does.Contain("burn 0 [0,8,16]@0 s=0"));
            Assert.That(g.Status, Is.EqualTo(GameStatus.Playing));
        }

        [Test]
        public void Burn_MiddleGroup_ShiftsLeft()
        {
            GameState g = TestLevels.NewGame(TestLevels.ParseOnly(TestLevels.FlatEightKinds()));
            g.Tap(0); g.Tap(1); g.Tap(2); g.Tap(9); g.Tap(17);
            Assert.That(Tray(g), Is.EqualTo(new[] { 0, 2 }));
        }

        [Test]
        public void Overflow_WhenTrayFullAfterMove()
        {
            GameState g = TestLevels.NewGame(TestLevels.ParseOnly(TestLevels.FlatEightKinds()));
            var listener = new RecordingListener();
            g.Listener = listener;
            for (int t = 0; t < 6; t++)
            {
                g.Tap(t);
                Assert.That(g.Status, Is.EqualTo(GameStatus.Playing));
            }
            Assert.That(g.Tap(6), Is.EqualTo(TapResult.Taken));
            Assert.That(g.TrayCount, Is.EqualTo(7));
            Assert.That(g.Status, Is.EqualTo(GameStatus.Overflow));
            Assert.That(g.LossReason, Is.EqualTo(LossReason.None), "Overflow — ещё не проигрыш");
            Assert.That(listener.Events[listener.Events.Count - 1], Is.EqualTo("overflow"));

            Assert.That(g.Tap(7), Is.EqualTo(TapResult.Ignored), "в Overflow тапы не принимаются");
            Assert.That(g.DeclineRescue(), Is.True);
            Assert.That(g.Status, Is.EqualTo(GameStatus.Lost));
            Assert.That(g.LossReason, Is.EqualTo(LossReason.Overflow));
            Assert.That(listener.Events[listener.Events.Count - 1], Is.EqualTo("lost Overflow"));
        }

        [Test]
        public void Overflow_CheckedAfterBurn()
        {
            // Шесть плиток парами, седьмая собирает тройку: миг «7 в лотке до сгорания» — не переполнение (§7, п. 7).
            GameState g = TestLevels.NewGame(TestLevels.ParseOnly(TestLevels.FlatEightKinds()));
            foreach (int t in new[] { 0, 8, 1, 9, 2, 10 }) g.Tap(t);
            Assert.That(g.TrayCount, Is.EqualTo(6));
            g.Tap(16);
            Assert.That(g.TrayCount, Is.EqualTo(4));
            Assert.That(g.Status, Is.EqualTo(GameStatus.Playing));
        }

        [Test]
        public void Combo_CountsBurnsWithEmptyTray()
        {
            GameState g = TestLevels.NewGame(TestLevels.ParseOnly(TestLevels.FlatEightKinds()));
            g.Tap(0); g.Tap(8); g.Tap(16);
            Assert.That(g.ComboStreak, Is.EqualTo(1));
            g.Tap(1); g.Tap(9); g.Tap(17);
            Assert.That(g.ComboStreak, Is.EqualTo(2));
            g.Tap(2); g.Tap(10); g.Tap(3); g.Tap(18);
            Assert.That(g.ComboStreak, Is.EqualTo(0), "после сгорания в лотке осталась плитка");
        }

        [Test]
        public void Combo_DisabledInLevel_StaysZero()
        {
            GameState g = TestLevels.NewGame(TestLevels.ParseOnly(TestLevels.FlatEightKinds("\"combo\": { \"enabled\": false }")));
            g.Tap(0); g.Tap(8); g.Tap(16);
            Assert.That(g.ComboStreak, Is.EqualTo(0));
        }

        [Test]
        public void Abandon_IsLostWithReason()
        {
            GameState g = TestLevels.NewGame(TestLevels.ParseOnly(TestLevels.FlatEightKinds()));
            Assert.That(g.Abandon(), Is.True);
            Assert.That(g.Status, Is.EqualTo(GameStatus.Lost));
            Assert.That(g.LossReason, Is.EqualTo(LossReason.Abandoned));
            Assert.That(g.Abandon(), Is.False);
        }

        // ------------------------------------------------------------ победа

        [Test]
        public void Example01_PlayedToWin()
        {
            LevelDefinition level = TestLevels.LoadExample(TestLevels.Example01);
            GameState g = TestLevels.NewGame(level);
            var listener = new RecordingListener();
            g.Listener = listener;

            // Шаги обучения (0, 5, 7 — вид 0), затем виды 1 и 2.
            foreach (TutorialStep step in level.Tutorial.Steps) Assert.That(g.Tap(step.Tile), Is.EqualTo(TapResult.Taken));
            Assert.That(g.GetBurnedTriples(0), Is.EqualTo(1));
            Assert.That(g.TrayCount, Is.EqualTo(0));
            foreach (int t in new[] { 1, 3, 8, 2, 4 })
            {
                Assert.That(g.Tap(t), Is.EqualTo(TapResult.Taken));
                Assert.That(g.Status, Is.EqualTo(GameStatus.Playing));
            }
            Assert.That(g.Tap(6), Is.EqualTo(TapResult.Taken));

            Assert.That(g.Status, Is.EqualTo(GameStatus.Won));
            Assert.That(g.TilesOnBoard, Is.EqualTo(0));
            Assert.That(g.TrayCount, Is.EqualTo(0));
            Assert.That(g.ComboStreak, Is.EqualTo(0), "в примере 01 комбо выключено");
            Assert.That(listener.Events[listener.Events.Count - 1], Is.EqualTo("won"));
            Assert.That(listener.Events.FindAll(e => e == "won").Count, Is.EqualTo(1));
            Assert.That(g.Tap(0), Is.EqualTo(TapResult.Ignored));
        }

        [Test]
        public void Example04_OrderWinsWithoutClearingBoard()
        {
            LevelDefinition level = TestLevels.LoadExample(TestLevels.Example04);
            GameState g = TestLevels.NewGame(level);
            Assert.That(TestSolver.Solve(g, 2_000_000, out List<int> moves), Is.True, "решение не найдено");
            Assert.That(g.Status, Is.EqualTo(GameStatus.Won));
            Assert.That(g.GetBurnedTriples(0), Is.GreaterThanOrEqualTo(3));
            Assert.That(g.GetBurnedTriples(1), Is.GreaterThanOrEqualTo(1));
        }

        [TestCase(TestLevels.Example02)]
        [TestCase(TestLevels.Example03)]
        public void Example_SolvableByCoreRules(string file)
        {
            GameState g = TestLevels.NewGame(TestLevels.LoadExample(file));
            Assert.That(TestSolver.Solve(g, 2_000_000, out _), Is.True, "решение не найдено");
            Assert.That(g.Status, Is.EqualTo(GameStatus.Won));
            Assert.That(g.TilesOnBoard, Is.EqualTo(0));
        }

        // ------------------------------------------------------------ тупик

        /// <summary>
        /// Уровень в обход валидатора: третья плитка-ключ вида 1 лежит под запертой плиткой,
        /// все плитки вида 0 заперты ключом 1.
        /// </summary>
        private static string DeadlockJson() => TestLevels.Level(2, new[]
        {
            TestLevels.Tile(0, 0, 0, 1),                                  // 0 ключ
            TestLevels.Tile(2, 0, 0, 1),                                  // 1 ключ
            TestLevels.Tile(4, 0, 0, 1),                                  // 2 ключ под замком
            TestLevels.Tile(0, 4, 0, 0, "{ \"lock\": { \"keyKind\": 1 } }"), // 3
            TestLevels.Tile(2, 4, 0, 0, "{ \"lock\": { \"keyKind\": 1 } }"), // 4
            TestLevels.Tile(4, 0, 1, 0, "{ \"lock\": { \"keyKind\": 1 } }")  // 5 накрывает 2
        }, "[\"lock\"]");

        [Test]
        public void Deadlock_IsLost()
        {
            GameState g = TestLevels.NewGame(TestLevels.ParseOnly(DeadlockJson()));
            var listener = new RecordingListener();
            g.Listener = listener;

            Assert.That(g.Tap(5), Is.EqualTo(TapResult.Locked));
            Assert.That(g.Tap(3), Is.EqualTo(TapResult.Locked));
            g.Tap(0);
            Assert.That(g.Status, Is.EqualTo(GameStatus.Playing));
            g.Tap(1);
            Assert.That(g.TrayCount, Is.EqualTo(2));
            Assert.That(g.AccessibleCount, Is.EqualTo(0));
            Assert.That(g.Status, Is.EqualTo(GameStatus.Lost));
            Assert.That(g.LossReason, Is.EqualTo(LossReason.Deadlock));
            Assert.That(listener.Events[listener.Events.Count - 1], Is.EqualTo("lost Deadlock"));
        }

        [Test]
        public void Deadlock_LevelRejectedByLoader()
        {
            LevelLoadResult r = LevelLoader.Load(DeadlockJson());
            Assert.That(r.Status, Is.EqualTo(LevelLoadStatus.Invalid));
            Assert.That(r.Issues[0].Code, Is.EqualTo(LevelIssueCode.LockKeysUnreachable), r.ToString());
        }

        // ------------------------------------------------------------ механики

        [Test]
        public void Ice_FirstTapBreaks_SecondTakes()
        {
            GameState g = TestLevels.NewGame(TestLevels.LoadExample(TestLevels.Example03));
            var listener = new RecordingListener();
            g.Listener = listener;
            const int ice = 20; // (1,1,z1), вид 0, лёд, открыта

            Assert.That(g.IsAccessible(ice), Is.True);
            Assert.That(g.HasIntactIce(ice), Is.True);
            Assert.That(g.Tap(ice), Is.EqualTo(TapResult.IceBroken));
            Assert.That(g.IsOnBoard(ice), Is.True);
            Assert.That(g.TrayCount, Is.EqualTo(0));
            Assert.That(g.HasIntactIce(ice), Is.False);
            Assert.That(listener.Events, Is.EqualTo(new[] { "ice 20" }));

            Assert.That(g.Tap(ice), Is.EqualTo(TapResult.Taken));
            Assert.That(g.TrayCount, Is.EqualTo(1));
        }

        [Test]
        public void Ice_ClosedIceTileCannotBeBroken()
        {
            GameState g = TestLevels.NewGame(TestLevels.LoadExample(TestLevels.Example03));
            const int closedIce = 0 + 4; // плитка 4 (8,0,z0) под плиткой 23 (7,1,z1)
            Assert.That(g.Tap(closedIce), Is.EqualTo(TapResult.Blocked));
            Assert.That(g.HasIntactIce(closedIce), Is.True);
        }

        [Test]
        public void Hidden_RevealsWhenOpened_AndStaysRevealed()
        {
            GameState g = TestLevels.NewGame(TestLevels.LoadExample(TestLevels.Example03));
            var listener = new RecordingListener();
            g.Listener = listener;
            const int hidden = 6; // (2,2,z0) под 20, 21, 28

            Assert.That(g.IsFaceDown(hidden), Is.True);
            Assert.That(g.IsKindKnown(hidden), Is.False);
            g.Tap(20); g.Tap(20); // лёд, затем взять
            g.Tap(21);
            Assert.That(g.IsFaceDown(hidden), Is.True);
            g.Tap(28);
            Assert.That(g.IsFaceDown(hidden), Is.False);
            Assert.That(g.IsAccessible(hidden), Is.True);
            int open = listener.Events.IndexOf("open 6");
            Assert.That(open, Is.GreaterThanOrEqualTo(0));
            Assert.That(listener.Events[open + 1], Is.EqualTo("reveal 6"));
        }

        [Test]
        public void Lock_OpenLockedTileRespondsLocked_UntilKeyTripleBurns()
        {
            GameState g = TestLevels.NewGame(TestLevels.LoadExample(TestLevels.Example04));
            var listener = new RecordingListener();
            g.Listener = listener;

            Assert.That(g.Tap(32), Is.EqualTo(TapResult.Taken)); // ключ вида 2, открывает 25 и 26
            Assert.That(g.IsOpen(25), Is.True);
            Assert.That(g.IsLockedNow(25), Is.True);
            Assert.That(g.IsAccessible(25), Is.False);
            int before = g.ActionCount;
            Assert.That(g.Tap(25), Is.EqualTo(TapResult.Locked));
            Assert.That(g.ActionCount, Is.EqualTo(before), "«заперто» состояние не меняет");

            g.Tap(23); // открывает ключ 4
            g.Tap(4);
            g.Tap(28); // открывает ключ 15
            g.Tap(15); // третья плитка вида 2 — тройка сгорает, замки открываются
            Assert.That(g.GetBurnedTriples(2), Is.EqualTo(1));
            Assert.That(listener.Events, Does.Contain("unlock 2"));
            Assert.That(g.IsAccessible(25), Is.True);
            Assert.That(g.IsAccessible(26), Is.True);
            Assert.That(g.Tap(25), Is.EqualTo(TapResult.Taken));
        }

        // ------------------------------------------------------------ снимок

        [Test]
        public void Snapshot_RestoresExactState()
        {
            GameState g = TestLevels.NewGame(TestLevels.LoadExample(TestLevels.Example03));
            g.Tap(20);
            GameSnapshot s = g.CreateSnapshot();
            var keyBefore = new ulong[g.StateKeyLength];
            g.WriteStateKey(keyBefore);

            g.Tap(20); g.Tap(21); g.Tap(28); g.Tap(29);
            Assert.That(g.TrayCount, Is.EqualTo(4));

            var listener = new RecordingListener();
            g.Listener = listener;
            g.RestoreFrom(s);
            Assert.That(listener.Events, Is.Empty, "восстановление событий не шлёт");
            Assert.That(g.TrayCount, Is.EqualTo(0));
            Assert.That(g.IsOnBoard(20), Is.True);
            Assert.That(g.HasIntactIce(20), Is.False);
            Assert.That(g.IsFaceDown(6), Is.True);
            Assert.That(g.ActionCount, Is.EqualTo(1));
            var keyAfter = new ulong[g.StateKeyLength];
            g.WriteStateKey(keyAfter);
            Assert.That(keyAfter, Is.EqualTo(keyBefore));

            // Повтор тех же ходов после восстановления даёт то же самое.
            g.Tap(20); g.Tap(21); g.Tap(28); g.Tap(29);
            Assert.That(g.TrayCount, Is.EqualTo(4));
            Assert.That(g.IsFaceDown(6), Is.False);
        }

        [Test]
        public void Snapshot_FromOtherBoard_Throws()
        {
            LevelDefinition level = TestLevels.LoadExample(TestLevels.Example01);
            GameState a = TestLevels.NewGame(level);
            GameState b = TestLevels.NewGame(level); // другой Board
            Assert.Throws<System.ArgumentException>(() => b.RestoreFrom(a.CreateSnapshot()));
        }

        [Test]
        public void Reset_ReturnsToStart()
        {
            GameState g = TestLevels.NewGame(TestLevels.LoadExample(TestLevels.Example01));
            g.Tap(0); g.Tap(1);
            g.Reset();
            Assert.That(g.TrayCount, Is.EqualTo(0));
            Assert.That(g.TilesOnBoard, Is.EqualTo(9));
            Assert.That(g.Status, Is.EqualTo(GameStatus.Playing));
        }
    }
}
