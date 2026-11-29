using System.Text;
using TileMatch.Core.Levels;
using TileMatch.Core.Rules;
using UnityEngine;
using UnityEngine.InputSystem;

namespace TileMatch.Game
{
    /// <summary>
    /// Точка входа сцены прототипа: список уровней, переходы «дальше» / «заново», экран результата, ввод,
    /// кнопки бустеров (по 3 на уровень, без экономики) и экран переполнения.
    /// Логики правил здесь нет: ввод уходит в <see cref="LevelPresenter"/> → Core.
    /// </summary>
    public sealed class PrototypeApp : MonoBehaviour
    {
        private const string LevelIndexKey = "prototype.levelIndex";
        /// <summary>Прототип: по 3 каждого бустера на уровень. Экономика (монеты, покупка) — позже.</summary>
        public const int BoostersPerLevel = 3;

        [SerializeField] private ViewSettings _settings;
        [Tooltip("Уровни по порядку (game/Assets/Levels/Main). Заполняет Tile Match/Prototype/Собрать сцену.")]
        [SerializeField] private TextAsset[] _levels = new TextAsset[0];
        [Tooltip("Пак для иконок и цветов (Assets/Generated/Packs/<Id>/PackDefinition.asset). Пусто — заглушки.")]
        [SerializeField] private PackDefinition _pack;
        [Tooltip("Отладка: фигуры-заглушки вместо иконок пака.")]
        [SerializeField] private bool _useStubIcons;
        [Tooltip("Только в редакторе: путь к JSON уровня от папки проекта, например ../docs/specs/examples/03-january-ice-hidden.json. " +
                 "Пусто — обычный список уровней.")]
#pragma warning disable 0414 // читается только в редакторе (#if UNITY_EDITOR); поле не под #if, чтобы раскладка сериализации совпадала в редакторе и сборке
        [SerializeField] private string _debugLevelPath = "";
#pragma warning restore 0414

        private Camera _camera;
        private LevelPresenter _presenter;
        private HudView _hud;
        private int _levelIndex;
        private float _showResultAt = -1f;
        private GameStatus _pendingResult;
        private int _screenWidth, _screenHeight;
        private StubSprites _stubs;
        private readonly System.Collections.Generic.List<string> _skinWarnings = new System.Collections.Generic.List<string>();

        public PackDefinition Pack => _pack;

        public ViewSettings Settings => _settings;
        private Rect _safeArea;
        private readonly int[] _boosterCounts = new int[HudView.BoosterCount];
        private float _showOverflowAt = -1f;
        private IRandom _random;

        public LevelPresenter Presenter => _presenter;
        public HudView Hud => _hud;
        public int GetBoosterCount(BoosterId booster) => _boosterCounts[(int)booster];

        private void Awake()
        {
            Application.targetFrameRate = 60;
            if (_settings == null)
            {
                // Без тихого фолбэка: иначе ассет настроек молча не действует (P1-1 QA 28.11).
                Debug.LogError("[Prototype] Не назначены ViewSettings в PrototypeApp — запустите Tile Match/Prototype/Собрать сцену.", this);
                enabled = false;
                return;
            }

            _camera = Camera.main;
            _camera.orthographic = true;
            _camera.backgroundColor = _settings.Background;

            StubSprites sprites = StubSprites.Create();
            _stubs = sprites;

            var presenterGo = new GameObject("Level");
            _presenter = presenterGo.AddComponent<LevelPresenter>();
            _presenter.Init(_settings, sprites, _camera, OnFinished, OnOverflow);
            _random = new SplitMixRandom((ulong)System.DateTime.UtcNow.Ticks);

            var hudGo = new GameObject("Hud");
            _hud = hudGo.AddComponent<HudView>();
            _hud.Init(NextLevel, RetryLevel, sprites, _settings.BoosterBand, i => PressBooster((BoosterId)i),
                PressSecondChance, PressOverflowExtraSlot, PressGiveUp);

            _levelIndex = PlayerPrefs.GetInt(LevelIndexKey, 0);
        }

