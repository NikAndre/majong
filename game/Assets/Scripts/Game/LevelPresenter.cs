using System;
using System.Collections.Generic;
using TileMatch.Core.Levels;
using TileMatch.Core.Rules;
using UnityEngine;

namespace TileMatch.Game
{
    /// <summary>
    /// Показывает партию: плитки на поле и в лотке. Правила только в Core: ввод передаётся в
    /// <see cref="GameState.Tap"/>, отображение меняется по событиям <see cref="IGameListener"/>.
    /// На тапе нет аллокаций: виды плиток созданы при загрузке уровня, анимации — поля TileView.
    /// </summary>
    public sealed class LevelPresenter : MonoBehaviour, IGameListener
    {
        private const int TrayOrderBase = 10000;
        private const int FlyingOrderBase = 20000;
        private const int OrderStride = 6;

        private ViewSettings _settings;
        private StubSprites _sprites;
        private Camera _camera;
        private Action<GameStatus, float> _onFinished;

        private readonly List<TileView> _pool = new List<TileView>(64);
        private TileView[] _views = Array.Empty<TileView>();
        private readonly SpriteRenderer[] _slots = new SpriteRenderer[GameState.MaxTrayCapacity];
        private SpriteRenderer _trayPanel;
        private SpriteRenderer _background;
        private const int BackgroundOrder = -1000;
        private Transform _root;

        private Board _board;
        private GameState _state;
        private ScreenLayout _layout;
        private float _burnEnd;
        private float _animEnd;

        public GameState State => _state;
        /// <summary>Оформление текущей партии.</summary>
        public LevelSkin Skin { get; private set; }
        public ViewSettings Settings => _settings;
        /// <summary>Время (Time.time), когда закончатся запущенные анимации полёта, сдвига и сгорания.</summary>
        public float AnimationEndTime => _animEnd;
        private bool _suppressFinish;
        public bool InputEnabled { get; set; }

        /// <summary>Безопасная зона в пикселях камеры вместо Screen.safeArea (снимки экрана в тестах, рендер в текстуру).</summary>
        public Rect? SafeAreaOverride { get; set; }

        public void Init(ViewSettings settings, StubSprites sprites, Camera camera, Action<GameStatus, float> onFinished)
        {
            _settings = settings;
            _sprites = sprites;
            _camera = camera;
            _onFinished = onFinished;
            _root = transform;

            _trayPanel = CreateSprite("TrayPanel", sprites.Slot, settings.TrayPanel, TrayOrderBase - 20);
            for (int i = 0; i < _slots.Length; i++)
                _slots[i] = CreateSprite("Slot" + i, sprites.Slot, settings.TraySlot, TrayOrderBase - 10);
            _background = CreateSprite("Background", null, Color.white, BackgroundOrder);
            _background.enabled = false;
        }

        private SpriteRenderer CreateSprite(string name, Sprite sprite, Color color, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_root, false);
            var r = go.AddComponent<SpriteRenderer>();
            r.sprite = sprite;
            r.color = color;
            r.sortingOrder = order;
            return r;
        }

        /// <summary>Начать партию уровня (загрузка — не горячий путь).</summary>
        public void StartLevel(LevelDefinition level) =>
            StartLevel(level, LevelSkin.FromStubs(_sprites, _settings, level.Kinds.Count));

        /// <summary>Начать партию уровня в оформлении skin (из пака или заглушки).</summary>
        public void StartLevel(LevelDefinition level, LevelSkin skin)
        {
            Skin = skin;
            _trayPanel.color = skin.TrayPanel;
            for (int i = 0; i < _slots.Length; i++) _slots[i].color = skin.TraySlot;
            if (_camera != null) _camera.backgroundColor = skin.Background;
            _background.sprite = skin.BackgroundSprite;
            _background.enabled = skin.BackgroundSprite != null;
            _board = new Board(level);
            _state = new GameState(_board) { Listener = this };
            _burnEnd = 0f;
            _animEnd = 0f;

            int n = _board.TileCount;
            while (_pool.Count < n)
            {
                var go = new GameObject("Tile");
                go.transform.SetParent(_root, false);
                var view = go.AddComponent<TileView>();
                view.Init(_sprites, _settings);
                _pool.Add(view);
            }
            _views = new TileView[n];
            for (int i = 0; i < _pool.Count; i++)
            {
                if (i < n)
                {
                    TileView v = _pool[i];
                    _views[i] = v;
                    v.Bind(i, _board.GetKind(i), _state.IsFaceDown(i), _board.HasIce(i), _board.GetLockKeyKind(i), skin);
                    v.SetSortingBase(i * OrderStride);
                    v.SetShadowVisible(true);
                    v.SetBrightnessImmediate(_state.IsOpen(i) ? 1f : _settings.ClosedBrightness);
                }
                else
                {
                    _pool[i].Hide();
                }
            }
            Relayout();
            InputEnabled = true;

            // Тупик со старта (уровень в обход валидатора): события до назначения слушателя не приходят.
            if (_state.Status == GameStatus.Lost) Finish(GameStatus.Lost);
        }

