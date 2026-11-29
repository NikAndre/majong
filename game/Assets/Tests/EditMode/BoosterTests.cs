using System.Collections.Generic;
using NUnit.Framework;
using TileMatch.Core.Levels;
using TileMatch.Core.Rules;

namespace TileMatch.Core.Tests
{
    /// <summary>Бустеры, второй шанс, «Отмена», «подсказать ход» и состояние Overflow (§7.6).</summary>
    public sealed class BoosterTests
    {
        // FlatEightKinds: 24 открытые плитки, вид плитки i — i % 8; плитки вида k: k, k+8, k+16.

        private static GameState Flat(RecordingListener listener = null)
        {
            GameState g = TestLevels.NewGame(TestLevels.ParseOnly(TestLevels.FlatEightKinds()));
            g.Listener = listener;
            return g;
        }

        private static int[] Tray(GameState g)
        {
            var r = new int[g.TrayCount];
            for (int i = 0; i < r.Length; i++) r[i] = g.GetTrayTile(i);
            return r;
        }

        private static int[] Buffer(GameState g)
        {
            var r = new int[g.BufferCount];
            for (int i = 0; i < r.Length; i++) r[i] = g.GetBufferTile(i);
            return r;
        }

        private static void Check(GameState g, string where) => InvariantTests.AssertInvariants(g, null, where);

        /// <summary>Тапы 0..6 — семь разных видов, лоток полон → Overflow.</summary>
        private static GameState FlatOverflow(RecordingListener listener = null)
        {
            GameState g = Flat(listener);
            for (int t = 0; t < 7; t++) g.Tap(t);
            Assert.That(g.Status, Is.EqualTo(GameStatus.Overflow));
            return g;
        }

        // ------------------------------------------------------------ «Отмена»

        [Test]
        public void Undo_ReturnsTakenTilesInReverseOrder()
        {
            var l = new RecordingListener();
            GameState g = Flat(l);
            Assert.That(g.CanUndo, Is.False);
            g.Tap(0);
            g.Tap(1);
            g.Tap(8);
            Assert.That(Tray(g), Is.EqualTo(new[] { 0, 8, 1 }));

            Assert.That(g.Undo(), Is.True);
            Assert.That(Tray(g), Is.EqualTo(new[] { 0, 1 }));
            Assert.That(g.IsOnBoard(8), Is.True);
            Assert.That(l.Events[l.Events.Count - 1], Is.EqualTo("return 8@-1"));
            g.Undo();
            g.Undo();
            Assert.That(g.TrayCount, Is.EqualTo(0));
            Assert.That(g.TilesOnBoard, Is.EqualTo(24));
            Assert.That(g.AccessibleCount, Is.EqualTo(24));
            Assert.That(g.CanUndo, Is.False);
            Assert.That(g.UsedBoosters, Is.True);
            Check(g, "после трёх отмен");
        }

        [Test]
        public void Undo_DoesNotCrossBurn()
        {
            GameState g = Flat();
            g.Tap(0); g.Tap(8); g.Tap(16);
            Assert.That(g.CanUndo, Is.False, "сгорание обнуляет историю");
            g.Tap(1);
            Assert.That(g.UndoDepth, Is.EqualTo(1));
            g.Undo();
            Assert.That(g.CanUndo, Is.False);
            Assert.That(g.GetBurnedTriples(0), Is.EqualTo(1));
            Assert.That(g.IsOnBoard(16), Is.False);
            Assert.That(g.ComboStreak, Is.EqualTo(1), "s восстановлен (сгорание было до отменённого хода)");
        }