        private void Start()
        {
            RememberScreen();
            LoadCurrentLevel();
        }

        private void Update() => Tick();

        /// <summary>Кадр приложения (ввод, экран результата, смена экрана). Открыт для замера аллокаций в тестах.</summary>
        public void Tick()
        {
            // Ввод: нажатие (а не отпускание) — отклик в том же кадре.
            Pointer pointer = Pointer.current;
            if (pointer != null && pointer.press.wasPressedThisFrame && !_hud.ModalVisible)
            {
                Vector2 screen = pointer.position.ReadValue();
                Vector3 world = _camera.ScreenToWorldPoint(new Vector3(screen.x, screen.y, 0f));
                TapWorld(world);
            }

            if (_showOverflowAt >= 0f && Time.time >= _showOverflowAt)
            {
                _showOverflowAt = -1f;
                GameState s = _presenter.State;
                if (s.Status == GameStatus.Overflow) _hud.ShowOverflow(s.CanUseSecondChance, s.CanUseExtraSlot);
                RefreshBoosters();
            }

            if (_showResultAt >= 0f && Time.time >= _showResultAt)
            {
                _showResultAt = -1f;
                _hud.ShowResult(_pendingResult == GameStatus.Won);
            }

            if (Screen.width != _screenWidth || Screen.height != _screenHeight || Screen.safeArea != _safeArea)
            {
                RememberScreen();
                _hud.ApplySafeArea();
                _presenter.Relayout();
            }
        }

        private void RememberScreen()
        {
            _screenWidth = Screen.width;
            _screenHeight = Screen.height;
            _safeArea = Screen.safeArea;
        }

        private void OnFinished(GameStatus status, float delay)
        {
            _showOverflowAt = -1f;
            _hud.HideOverflow();
            _pendingResult = status;
            _showResultAt = Time.time + delay;
            RefreshBoosters();
        }

        private void OnOverflow(float delay)
        {
            _showOverflowAt = Time.time + delay;
            RefreshBoosters();
        }

        // ------------------------------------------------------------ ввод и кнопки (только передают в Core через LevelPresenter)

        /// <summary>Тап по миру (из Pointer или из тестов).</summary>
        public void TapWorld(Vector2 world)
        {
            _presenter.HandlePointerDown(world);
            RefreshBoosters();
        }

        /// <summary>Кнопка бустера на панели: тратит один бустер, если Core выполнил действие.</summary>
        public void PressBooster(BoosterId booster)
        {
            int i = (int)booster;
            if (!IsBoosterAvailable(booster)) return;
            bool done;
            switch (booster)
            {
                case BoosterId.Undo: done = _presenter.UseUndo(); break;
                case BoosterId.Shuffle: done = _presenter.UseShuffle(_random); break;
                case BoosterId.Hint: done = _presenter.UseHint(); break;
                default: done = _presenter.UseExtraSlot(); break;
            }
            if (done) _boosterCounts[i]--;
            RefreshBoosters();
        }

        // Экран переполнения. Пока бесплатно; здесь будет rewarded-реклама или монеты (открытый вопрос 10).
        public void PressSecondChance()
        {
            _hud.HideOverflow();
            _presenter.UseSecondChance();
            RefreshBoosters();
        }

        public void PressOverflowExtraSlot()
        {
            _hud.HideOverflow();
            _presenter.UseExtraSlot();
            RefreshBoosters();
        }

        public void PressGiveUp()
        {
            _hud.HideOverflow();
            _presenter.DeclineRescue();
            RefreshBoosters();
        }

        /// <summary>Счётчики и доступность кнопок по Core (Can*). Без аллокаций.</summary>
        private void RefreshBoosters()
        {
            for (int i = 0; i < _boosterCounts.Length; i++)
                _hud.SetBooster(i, _boosterCounts[i], IsBoosterAvailable((BoosterId)i));
        }