        /// <summary>Пересчитать раскладку под текущий экран и безопасную зону. Плитки ставятся без анимации.</summary>
        public void Relayout()
        {
            if (_state == null) return;
            int capacity = _state.TrayCapacity;
            _layout = ScreenLayout.Compute(_camera, SafeAreaOverride ?? Screen.safeArea, _settings,
                _board.Width, _board.Height, _board.LayerCount, capacity);

            LayoutBackground();
            Rect panel = _layout.TrayPanel;
            _trayPanel.transform.localPosition = new Vector3(panel.center.x, panel.center.y, 0f);
            _trayPanel.transform.localScale = new Vector3(panel.width, panel.height, 1f);
            for (int i = 0; i < _slots.Length; i++)
            {
                bool visible = i < capacity;
                _slots[i].enabled = visible;
                if (!visible) continue;
                _slots[i].transform.localPosition = _layout.SlotCenter(i, capacity);
                _slots[i].transform.localScale = new Vector3(_layout.SlotSize, _layout.SlotSize, 1f);
            }

            float boardSize = _layout.TileSize * (1f - _settings.TileGap);
            for (int t = 0; t < _views.Length; t++)
            {
                if (_state.IsOnBoard(t)) _views[t].Place(BoardPosition(t), boardSize);
            }
            for (int s = 0; s < _state.TrayCount; s++)
                _views[_state.GetTrayTile(s)].Place(_layout.SlotCenter(s, capacity), TrayTileSize);
        }

        /// <summary>Фон пака: вписать с заполнением (aspect-fill) по центру видимой области камеры (pack-manifest §3).</summary>
        private void LayoutBackground()
        {
            if (!_background.enabled || _background.sprite == null) return;
            float viewH = _camera.orthographicSize * 2f;
            float viewW = viewH * _camera.aspect;
            Vector3 size = _background.sprite.bounds.size;
            float scale = Mathf.Max(viewW / size.x, viewH / size.y);
            Vector3 cam = _camera.transform.position;
            _background.transform.localPosition = new Vector3(cam.x, cam.y, 0f);
            _background.transform.localScale = new Vector3(scale, scale, 1f);
        }

        private float TrayTileSize => _layout.SlotSize * 0.94f;

        /// <summary>Центр плитки на поле в мировых координатах (для тестов и обучения рукой).</summary>
        public Vector3 GetBoardTilePosition(int tile) => BoardPosition(tile);

        /// <summary>Отображение плитки (для тестов).</summary>
        public TileView GetTileView(int tile) => _views[tile];

        private Vector3 BoardPosition(int t) =>
            _layout.TileCenter(_board.GetX(t), _board.GetY(t), _board.GetZ(t));

        // ------------------------------------------------------------ ввод

        /// <summary>Нажатие в мировых координатах. Ищем верхнюю видимую плитку под точкой и передаём тап в Core.</summary>
        public void HandlePointerDown(Vector2 world)
        {
            if (!InputEnabled || _state == null || _state.Status != GameStatus.Playing) return;
            int tile = HitTest(world);
            if (tile < 0) return;

            TapResult result = _state.Tap(tile);
            if (result == TapResult.Blocked || result == TapResult.Locked)
                _views[tile].Shake(_settings.ShakeDuration);

            // Предложить нечего (второй шанс и «+1 слот» — следующий этап) → отказ, §7.6.
            if (_state.Status == GameStatus.Overflow) _state.DeclineRescue();
        }

        private int HitTest(Vector2 world)
        {
            float half = _layout.TileSize * 0.5f;
            // Канонический порядок = порядок отрисовки: больший индекс лежит визуально выше.
            for (int t = _views.Length - 1; t >= 0; t--)
            {
                if (!_state.IsOnBoard(t)) continue;
                Vector3 c = BoardPosition(t);
                if (Mathf.Abs(world.x - c.x) <= half && Mathf.Abs(world.y - c.y) <= half) return t;
            }
            return -1;
        }

        // ------------------------------------------------------------ события Core