        [Test]
        public void Undo_IceBreakIsSeparateAction()
        {
            var l = new RecordingListener();
            GameState g = TestLevels.NewGame(TestLevels.LoadExample(TestLevels.Example03));
            g.Listener = l;
            g.Tap(20); // лёд
            g.Tap(20); // взять
            g.Undo();
            Assert.That(g.IsOnBoard(20), Is.True);
            Assert.That(g.HasIntactIce(20), Is.False, "плитка возвращается без льда");
            g.Undo();
            Assert.That(g.HasIntactIce(20), Is.True, "следующее нажатие возвращает лёд");
            Assert.That(l.Events[l.Events.Count - 1], Is.EqualTo("ice-back 20"));
            Check(g, "лёд вернулся");
        }

        [Test]
        public void Undo_ClosesTileAgain_HiddenStaysRevealed()
        {
            var l = new RecordingListener();
            GameState g = TestLevels.NewGame(TestLevels.LoadExample(TestLevels.Example03));
            g.Listener = l;
            g.Tap(20); g.Tap(20); g.Tap(21); g.Tap(28); // «?» 6 открылась и перевернулась
            Assert.That(g.IsFaceDown(6), Is.False);
            Assert.That(g.IsAccessible(6), Is.True);

            g.Undo(); // 28 вернулась и снова накрыла 6
            Assert.That(g.IsOpen(6), Is.False);
            Assert.That(g.IsFaceDown(6), Is.False, "перевёрнутая «?» остаётся перевёрнутой");
            Assert.That(l.Events, Does.Contain("close 6"));
            Check(g, "отмена над «?»");
        }

        [Test]
        public void Undo_NotAvailableInOverflow_AndKeepsExtraSlot()
        {
            GameState g = FlatOverflow();
            Assert.That(g.CanUndo, Is.False);
            Assert.That(g.Undo(), Is.False);

            g.UseExtraSlot();
            Assert.That(g.Status, Is.EqualTo(GameStatus.Playing));
            Assert.That(g.CanUndo, Is.True, "«+1 слот» историю не трогает");
            g.Undo();
            Assert.That(g.TrayCapacity, Is.EqualTo(8), "лоток после «Отмены» остаётся на 8 мест");
        }

        [Test]
        public void Undo_TakeFromBuffer_ReturnsToSameBufferSlot()
        {
            var l = new RecordingListener();
            GameState g = FlatOverflow(l);
            g.UseSecondChance(); // одиночки 0, 1, 2 → буфер
            Assert.That(Buffer(g), Is.EqualTo(new[] { 0, 1, 2 }));
            Assert.That(g.Tap(1), Is.EqualTo(TapResult.Taken));
            Assert.That(Buffer(g), Is.EqualTo(new[] { 0, 2 }));
            Assert.That(Tray(g), Is.EqualTo(new[] { 3, 4, 5, 6, 1 }));
            g.Undo();
            Assert.That(Buffer(g), Is.EqualTo(new[] { 0, 1, 2 }));
            Assert.That(Tray(g), Is.EqualTo(new[] { 3, 4, 5, 6 }));
            Assert.That(l.Events[l.Events.Count - 1], Is.EqualTo("return 1@1"));
            Check(g, "отмена взятия из буфера");
        }

        // ------------------------------------------------------------ «+1 слот»

        [Test]
        public void ExtraSlot_FromOverflow_BackToPlaying_OncePerAttempt()
        {
            var l = new RecordingListener();
            GameState g = FlatOverflow(l);
            Assert.That(g.CanUseExtraSlot, Is.True);
            Assert.That(g.UseExtraSlot(), Is.True);
            Assert.That(g.Status, Is.EqualTo(GameStatus.Playing));
            Assert.That(g.TrayCapacity, Is.EqualTo(8));
            Assert.That(l.Events, Does.Contain("capacity 8"));
            Assert.That(g.UseExtraSlot(), Is.False, "не больше раза за попытку");

            g.Tap(7); // восьмой разный вид
            Assert.That(g.Status, Is.EqualTo(GameStatus.Overflow));
            Assert.That(g.TrayCount, Is.EqualTo(8));
            Assert.That(g.CanUseExtraSlot, Is.False);
        }

