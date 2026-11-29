using System.Collections;
using NUnit.Framework;
using TileMatch.Core.Levels;
using TileMatch.Core.Rules;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace TileMatch.Game.Tests
{
    /// <summary>
    /// GC.Alloc в кадрах анимации (P1-2 QA 2026-11-28-prototype-scene) на настоящей сцене Prototype.unity
    /// с ассетом настроек: тапы и все кадры после них — полёт, сдвиг лотка, сгорание, открытие, переворот —
    /// до конца анимаций.
    ///
    /// Как меряем. Recorder «GC.Alloc» по кадрам в редакторе видит аллокации в КАЖДОМ кадре, даже без тапов и
    /// анимаций (редактор и раннер тестов на основном потоке; фон печатается в лог). Поэтому кадровый Recorder
    /// здесь только справочный. Утверждение — на точном замере: каждый кадр код наших MonoBehaviour
    /// (PrototypeApp.Tick и TileView.Tick всех плиток — ровно то, что зовут их Update) прогоняется ещё раз
    /// под AllocatingGCMemoryConstraint. Прогрев — партия целиком; отрицательный контроль — заведомая
    /// аллокация в том же замере.
    /// </summary>
    public sealed class AnimationFrameAllocationTests
    {
        private const string ScenePath = "Assets/Scenes/Prototype.unity";
        private const string LevelIndexKey = "prototype.levelIndex";
        private const int DenseLevelIndex = 19; // main-0020: слои, открытия, сдвиги, переполнение

        private static object _sink;

        /// <summary>Сцена выгружается и при упавшем тесте — иначе следующий получит вторую копию.</summary>
        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Scene scene = SceneManager.GetSceneByPath(ScenePath);
            if (scene.isLoaded) yield return SceneManager.UnloadSceneAsync(scene);
        }

        private sealed class FrameProbe
        {
            public PrototypeApp App;
            public TileView[] Views;
            public System.Collections.Generic.IReadOnlyList<PressFeedback> Feedbacks;
            public bool AllocateOnPurpose;

            /// <summary>Один кадр нашего кода: то же, что вызывают Update у PrototypeApp и TileView.</summary>
            public void Frame()
            {
                App.Tick();
                float now = Time.time;
                for (int i = 0; i < Views.Length; i++) Views[i].Tick(now);
                if (Feedbacks != null)
                {
                    float unscaled = Time.unscaledTime;
                    for (int i = 0; i < Feedbacks.Count; i++) Feedbacks[i].Tick(unscaled);
                }
                if (AllocateOnPurpose) _sink = new object[4];
            }
        }

        [UnityTest]
        public IEnumerator AnimationFrames_DoNotAllocate()
        {
#if UNITY_EDITOR
            int savedIndex = PlayerPrefs.GetInt(LevelIndexKey, 0);
            PlayerPrefs.SetInt(LevelIndexKey, DenseLevelIndex);
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(
                ScenePath, new LoadSceneParameters(LoadSceneMode.Additive));
            PlayerPrefs.SetInt(LevelIndexKey, savedIndex);
            yield return null;
            yield return null;

            var app = Object.FindAnyObjectByType<PrototypeApp>();
            var presenter = Object.FindAnyObjectByType<LevelPresenter>();
            Assert.That(app, Is.Not.Null);
            Assert.That(presenter, Is.Not.Null, "PrototypeApp не стартовал (нет ViewSettings?)");
            Assert.That(presenter.Settings, Is.SameAs(app.Settings));
            Assert.That(presenter.Settings.name, Is.EqualTo("PrototypeViewSettings"), "сцена должна брать настройки из ассета");
            Assert.That(app.Pack, Is.Not.Null, "в сцене назначен пак");
            Assert.That(presenter.Skin.IsFromPack, Is.True, "иконки и цвета — из пака, а не заглушки");

            var level = presenter.State.Board.Level;
            int n = presenter.State.Board.TileCount;
            var buffer = new int[n];
            var probe = new FrameProbe { App = app, Views = new TileView[n] };
            for (int i = 0; i < n; i++) probe.Views[i] = presenter.GetTileView(i);
            TestDelegate frame = probe.Frame;
            var constraint = new AllocatingGCMemoryConstraint();

            var recorder = Recorder.Get("GC.Alloc");
            recorder.FilterToCurrentThread();
            recorder.enabled = true;

            // Прогрев: партия целиком со всеми анимациями, кадры тоже прогоняются через замер.
            var warm = new Counter();
            yield return Play(presenter, buffer, frame, constraint, recorder, warm);
            if (presenter.State.Status == GameStatus.Overflow) presenter.DeclineRescue(); // экран спасения не нужен
            presenter.StartLevel(level);
            for (int i = 0; i < 3; i++) yield return null; // кадры загрузки уровня не меряем

            // Отрицательный контроль: заведомая аллокация в том же замере видна каждый раз.
            probe.AllocateOnPurpose = true;
            int control = 0;
            for (int i = 0; i < 5; i++)
            {
                if (constraint.ApplyTo(frame).IsSuccess) control++;
                yield return null;
            }
            probe.AllocateOnPurpose = false;
            Assert.That(control, Is.EqualTo(5), "замер не видит заведомую аллокацию — проверка ничего не доказывает");

            // Справочно: фон кадрового Recorder без тапов и анимаций.
            long idleSamples = 0;
            int idleFrames = 0;
            for (int i = 0; i < 20; i++)
            {
                yield return null;
                idleSamples += recorder.sampleBlockCount;
                if (recorder.sampleBlockCount > 0) idleFrames++;
            }

            var measured = new Counter();
            yield return Play(presenter, buffer, frame, constraint, recorder, measured);
            recorder.enabled = false;

            TestContext.WriteLine(
                $"ALLOC frames: наш код — кадров с аллокацией {measured.AllocatingFrames} из {measured.Frames} " +
                $"(тапов {measured.Taps}, итог {presenter.State.Status}); контроль {control} из 5. " +
                $"Справочно, Recorder по кадру целиком: фон {idleFrames}/20 кадров, в среднем {idleSamples / 20f:F1} аллокаций (вне нашего кода)");
            Assert.That(measured.Frames, Is.GreaterThan(20), "мало кадров анимации — замер пустой");
            Assert.That(measured.AllocatingFrames, Is.LessThanOrEqualTo(1),
                $"кадров анимации с аллокацией {measured.AllocatingFrames} из {measured.Frames}");

            yield return SceneManager.UnloadSceneAsync(SceneManager.GetSceneByPath(ScenePath));
#else
            Assert.Ignore("Только в редакторе");
            yield break;
#endif
        }

        private sealed class Counter
        {
            public int Taps;
            public int Frames;
            public int AllocatingFrames;
        }

        // Recorder.Get("GC.Alloc") — общий объект с AllocatingGCMemoryConstraint (тот его включает и выключает),
        // поэтому во время точного замера кадровую статистику не читаем.

        /// <summary>
        /// Тапы до конца партии; после каждого тапа — все кадры до конца анимаций, каждый кадр нашего кода под замером.
        /// Кадры после конца партии (экран результата) не меряются: это уже не ход и не анимация хода.
        /// </summary>
        private static IEnumerator Play(LevelPresenter presenter, int[] buffer, TestDelegate frame,
            AllocatingGCMemoryConstraint constraint, Recorder recorder, Counter counter)
        {
            GameState s = presenter.State;
            while (s.Status == GameStatus.Playing && counter.Taps < 300)
            {
                int n = s.CopyAccessibleTiles(buffer);
                int best = buffer[0], bestCount = -1;
                for (int i = 0; i < n; i++)
                {
                    int c = s.GetTrayCountOfKind(s.Board.GetKind(buffer[i]));
                    if (c > bestCount)
                    {
                        bestCount = c;
                        best = buffer[i];
                    }
                }
                presenter.HandlePointerDown(presenter.GetBoardTilePosition(best));
                counter.Taps++;
                do
                {
                    if (constraint.ApplyTo(frame).IsSuccess) counter.AllocatingFrames++;
                    counter.Frames++;
                    yield return null;
                } while (Time.time < presenter.AnimationEndTime + 0.05f && s.Status == GameStatus.Playing);
            }
        }

        private sealed class TapTarget
        {
            public PrototypeApp App;
            public Vector2 Position;
            public void Tap() => App.TapWorld(Position);
        }

        /// <summary>
        /// Кнопки бустеров и второй шанс через PrototypeApp (кнопка → Core → события → анимации → счётчики HUD):
        /// каждое нажатие и каждый кадр анимации после него — под AllocatingGCMemoryConstraint, как для тапа.
        /// </summary>
        [UnityTest]
        public IEnumerator BoosterButtons_AndAnimations_DoNotAllocate()
        {
#if UNITY_EDITOR
            int savedIndex = PlayerPrefs.GetInt(LevelIndexKey, 0);
            PlayerPrefs.SetInt(LevelIndexKey, DenseLevelIndex);
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(
                ScenePath, new LoadSceneParameters(LoadSceneMode.Additive));
            PlayerPrefs.SetInt(LevelIndexKey, savedIndex);
            yield return null;
            yield return null;

            var app = Object.FindAnyObjectByType<PrototypeApp>();
            LevelPresenter presenter = app.Presenter;
            int n = presenter.State.Board.TileCount;
            var buffer = new int[n];
            var probe = new FrameProbe { App = app, Views = new TileView[n], Feedbacks = app.Hud.PressFeedbacks };
            for (int i = 0; i < n; i++) probe.Views[i] = presenter.GetTileView(i);
            TestDelegate frame = probe.Frame;
            var target = new TapTarget { App = app };
            // Нажатия идут как от пальца: EventSystem → PressFeedback и Button.onClick → PrototypeApp → Core (P2-1 QA).
            var pointer = new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current)
                { button = UnityEngine.EventSystems.PointerEventData.InputButton.Left };
            GameObject undoButton = app.Hud.GetBoosterButton((int)BoosterId.Undo).gameObject;
            GameObject hintButton = app.Hud.GetBoosterButton((int)BoosterId.Hint).gameObject;
            GameObject shuffleButton = app.Hud.GetBoosterButton((int)BoosterId.Shuffle).gameObject;
            GameObject extraButton = app.Hud.GetBoosterButton((int)BoosterId.ExtraSlot).gameObject;
            GameObject secondChanceButton = app.Hud.SecondChanceButton.gameObject;
            TestDelegate tap = target.Tap;
            TestDelegate undo = () => BoosterUiTests.PressViaEventSystem(undoButton, pointer);
            TestDelegate hint = () => BoosterUiTests.PressViaEventSystem(hintButton, pointer);
            TestDelegate shuffle = () => BoosterUiTests.PressViaEventSystem(shuffleButton, pointer);
            TestDelegate extra = () => BoosterUiTests.PressViaEventSystem(extraButton, pointer);
            TestDelegate secondChance = () => BoosterUiTests.PressViaEventSystem(secondChanceButton, pointer);
            var constraint = new AllocatingGCMemoryConstraint();

            var counts = new int[4]; // [действий, действий с аллокацией, кадров, кадров с аллокацией]
            for (int pass = 0; pass < 2; pass++)
            {
                bool measure = pass == 1;
                if (pass == 1) app.Hud.RetryButton.onClick.Invoke(); // новая попытка, бустеры снова по 3
                for (int i = 0; i < 3; i++) yield return null;
                GameState s = presenter.State;

                PickTile(s, buffer, target, presenter, false);
                yield return Act(tap, constraint, measure, counts);
                yield return Frames(presenter, frame, constraint, measure, counts);
                yield return Act(undo, constraint, measure, counts);
                yield return Frames(presenter, frame, constraint, measure, counts);
                yield return Act(hint, constraint, measure, counts);
                yield return Frames(presenter, frame, constraint, measure, counts);
                yield return Act(shuffle, constraint, measure, counts);
                yield return Frames(presenter, frame, constraint, measure, counts);
                yield return Act(extra, constraint, measure, counts);
                yield return Frames(presenter, frame, constraint, measure, counts);
                for (int i = 0; i < 100 && s.Status == GameStatus.Playing; i++)
                {
                    PickTile(s, buffer, target, presenter, true);
                    yield return Act(tap, constraint, measure, counts);
                    yield return Frames(presenter, frame, constraint, measure, counts);
                }
                Assert.That(s.Status, Is.EqualTo(GameStatus.Overflow), "партия должна дойти до переполнения");
                // Кнопка второго шанса нажимается, когда экран спасения показан (неактивный объект события не получает).
                float until = Time.time + 3f;
                while (!app.Hud.OverflowVisible && Time.time < until) yield return null;
                Assert.That(app.Hud.OverflowVisible, Is.True);
                yield return Act(secondChance, constraint, measure, counts);
                Assert.That(s.BufferCount, Is.EqualTo(3));
                yield return Frames(presenter, frame, constraint, measure, counts);
                target.Position = presenter.GetBufferSlotPosition(0);
                yield return Act(tap, constraint, measure, counts);
                yield return Frames(presenter, frame, constraint, measure, counts);
            }
            TestContext.WriteLine($"ALLOC boosters UI: нажатий с аллокацией {counts[1]} из {counts[0]}, кадров с аллокацией {counts[3]} из {counts[2]}");
            Assert.That(counts[0], Is.GreaterThan(5));
            Assert.That(counts[1], Is.LessThanOrEqualTo(1), "нажатия кнопок аллоцируют");
            Assert.That(counts[3], Is.LessThanOrEqualTo(1), "кадры анимаций бустеров аллоцируют");
            yield return SceneManager.UnloadSceneAsync(SceneManager.GetSceneByPath(ScenePath));
#else
            Assert.Ignore("Только в редакторе");
            yield break;
#endif
        }

        /// <summary>Доступная плитка без льда: worst — вид, которого меньше всего в лотке (быстрее к переполнению).</summary>
        private static void PickTile(GameState s, int[] buffer, TapTarget target, LevelPresenter presenter, bool worst)
        {
            int n = s.CopyAccessibleTiles(buffer);
            int pick = buffer[0], best = int.MaxValue;
            for (int i = 0; i < n; i++)
            {
                int c = worst ? s.GetTrayCountOfKind(s.GetKind(buffer[i])) : (s.HasIntactIce(buffer[i]) ? 1 : 0);
                if (c < best)
                {
                    best = c;
                    pick = buffer[i];
                }
            }
            target.Position = presenter.GetBoardTilePosition(pick);
        }

        private static IEnumerator Act(TestDelegate action, AllocatingGCMemoryConstraint constraint, bool measure, int[] counts)
        {
            if (measure)
            {
                counts[0]++;
                if (constraint.ApplyTo(action).IsSuccess) counts[1]++;
            }
            else
            {
                action();
            }
            yield return null;
        }

        /// <summary>Кадры до конца анимаций, пока партия в Playing (экраны результата и спасения — не анимация хода).</summary>
        private static IEnumerator Frames(LevelPresenter presenter, TestDelegate frame, AllocatingGCMemoryConstraint constraint,
            bool measure, int[] counts)
        {
            while (Time.time < presenter.AnimationEndTime + 0.05f && presenter.State.Status == GameStatus.Playing)
            {
                if (measure)
                {
                    counts[2]++;
                    if (constraint.ApplyTo(frame).IsSuccess) counts[3]++;
                }
                yield return null;
            }
        }
    }
}