        public void OnIceBroken(int tile) => _views[tile].HideIce();

        public void OnTileToTray(int tile, int slot)
        {
            float now = Time.time;
            int capacity = _state.TrayCapacity;
            TileView v = _views[tile];
            v.SetSortingBase(FlyingOrderBase + tile * OrderStride);
            v.SetShadowVisible(false);
            v.SetBrightnessImmediate(1f);
            v.Lift(_settings.TapLiftScale, _settings.FlightDuration); // отклик в кадре тапа
            v.MoveTo(_layout.SlotCenter(slot, capacity), TrayTileSize, 0f, _settings.FlightDuration);
            ExtendAnimEnd(now + _settings.FlightDuration);

            // Автосортировка: остальные плитки лотка — на свои места по порядку Core.
            ShiftTray(tile, Mathf.Max(0f, _burnEnd - now));
        }

        public void OnTileOpened(int tile)
        {
            if (_state.IsFaceDown(tile)) return; // «?» откроет OnTileRevealed
            _views[tile].AnimateBrightness(1f, _settings.OpenDuration);
            _views[tile].Lift(1.05f, _settings.OpenDuration);
        }

        public void OnTileRevealed(int tile)
        {
            _views[tile].AnimateBrightness(1f, _settings.FlipDuration);
            _views[tile].FlipFaceUp(_settings.FlipDuration);
        }

        public void OnTripleBurned(int kind, int tileA, int tileB, int tileC, int firstSlot, int comboStreak)
        {
            float now = Time.time;
            float landed = Mathf.Max(_views[tileA].MoveEndTime, Mathf.Max(_views[tileB].MoveEndTime, _views[tileC].MoveEndTime));
            float delay = Mathf.Max(0f, landed - now);
            _views[tileA].Burn(delay, _settings.BurnDuration);
            _views[tileB].Burn(delay, _settings.BurnDuration);
            _views[tileC].Burn(delay, _settings.BurnDuration);
            _burnEnd = now + delay + _settings.BurnDuration * 0.6f;
            ExtendAnimEnd(now + delay + _settings.BurnDuration);
            ShiftTray(-1, _burnEnd - now);
        }

        public void OnLocksOpened(int keyKind)
        {
            for (int t = 0; t < _views.Length; t++)
            {
                if (_board.GetLockKeyKind(t) == keyKind && _state.IsOnBoard(t)) _views[t].HideLock();
            }
        }

        public void OnOverflow() { }

        public void OnWon(bool usedSecondChance, bool usedBoosters) => Finish(GameStatus.Won);

        public void OnLost(LossReason reason) => Finish(GameStatus.Lost);

        // Бустеры и второй шанс в отображение ещё не встроены (кнопок нет — следующий шаг вместе с иконками пака).
        // Пока любое такое событие просто переставляет плитки по состоянию Core.
        public void OnTileToBuffer(int tile, int bufferSlot) => Relayout();
        public void OnTileReturned(int tile, int bufferSlot) => Relayout();
        public void OnTileClosed(int tile) => _views[tile].SetBrightnessImmediate(_settings.ClosedBrightness);
        public void OnIceRestored(int tile) { }
        public void OnShuffled() { }
        public void OnTrayCapacityChanged(int capacity) => Relayout();

        /// <summary>Завершить идущую попытку как «брошено» (перезапуск, следующий уровень). Экран результата не показывается.</summary>
        public void AbandonCurrent()
        {
            if (_state == null) return;
            _suppressFinish = true;
            _state.Abandon();
            _suppressFinish = false;
        }

        private void Finish(GameStatus status)
        {
            if (_suppressFinish) return;
            InputEnabled = false;
            float delay = Mathf.Max(0f, _animEnd - Time.time) + _settings.EndScreenDelay;
            _onFinished?.Invoke(status, delay);
        }

        private void ShiftTray(int except, float delay)
        {
            int capacity = _state.TrayCapacity;
            for (int s = 0; s < _state.TrayCount; s++)
            {
                int t = _state.GetTrayTile(s);
                if (t == except) continue;
                Vector3 target = _layout.SlotCenter(s, capacity);
                if ((_views[t].TargetPosition - target).sqrMagnitude < 1e-6f) continue;
                _views[t].MoveTo(target, TrayTileSize, delay, _settings.ShiftDuration);
                ExtendAnimEnd(Time.time + delay + _settings.ShiftDuration);
            }
        }

        private void ExtendAnimEnd(float time)
        {
            if (time > _animEnd) _animEnd = time;
        }
    }
}