        [Test]
        public void ExtraSlot_BeforeStart_AndResetClearsIt()
        {
            GameState g = Flat();
            Assert.That(g.UseExtraSlot(), Is.True);
            for (int t = 0; t < 7; t++) g.Tap(t);
            Assert.That(g.Status, Is.EqualTo(GameStatus.Playing), "7 плиток в лотке на 8 мест — не переполнение");
            g.Reset();
            Assert.That(g.TrayCapacity, Is.EqualTo(7));
            Assert.That(g.CanUseExtraSlot, Is.True);
        }

        // ------------------------------------------------------------ второй шанс

        [Test]
        public void SecondChance_SinglesFirst_LeftToRight()
        {
            GameState g = Flat();
            foreach (int t in new[] { 0, 8, 1, 2, 10, 3, 4 }) g.Tap(t);
            Assert.That(Tray(g), Is.EqualTo(new[] { 0, 8, 1, 2, 10, 3, 4 }));
            Assert.That(g.Status, Is.EqualTo(GameStatus.Overflow));

            Assert.That(g.UseSecondChance(), Is.True);
            Assert.That(Buffer(g), Is.EqualTo(new[] { 1, 3, 4 }));
            Assert.That(Tray(g), Is.EqualTo(new[] { 0, 8, 2, 10 }));
            Assert.That(g.Status, Is.EqualTo(GameStatus.Playing));
            Check(g, "второй шанс");
        }

        [Test]
        public void SecondChance_ThenPairs_InSelectionOrder()
        {
            var l = new RecordingListener();
            GameState g = Flat(l);
            foreach (int t in new[] { 0, 8, 1, 9, 2, 10, 3 }) g.Tap(t);
            g.UseSecondChance();
            Assert.That(Buffer(g), Is.EqualTo(new[] { 3, 0, 8 }), "сначала одиночка, затем пара слева");
            Assert.That(Tray(g), Is.EqualTo(new[] { 1, 9, 2, 10 }));
            Assert.That(l.Events, Does.Contain("buffer 3@0"));
            Assert.That(l.Events, Does.Contain("buffer 8@2"));
        }

        [Test]
        public void SecondChance_ResetsComboAndHistory_SetsFlag()
        {
            GameState g = Flat();
            g.Tap(0); g.Tap(8); g.Tap(16); // s = 1
            for (int t = 1; t < 8; t++) g.Tap(t);
            Assert.That(g.Status, Is.EqualTo(GameStatus.Overflow));
            g.UseSecondChance();
            Assert.That(g.ComboStreak, Is.EqualTo(0));
            Assert.That(g.CanUndo, Is.False);
            Assert.That(g.UsedSecondChance, Is.True);
            Assert.That(g.SecondChancesUsed, Is.EqualTo(1));
        }

        [Test]
        public void SecondChance_LimitAndEmptyBuffer()
        {
            GameState g = FlatOverflow();
            Assert.That(g.CanUseSecondChance, Is.True);
            g.UseSecondChance(); // буфер 0,1,2; лоток 3,4,5,6
            g.Tap(7); g.Tap(15); g.Tap(11); // лоток 3,11,4,5,6,7,15 = 7 → Overflow
            Assert.That(g.Status, Is.EqualTo(GameStatus.Overflow));
            Assert.That(g.CanUseSecondChance, Is.False, "лимит 1");

            g.SecondChanceLimit = 2;
            Assert.That(g.CanUseSecondChance, Is.False, "буфер не пуст");
            Assert.That(g.DeclineRescue(), Is.True);
            Assert.That(g.LossReason, Is.EqualTo(LossReason.Overflow));
        }

        [Test]
        public void SecondChance_NotInPlaying()
        {
            GameState g = Flat();
            Assert.That(g.CanUseSecondChance, Is.False);
            Assert.That(g.UseSecondChance(), Is.False);
        }