        /// <summary>
        /// Кнопка бустера доступна: партия идёт, экран не модальный, бустер есть, Core разрешает действие.
        /// «Перемешать» и «Подсказка» на уровне с cannotLose без леммы не предлагаются (§2.2).
        /// </summary>
        public bool IsBoosterAvailable(BoosterId booster)
        {
            GameState s = _presenter.State;
            int i = (int)booster;
            if (s == null || s.Status != GameStatus.Playing || _hud.ModalVisible || _boosterCounts[i] <= 0) return false;
            switch (booster)
            {
                case BoosterId.Undo: return s.CanUndo;
                case BoosterId.Shuffle: return s.Board.Level.AllowsShuffleAndHint && s.CanShuffle;
                case BoosterId.Hint: return s.Board.Level.AllowsShuffleAndHint && s.CanUseHint;
                default: return s.CanUseExtraSlot;
            }
        }

        private void NextLevel()
        {
            _levelIndex = _levels.Length > 0 ? (_levelIndex + 1) % _levels.Length : 0;
            PlayerPrefs.SetInt(LevelIndexKey, _levelIndex);
            LoadCurrentLevel();
        }

        private void RetryLevel() => LoadCurrentLevel();

        private void LoadCurrentLevel()
        {
            // «Заново» и «Дальше» посреди партии завершают попытку как «брошено» (§7.6).
            _presenter.AbandonCurrent();
            _hud.HideResult();
            _hud.HideOverflow();
            _showResultAt = -1f;
            _showOverflowAt = -1f;
            for (int i = 0; i < _boosterCounts.Length; i++) _boosterCounts[i] = BoostersPerLevel;

            string json = null;
            string source = null;
#if UNITY_EDITOR
            if (!string.IsNullOrEmpty(_debugLevelPath))
            {
                string path = System.IO.Path.Combine(Application.dataPath, "..", _debugLevelPath);
                json = System.IO.File.ReadAllText(path);
                source = _debugLevelPath;
            }
#endif
            if (json == null)
            {
                if (_levels.Length == 0)
                {
                    _hud.SetLevelLabel("");
                    _hud.ShowError("В сцене нет уровней");
                    return;
                }
                if (_levelIndex < 0 || _levelIndex >= _levels.Length) _levelIndex = 0;
                json = _levels[_levelIndex].text;
                source = _levels[_levelIndex].name;
            }

            LevelLoadResult result = LevelLoader.Load(json);
            if (!result.IsLoaded)
            {
                Debug.LogError($"[Prototype] {source}: {result}");
                var sb = new StringBuilder();
                sb.Append(source).Append(": ").Append(result.Status);
                if (result.Issues.Count > 0) sb.Append('\n').Append(result.Issues[0].Code);
                _hud.SetLevelLabel("");
                _hud.ShowError(sb.ToString());
                return;
            }

            PlayLevel(result.Level);
        }

        /// <summary>Начать партию загруженного уровня: оформление из пака (или заглушки), бустеры по 3.</summary>
        public void PlayLevel(LevelDefinition level)
        {
            _presenter.AbandonCurrent();
            _hud.HideResult();
            _hud.HideOverflow();
            _showResultAt = -1f;
            _showOverflowAt = -1f;
            for (int i = 0; i < _boosterCounts.Length; i++) _boosterCounts[i] = BoostersPerLevel;
            _hud.SetLevelLabel("Уровень " + level.Number);
            LevelSkin skin;
            if (_pack != null && !_useStubIcons)
            {
                _skinWarnings.Clear();
                skin = LevelSkin.FromPack(_pack, level, _stubs, _settings, _skinWarnings);
                for (int i = 0; i < _skinWarnings.Count; i++) Debug.LogWarning("[Prototype] " + _skinWarnings[i]);
            }
            else
            {
                skin = LevelSkin.FromStubs(_stubs, _settings, level.Kinds.Count);
            }
            _presenter.StartLevel(level, skin);
            RefreshBoosters();
        }
    }
}
