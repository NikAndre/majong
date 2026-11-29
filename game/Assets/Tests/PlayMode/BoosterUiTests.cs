using System.Collections;
using NUnit.Framework;
using TileMatch.Core.Levels;
using TileMatch.Core.Rules;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace TileMatch.Game.Tests
{
    /// <summary>
    /// Кнопки бустеров и экран переполнения на настоящей сцене: каждая кнопка вызывает свой метод Core,
    /// интерфейс показывает итог (счётчики, места лотка и буфера, плитки, экраны).
    /// </summary>
    public sealed class BoosterUiTests
    {
        private const string ScenePath = "Assets/Scenes/Prototype.unity";
        private const string LevelIndexKey = "prototype.levelIndex";
        private const int DenseLevelIndex = 19; // main-0020

        private PrototypeApp _app;
        private LevelPresenter _presenter;
        private HudView _hud;

        private IEnumerator LoadScene()
        {
#if UNITY_EDITOR
            int saved = PlayerPrefs.GetInt(LevelIndexKey, 0);
            PlayerPrefs.SetInt(LevelIndexKey, DenseLevelIndex);
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(
                ScenePath, new LoadSceneParameters(LoadSceneMode.Additive));
            PlayerPrefs.SetInt(LevelIndexKey, saved);
#endif
            yield return null;
            yield return null;
            _app = Object.FindAnyObjectByType<PrototypeApp>();
            _presenter = _app.Presenter;
            _hud = _app.Hud;
        }

        private IEnumerator UnloadScene()
        {
            Scene scene = SceneManager.GetSceneByPath(ScenePath);
            if (scene.isLoaded) yield return SceneManager.UnloadSceneAsync(scene);
        }

        /// <summary>Сцена выгружается и при упавшем тесте — иначе следующий тест получит вторую копию (два Global Light).</summary>
        [UnityTearDown]
        public IEnumerator TearDown()
        {
            yield return UnloadScene();
        }

        private IEnumerator WaitAnimations()
        {
            while (Time.time < _presenter.AnimationEndTime + 0.05f) yield return null;
        }

        private void Click(BoosterId booster) => _hud.GetBoosterButton((int)booster).onClick.Invoke();

        private string Counter(BoosterId booster) => _hud.GetBoosterCounter((int)booster).text;

        /// <summary>Тап по доступной плитке, вид которой реже всего в лотке (быстрее всего наполняет лоток).</summary>
        private void TapWorstTile(int[] buffer)
        {
            GameState s = _presenter.State;
            int n = s.CopyAccessibleTiles(buffer);
            int pick = buffer[0], best = int.MaxValue;
            for (int i = 0; i < n; i++)
            {
                int c = s.GetTrayCountOfKind(s.GetKind(buffer[i]));
                if (c < best)
                {
                    best = c;
                    pick = buffer[i];
                }
            }
            _app.TapWorld(_presenter.GetBoardTilePosition(pick));
        }

        private IEnumerator FillToOverflow(int[] buffer)
        {
            for (int i = 0; i < 100 && _presenter.State.Status == GameStatus.Playing; i++)
            {
                if (_presenter.State.BufferCount > 0)
                    _app.TapWorld(_presenter.GetBufferSlotPosition(0));
                else
                    TapWorstTile(buffer);
                yield return null;
            }
        }

        private IEnumerator WaitFor(System.Func<bool> condition, float seconds)
        {
            float end = Time.time + seconds;
            while (!condition() && Time.time < end) yield return null;
        }

        [UnityTest]
        public IEnumerator EveryButton_CallsCore_AndUiShowsResult()
        {
            yield return LoadScene();
            GameState s = _presenter.State;
            var buffer = new int[s.Board.TileCount];
            Assert.That(Counter(BoosterId.Undo), Is.EqualTo("3"));
            Assert.That(_hud.GetBoosterButton((int)BoosterId.Undo).interactable, Is.False, "«Отмена» без ходов недоступна");

            // «Отмена»: плитка возвращается на поле.
            int tile = -1;
            int n = s.CopyAccessibleTiles(buffer);
            for (int i = 0; i < n && tile < 0; i++) if (!s.HasIntactIce(buffer[i])) tile = buffer[i];
            _app.TapWorld(_presenter.GetBoardTilePosition(tile));
            Assert.That(s.TrayCount, Is.EqualTo(1));
            Assert.That(_hud.GetBoosterButton((int)BoosterId.Undo).interactable, Is.True);
            yield return WaitAnimations();
            Click(BoosterId.Undo);
            Assert.That(s.IsOnBoard(tile), Is.True);
            Assert.That(s.TrayCount, Is.EqualTo(0));
            Assert.That(Counter(BoosterId.Undo), Is.EqualTo("2"));
            yield return WaitAnimations();
            Assert.That(Vector3.Distance(_presenter.GetTileView(tile).transform.localPosition, _presenter.GetBoardTilePosition(tile)),
                Is.LessThan(0.01f), "плитка долетела обратно на своё место");

            // «Подсказка»: тройка сгорает, плитки исчезают.
            int burnedBefore = 0;
            for (int k = 0; k < Board.MaxKinds; k++) burnedBefore += s.GetBurnedTriples(k);
            int kind = s.ChooseHintKind();
            Click(BoosterId.Hint);
            Assert.That(s.GetBurnedTriples(kind), Is.EqualTo(1));
            Assert.That(Counter(BoosterId.Hint), Is.EqualTo("2"));
            yield return WaitAnimations();
            int hidden = 0;
            for (int t = 0; t < s.Board.TileCount; t++)
                if (!s.IsOnBoard(t) && !_presenter.GetTileView(t).gameObject.activeSelf) hidden++;
            Assert.That(hidden, Is.EqualTo(3), "три плитки подсказки сгорели и скрыты");

            // «Перемешать»: иконки плиток соответствуют новым видам Core.
            Click(BoosterId.Shuffle);
            Assert.That(Counter(BoosterId.Shuffle), Is.EqualTo("2"));
            yield return WaitAnimations();
            yield return new WaitForSeconds(0.1f);
            for (int t = 0; t < s.Board.TileCount; t++)
            {
                if (!s.IsOnBoard(t) || s.IsFaceDown(t)) continue;
                Assert.That(_presenter.GetTileView(t).ShownIcon, Is.SameAs(_presenter.Skin.KindIcons[s.GetKind(t)]), $"плитка {t}");
            }

            // «+1 слот»: лоток на 8 мест.
            Click(BoosterId.ExtraSlot);
            Assert.That(s.TrayCapacity, Is.EqualTo(8));
            Assert.That(_presenter.VisibleTraySlots, Is.EqualTo(8));
            Assert.That(Counter(BoosterId.ExtraSlot), Is.EqualTo("2"));
            Assert.That(_hud.GetBoosterButton((int)BoosterId.ExtraSlot).interactable, Is.False, "второй раз за попытку нельзя");

            // Переполнение → экран спасения → второй шанс → буфер.
            yield return FillToOverflow(buffer);
            Assert.That(s.Status, Is.EqualTo(GameStatus.Overflow));
            yield return WaitFor(() => _hud.OverflowVisible, 3f);
            Assert.That(_hud.OverflowVisible, Is.True);
            Assert.That(_hud.SecondChanceButton.gameObject.activeSelf, Is.True);
            Assert.That(_hud.OverflowExtraSlotButton.gameObject.activeSelf, Is.False, "«+1 слот» уже взят");
            _hud.SecondChanceButton.onClick.Invoke();
            Assert.That(_hud.OverflowVisible, Is.False);
            Assert.That(s.Status, Is.EqualTo(GameStatus.Playing));
            Assert.That(s.BufferCount, Is.EqualTo(3));
            Assert.That(_presenter.BufferSlotsVisible, Is.True);
            yield return WaitAnimations();
            for (int i = 0; i < 3; i++)
            {
                Vector3 p = _presenter.GetTileView(s.GetBufferTile(i)).transform.localPosition;
                Assert.That(Vector3.Distance(p, _presenter.GetBufferSlotPosition(i)), Is.LessThan(0.01f), $"буфер[{i}]");
            }
            int fromBuffer = s.GetBufferTile(0);
            _app.TapWorld(_presenter.GetBufferSlotPosition(0));
            Assert.That(s.IsInBuffer(fromBuffer), Is.False, "тап по буферу берёт плитку");
            Assert.That(s.BufferCount, Is.EqualTo(2));

            // Следующее переполнение спасти нечем (второй шанс и «+1 слот» израсходованы) → сразу проигрыш.
            yield return FillToOverflow(buffer);
            if (s.Status != GameStatus.Won)
            {
                Assert.That(s.Status, Is.EqualTo(GameStatus.Lost), "без вариантов спасения — сразу Lost");
                Assert.That(s.LossReason, Is.EqualTo(LossReason.Overflow));
                yield return WaitFor(() => _hud.ResultVisible, 3f);
                Assert.That(_hud.ResultTitle, Is.EqualTo("Проигрыш"));
                Assert.That(_hud.OverflowVisible, Is.False);
            }
            yield return UnloadScene();
        }

        [UnityTest]
        public IEnumerator GiveUp_OnOverflowScreen_IsLost()
        {
            yield return LoadScene();
            GameState s = _presenter.State;
            var buffer = new int[s.Board.TileCount];
            yield return FillToOverflow(buffer);
            Assert.That(s.Status, Is.EqualTo(GameStatus.Overflow));
            yield return WaitFor(() => _hud.OverflowVisible, 3f);
            Assert.That(_hud.OverflowExtraSlotButton.gameObject.activeSelf, Is.True);
            _hud.GiveUpButton.onClick.Invoke();
            Assert.That(s.Status, Is.EqualTo(GameStatus.Lost));
            Assert.That(s.LossReason, Is.EqualTo(LossReason.Overflow));
            yield return WaitFor(() => _hud.ResultVisible, 3f);
            Assert.That(_hud.ResultVisible, Is.True);

            // «Заново» — новая попытка с полными бустерами.
            _hud.RetryButton.onClick.Invoke();
            Assert.That(_presenter.State.Status, Is.EqualTo(GameStatus.Playing));
            Assert.That(_hud.GetBoosterCounter((int)BoosterId.Hint).text, Is.EqualTo("3"));
            yield return UnloadScene();
        }

        /// <summary>Нажатие как от пальца: pointer down → up → click через EventSystem.</summary>
        internal static void PressViaEventSystem(GameObject button, PointerEventData data)
        {
            ExecuteEvents.Execute(button, data, ExecuteEvents.pointerDownHandler);
            ExecuteEvents.Execute(button, data, ExecuteEvents.pointerUpHandler);
            ExecuteEvents.Execute(button, data, ExecuteEvents.pointerClickHandler);
        }

        [UnityTest]
        public IEnumerator Buttons_ThroughEventSystem_RespondAndCallCore()
        {
            yield return LoadScene();
            GameState s = _presenter.State;
            var data = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left };
            GameObject hint = _hud.GetBoosterButton((int)BoosterId.Hint).gameObject;
            PressFeedback feedback = _hud.GetBoosterFeedback((int)BoosterId.Hint);

            ExecuteEvents.Execute(hint, data, ExecuteEvents.pointerDownHandler);
            Assert.That(feedback.Scale, Is.LessThan(1f), "кнопка сжимается в кадре нажатия");
            ExecuteEvents.Execute(hint, data, ExecuteEvents.pointerUpHandler);
            ExecuteEvents.Execute(hint, data, ExecuteEvents.pointerClickHandler);
            int burned = 0;
            for (int k = 0; k < Board.MaxKinds; k++) burned += s.GetBurnedTriples(k);
            Assert.That(burned, Is.EqualTo(1), "клик через EventSystem вызвал «Подсказку» в Core");
            Assert.That(Counter(BoosterId.Hint), Is.EqualTo("2"));
            yield return new WaitForSeconds(0.4f);
            Assert.That(feedback.Scale, Is.EqualTo(1f).Within(0.001f), "кнопка вернулась к исходному размеру");

            // Неактивная кнопка («Отмена» без истории) не реагирует ни откликом, ни действием.
            GameObject undo = _hud.GetBoosterButton((int)BoosterId.Undo).gameObject;
            Assert.That(_hud.GetBoosterButton((int)BoosterId.Undo).interactable, Is.False);
            PressViaEventSystem(undo, data);
            Assert.That(_hud.GetBoosterFeedback((int)BoosterId.Undo).Scale, Is.EqualTo(1f));
            Assert.That(Counter(BoosterId.Undo), Is.EqualTo("3"));
            yield return UnloadScene();
        }

        /// <summary>P1-1 QA: на уровне cannotLose без леммы (4 вида) «Перемешать» и «Подсказка» не предлагаются.</summary>
        [UnityTest]
        public IEnumerator CannotLoseWithoutLemma_ShuffleAndHintDisabled()
        {
            yield return LoadScene();
            var sb = new System.Text.StringBuilder();
            sb.Append("{ \"schemaVersion\": 1, \"id\": \"test-lemma\", \"revision\": 1, \"number\": 1, \"difficulty\": \"easy\", \"cannotLose\": true, \"kinds\": { \"count\": 4, \"seed\": 1 }, \"tiles\": [");
            for (int i = 0; i < 12; i++)
                sb.Append(i == 0 ? "" : ", ").Append($"{{ \"x\": {(i % 6) * 2}, \"y\": {(i / 6) * 2}, \"z\": 0, \"kind\": {i % 4} }}");
            sb.Append("] }");
            LevelLoadResult r = LevelLoader.Load(sb.ToString());
            Assert.That(r.IsLoaded, r.ToString());
            _app.PlayLevel(r.Level);
            yield return null;

            Assert.That(_presenter.State.CanShuffle && _presenter.State.CanUseHint, Is.True, "Core сам по себе разрешает");
            Assert.That(_hud.GetBoosterButton((int)BoosterId.Shuffle).interactable, Is.False);
            Assert.That(_hud.GetBoosterButton((int)BoosterId.Hint).interactable, Is.False);
            Assert.That(_hud.GetBoosterButton((int)BoosterId.ExtraSlot).interactable, Is.True);
            Click(BoosterId.Hint);
            Assert.That(_presenter.State.GetBurnedTriples(0) + _presenter.State.GetBurnedTriples(1), Is.EqualTo(0), "нажатие игнорируется");
            Assert.That(Counter(BoosterId.Hint), Is.EqualTo("3"));
            yield return UnloadScene();
        }
    }
}