        [Test]
        public void SecondChance_WinNeedsEmptyBuffer_AndCarriesFlag()
        {
            var l = new RecordingListener();
            GameState g = FlatOverflow(l);
            g.UseSecondChance();
            int guard = 0;
            while (g.Status == GameStatus.Playing && guard++ < 100)
            {
                Assert.That(g.TilesOnBoard > 0 || g.BufferCount > 0, "поле и буфер пусты — должна быть победа");
                int t = g.SuggestMove();
                Assert.That(t, Is.GreaterThanOrEqualTo(0), "нет хода");
                g.Tap(t);
                Check(g, "доигрыш после второго шанса");
            }
            Assert.That(g.Status, Is.EqualTo(GameStatus.Won));
            Assert.That(g.BufferCount, Is.EqualTo(0));
            Assert.That(l.Events[l.Events.Count - 1], Is.EqualTo("won sc=True b=False"));
        }

        // ------------------------------------------------------------ «Подсказка»

        [Test]
        public void Hint_PrefersKindWithMostInTray()
        {
            var l = new RecordingListener();
            GameState g = Flat(l);
            g.Tap(0); g.Tap(1); g.Tap(9);
            Assert.That(g.ChooseHintKind(), Is.EqualTo(1));
            Assert.That(g.UseHint(), Is.True);
            Assert.That(Tray(g), Is.EqualTo(new[] { 0 }));
            Assert.That(g.IsOnBoard(17), Is.False);
            Assert.That(g.GetBurnedTriples(1), Is.EqualTo(1));
            Assert.That(l.Events, Does.Contain("burn 1 [1,9,17]@1 s=0"));
            Assert.That(g.CanUndo, Is.False, "«Подсказка» обнуляет историю");
            Check(g, "подсказка");
        }

        [Test]
        public void Hint_TieInTray_LeftmostWins()
        {
            GameState g = Flat();
            g.Tap(2); g.Tap(1);
            Assert.That(g.ChooseHintKind(), Is.EqualTo(2));
        }

        [Test]
        public void Hint_EmptyTray_MostAccessible_ThenSmallerKind()
        {
            var l = new RecordingListener();
            GameState g = Flat(l);
            Assert.That(g.ChooseHintKind(), Is.EqualTo(0));
            g.UseHint();
            Assert.That(l.Events, Does.Contain("burn 0 [0,8,16]@-1 s=0"));
            Assert.That(g.TrayCount, Is.EqualTo(0));
        }

        /// <summary>A(0) под одной плиткой, B(1) под двумя, C(2) открыта; все вида 0. Над ними P, Q, R — виды 1, 2, 3.</summary>
        private static LevelDefinition ClosedOrderLevel() => TestLevels.ParseOnly(TestLevels.Level(4, new[]
        {
            TestLevels.Tile(0, 0, 0, 0),  // 0 A: перекрывает P
            TestLevels.Tile(4, 0, 0, 0),  // 1 B: перекрывают Q и R
            TestLevels.Tile(8, 0, 0, 0),  // 2 C: открыта
            TestLevels.Tile(0, 0, 1, 1),  // 3 P
            TestLevels.Tile(3, 0, 1, 2),  // 4 Q
            TestLevels.Tile(5, 0, 1, 3)   // 5 R
        }));

        [Test]
        public void Hint_TakesAccessibleThenClosedByCoverCount()
        {
            var l = new RecordingListener();
            GameState g = TestLevels.NewGame(ClosedOrderLevel());
            g.Listener = l;
            Assert.That(g.GetCoverCount(0), Is.EqualTo(1));
            Assert.That(g.GetCoverCount(1), Is.EqualTo(2));
            g.Tap(2); // C в лоток — вид 0 из лотка
            Assert.That(g.UseHint(), Is.True);
            Assert.That(l.Events, Does.Contain("burn 0 [2,0,1]@0 s=0"), "лоток, затем закрытые: меньше перекрытий — раньше");
            Assert.That(g.IsOnBoard(0) || g.IsOnBoard(1), Is.False);
            Assert.That(g.TilesOnBoard, Is.EqualTo(3));
            Check(g, "подсказка с закрытыми");
        }

        [Test]
        public void Hint_DoesNotChangeCombo()
        {
            GameState g = Flat();
            g.Tap(0); g.Tap(8); g.Tap(16);
            Assert.That(g.ComboStreak, Is.EqualTo(1));
            g.UseHint();
            Assert.That(g.ComboStreak, Is.EqualTo(1));
        }

        [Test]
        public void Hint_CanWin_WithBoosterFlag()
        {
            var l = new RecordingListener();
            GameState g = TestLevels.NewGame(TestLevels.LoadExample(TestLevels.Example01));
            g.Listener = l;
            foreach (int t in new[] { 0, 5, 7, 1, 3, 8 }) g.Tap(t);
            Assert.That(g.UseHint(), Is.True);
            Assert.That(g.Status, Is.EqualTo(GameStatus.Won));
            Assert.That(l.Events[l.Events.Count - 1], Is.EqualTo("won sc=False b=True"));
        }

        [Test]
        public void Hint_TakesClosedTileUnderLock_AndOpensLock()
        {
            // Ключ 2 закрыт замком 5 — «Подсказка» берёт и закрытые незапертые плитки.
            GameState g = TestLevels.NewGame(TestLevels.ParseOnly(GameRulesTestsDeadlockJson()));
            Assert.That(g.UseHint(), Is.True);
            Assert.That(g.GetBurnedTriples(1), Is.EqualTo(1));
            Assert.That(g.IsLockedNow(3), Is.False);
            Check(g, "подсказка открыла замок");
        }

        [Test]
        public void Hint_NotAvailable_WhenNoKindCanBeCollected()
        {
            var tiles = new List<string>();
            for (int i = 0; i < 6; i++) tiles.Add(TestLevels.Tile(i * 2, 0, 0, i / 3, $"{{ \"lock\": {{ \"keyKind\": {1 - i / 3} }} }}"));
            GameState g = TestLevels.NewGame(TestLevels.ParseOnly(TestLevels.Level(2, tiles, "[\"lock\"]")));
            Assert.That(g.ChooseHintKind(), Is.EqualTo(-1));
            Assert.That(g.CanUseHint, Is.False);
            Assert.That(g.UseHint(), Is.False);
        }

        // ------------------------------------------------------------ «Перемешать»

        [Test]
        public void Shuffle_PermutesOnlyUnlockedBoardTiles()
        {
            var l = new RecordingListener();
            GameState g = TestLevels.NewGame(TestLevels.LoadExample(TestLevels.Example04));
            g.Listener = l;
            g.Tap(32); g.Tap(23); // в лотке 32 (вид 2), 23 (вид 0)
            int[] trayBefore = Tray(g);
            var kindsBefore = new int[g.Board.TileCount];
            for (int t = 0; t < kindsBefore.Length; t++) kindsBefore[t] = g.GetKind(t);

            Assert.That(g.Shuffle(new SplitMixRandom(7)), Is.True);
            Assert.That(l.Events[l.Events.Count - 1], Is.EqualTo("shuffled"));
            Assert.That(Tray(g), Is.EqualTo(trayBefore));
            Assert.That(g.GetKind(25), Is.EqualTo(kindsBefore[25]), "запертые не трогаются");
            Assert.That(g.GetKind(26), Is.EqualTo(kindsBefore[26]));
            Assert.That(g.GetKind(32), Is.EqualTo(kindsBefore[32]), "лоток не трогается");
            int changed = 0;
            for (int t = 0; t < kindsBefore.Length; t++) if (g.GetKind(t) != kindsBefore[t]) changed++;
            Assert.That(changed, Is.GreaterThan(0));
            Assert.That(g.CanUndo, Is.False);
            Assert.That(g.AreLockKeysReachable(), Is.True);
            Check(g, "перемешать");
        }

        [Test]
        public void Shuffle_IsDeterministicForSeed()
        {
            GameState a = TestLevels.NewGame(TestLevels.LoadExample(TestLevels.Example02));
            GameState b = TestLevels.NewGame(TestLevels.LoadExample(TestLevels.Example02));
            a.Shuffle(new SplitMixRandom(42));
            b.Shuffle(new SplitMixRandom(42));
            for (int t = 0; t < a.Board.TileCount; t++) Assert.That(a.GetKind(t), Is.EqualTo(b.GetKind(t)));
        }

        [Test]
        public void Shuffle_KeepsLockKeysReachable_ManySeeds()
        {
            LevelDefinition level = TestLevels.LoadExample(TestLevels.Example04);
            var board = new Board(level);
            for (ulong seed = 0; seed < 200; seed++)
            {
                var g = new GameState(board);
                g.Tap(32); g.Tap(23); g.Tap(4); // два ключа вида 2 уже в лотке
                Assert.That(g.AreLockKeysReachable(), Is.True);
                g.Shuffle(new SplitMixRandom(seed));
                Assert.That(g.AreLockKeysReachable(), Is.True, $"seed {seed}");
                Check(g, $"seed {seed}");
            }
        }

        [Test]
        public void LockKeysReachable_FalseOnBrokenLevel()
        {
            GameState g = TestLevels.NewGame(TestLevels.ParseOnly(GameRulesTestsDeadlockJson()));
            Assert.That(g.AreLockKeysReachable(), Is.False);
        }

        [Test]
        public void Shuffle_HiddenStaysFaceDown()
        {
            GameState g = TestLevels.NewGame(TestLevels.LoadExample(TestLevels.Example03));
            g.Shuffle(new SplitMixRandom(3));
            Assert.That(g.IsFaceDown(6) && g.IsFaceDown(12) && g.IsFaceDown(13), Is.True);
        }

        // ------------------------------------------------------------ «подсказать ход»

        [Test]
        public void SuggestMove_PrefersKindInTray_ThenSmallestIndex()
        {
            GameState g = Flat();
            Assert.That(g.SuggestMove(), Is.EqualTo(0));
            g.Tap(3);
            Assert.That(g.SuggestMove(), Is.EqualTo(11));
        }

        [Test]
        public void SuggestMove_SkipsOverflowingMoves()
        {
            GameState g = Flat();
            for (int t = 0; t < 6; t++) g.Tap(t); // 6 одиночек
            Assert.That(g.SuggestMove(), Is.EqualTo(-1), "любой ход переполнит лоток");

            g = Flat();
            foreach (int t in new[] { 0, 8, 1, 2, 3, 4 }) g.Tap(t);
            Assert.That(g.SuggestMove(), Is.EqualTo(16), "только ход, собирающий тройку");
        }

        [Test]
        public void SuggestMove_IceLater()
        {
            GameState g = TestLevels.NewGame(TestLevels.ParseOnly(TestLevels.Level(1, new[]
            {
                TestLevels.Tile(0, 0, 0, 0, "{ \"ice\": {} }"),
                TestLevels.Tile(2, 0, 0, 0),
                TestLevels.Tile(4, 0, 0, 0)
            }, "[\"ice\"]")));
            Assert.That(g.SuggestMove(), Is.EqualTo(1));
        }

        [Test]
        public void SuggestMove_BufferBeforeBoard()
        {
            GameState g = FlatOverflow();
            g.UseSecondChance(); // буфер 0,1,2; лоток 3,4,5,6
            foreach (int t in new[] { 11, 19, 12, 20, 13, 21, 14, 22 }) g.Tap(t); // сжечь 3, 4, 5, 6
            Assert.That(g.TrayCount, Is.EqualTo(0));
            Assert.That(g.SuggestMove(), Is.EqualTo(0), "равные по видам — буфер раньше поля");
            int before = g.ActionCount;
            g.SuggestMove();
            Assert.That(g.ActionCount, Is.EqualTo(before), "состояние не меняется");
        }

        [Test]
        public void SuggestMove_NoneOutsidePlaying()
        {
            GameState g = FlatOverflow();
            Assert.That(g.SuggestMove(), Is.EqualTo(-1));
        }

        // ------------------------------------------------------------ обучение с бустерами

        [Test]
        public void Tutorial_BoosterStepsAreRun()
        {
            // Пример 01: тап, «Отмена», тап, «Подсказка» — проходит.
            string json = TestLevels.ReadExample(TestLevels.Example01).Replace(
                "\"steps\": [{ \"tile\": 0 }, { \"tile\": 5 }, { \"tile\": 7 }]",
                "\"steps\": [{ \"tile\": 0 }, { \"booster\": \"undo\" }, { \"tile\": 0 }, { \"booster\": \"hint\" }, { \"booster\": \"extraSlot\" }]");
            LevelLoadResult r = LevelLoader.Load(json);
            Assert.That(r.Status, Is.EqualTo(LevelLoadStatus.Loaded), r.ToString());
        }

        [Test]
        public void Tutorial_UnavailableBoosterButton_IsError()
        {
            // «Отмена» на старте недоступна — истории нет.
            string json = TestLevels.ReadExample(TestLevels.Example01).Replace(
                "\"steps\": [{ \"tile\": 0 }, { \"tile\": 5 }, { \"tile\": 7 }]",
                "\"steps\": [{ \"booster\": \"undo\" }]");
            LevelLoadResult r = LevelLoader.Load(json);
            Assert.That(r.Status, Is.EqualTo(LevelLoadStatus.Invalid), r.ToString());
            Assert.That(r.Issues[0].Code, Is.EqualTo(LevelIssueCode.TutorialStepNotAccessible));
        }

        // ------------------------------------------------------------ лемма §2.2 для «Перемешать» и «Подсказки»

        [Test]
        public void ShuffleAndHint_NotOffered_OnCannotLoseWithoutLemma()
        {
            var tiles = new List<string>();
            for (int i = 0; i < 12; i++) tiles.Add(TestLevels.Tile((i % 6) * 2, (i / 6) * 2, 0, i % 4));
            LevelDefinition fourKinds = TestLevels.ParseOnly(TestLevels.Level(4, tiles, null, "\"cannotLose\": true"));
            Assert.That(fourKinds.CannotLose, Is.True);
            Assert.That(fourKinds.SatisfiesCannotLoseLemma, Is.False);
            Assert.That(fourKinds.AllowsShuffleAndHint, Is.False);

            Assert.That(TestLevels.LoadExample(TestLevels.Example01).AllowsShuffleAndHint, Is.True, "cannotLose с леммой (3 вида)");
            Assert.That(TestLevels.LoadExample(TestLevels.Example02).AllowsShuffleAndHint, Is.True, "обычный уровень");
        }

        // ------------------------------------------------------------ общий уровень в обход валидатора

        internal static string GameRulesTestsDeadlockJson() => TestLevels.Level(2, new[]
        {
            TestLevels.Tile(0, 0, 0, 1),
            TestLevels.Tile(2, 0, 0, 1),
            TestLevels.Tile(4, 0, 0, 1),
            TestLevels.Tile(0, 4, 0, 0, "{ \"lock\": { \"keyKind\": 1 } }"),
            TestLevels.Tile(2, 4, 0, 0, "{ \"lock\": { \"keyKind\": 1 } }"),
            TestLevels.Tile(4, 0, 1, 0, "{ \"lock\": { \"keyKind\": 1 } }")
        }, "[\"lock\"]");
    }
}
