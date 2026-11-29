using System;
using System.Collections.Generic;
using TileMatch.Core.Levels;
using TileMatch.Core.Rules;
using UnityEngine;

namespace TileMatch.Game
{
    /// <summary>
    /// Показывает партию: плитки на поле, в лотке и в буфере второго шанса. Правила только в Core: ввод и кнопки
    /// бустеров передаются в <see cref="GameState"/>, отображение меняется по событиям <see cref="IGameListener"/>.
    /// На тапе и бустерах нет аллокаций: виды плиток созданы при загрузке уровня, анимации — поля TileView.
    /// </summary>
    public sealed class LevelPresenter : MonoBehaviour, IGameListener
    {
        private const int TrayOrderBase = 10000;
        private const int FlyingOrderBase = 20000;
        private const int OrderStride = 6;
        private const int BackgroundOrder = -1000;

        /// <summary>Где плитка показана сейчас (может опережать или отставать от Core на время анимации).</summary>
        private enum ViewLocation : byte
        {
            Board,
            Tray,
            Buffer,
            Gone
        }

        private ViewSettings _settings;
        private StubSprites _sprites;
        private Camera _camera;
        private Action<GameStatus, float> _onFinished;
        private Action<float> _onOverflow;

        private readonly List<TileView> _pool = new List<TileView>(64);
        private TileView[] _views = Array.Empty<TileView>();
        private ViewLocation[] _location = Array.Empty<ViewLocation>();
        private readonly SpriteRenderer[] _slots = new SpriteRenderer[GameState.MaxTrayCapacity];
        private readonly SpriteRenderer[] _bufferSlots = new SpriteRenderer[GameState.BufferCapacity];
        private SpriteRenderer _trayPanel;
        private SpriteRenderer _background;
        private Transform _root;

        private Board _board;
        private GameState _state;
        private ScreenLayout _layout;
        private float _burnEnd;
        private float _animEnd;
        private bool _suppressFinish;

        public GameState State => _state;
        /// <summary>Оформление текущей партии.</summary>
        public LevelSkin Skin { get; private set; }
        public ViewSettings Settings => _settings;
        /// <summary>Время (Time.time), когда закончатся запущенные анимации полёта, сдвига и сгорания.</summary>
        public float AnimationEndTime => _animEnd;
        public bool InputEnabled { get; set; }
        /// <summary>Раскладка экрана (для HUD и тестов).</summary>
        public ScreenLayout Layout => _layout;

        /// <summary>Безопасная зона в пикселях камеры вместо Screen.safeArea (снимки экрана в тестах, рендер в текстуру).</summary>
        public Rect? SafeAreaOverride { get; set; }

        public void Init(ViewSettings settings, StubSprites sprites, Camera camera, Action<GameStatus, float> onFinished,
            Action<float> onOverflow = null)
        {
            _settings = settings;
            _sprites = sprites;
            _camera = camera;
            _onFinished = onFinished;
            _onOverflow = onOverflow;
            _root = transform;

            _trayPanel = CreateSprite("TrayPanel", sprites.Slot, settings.TrayPanel, TrayOrderBase - 20);
            for (int i = 0; i < _slots.Length; i++)
                _slots[i] = CreateSprite("Slot" + i, sprites.Slot, settings.TraySlot, TrayOrderBase - 10);
            for (int i = 0; i < _bufferSlots.Length; i++)
            {
                _bufferSlots[i] = CreateSprite("BufferSlot" + i, sprites.Slot, settings.TraySlot, TrayOrderBase - 10);
                _bufferSlots[i].enabled = false;
            }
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
        public void StartLevel(LevelDefinition level, LevelSkin skin, int secondChanceLimit = 1)
        {
            Skin = skin;
            _trayPanel.color = skin.TrayPanel;
            for (int i = 0; i < _slots.Length; i++) _slots[i].color = skin.TraySlot;
            for (int i = 0; i < _bufferSlots.Length; i++) _bufferSlots[i].color = skin.TraySlot;
            if (_camera != null) _camera.backgroundColor = skin.Background;
            _background.sprite = skin.BackgroundSprite;
            _background.enabled = skin.BackgroundSprite != null;
            _board = new Board(level);
            _state = new GameState(_board) { Listener = this, SecondChanceLimit = secondChanceLimit };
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
            _location = new ViewLocation[n];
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
            _layout = ScreenLayout.Compute(_camera, SafeAreaOverride ?? Screen.safeArea, _settings,
                _board.Width, _board.Height, _board.LayerCount, _state.TrayCapacity);

            LayoutBackground();
            LayoutTraySlots();

            float boardSize = _layout.TileSize * (1f - _settings.TileGap);
            for (int t = 0; t < _views.Length; t++)
            {
                if (_state.IsOnBoard(t)) _views[t].Place(BoardPosition(t), boardSize);
            }
            int capacity = _state.TrayCapacity;
            for (int s = 0; s < _state.TrayCount; s++)
                _views[_state.GetTrayTile(s)].Place(_layout.SlotCenter(s, capacity), TrayTileSize);
            for (int i = 0; i < _state.BufferCount; i++)
                _views[_state.GetBufferTile(i)].Place(_layout.BufferSlotCenter(i), TrayTileSize);
        }

        /// <summary>Подложка лотка, места лотка (7 или 8) и места буфера (видны, пока буфер не пуст).</summary>
        private void LayoutTraySlots()
        {
            int capacity = _state.TrayCapacity;
            _layout.TrayPanel = PanelFor(capacity);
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
            bool buffer = _state.BufferCount > 0;
            for (int i = 0; i < _bufferSlots.Length; i++)
            {
                _bufferSlots[i].enabled = buffer;
                _bufferSlots[i].transform.localPosition = _layout.BufferSlotCenter(i);
                _bufferSlots[i].transform.localScale = new Vector3(_layout.SlotSize, _layout.SlotSize, 1f);
            }
        }

        private Rect PanelFor(int capacity)
        {
            float w = _layout.SlotStep * (capacity + 0.4f);
            float h = _layout.SlotStep * 1.3f;
            return new Rect(_layout.TrayCenter.x - w * 0.5f, _layout.TrayCenter.y - h * 0.5f, w, h);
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
        private float BoardTileSize => _layout.TileSize * (1f - _settings.TileGap);

        /// <summary>Центр плитки на поле в мировых координатах (для тестов и обучения рукой).</summary>
        public Vector3 GetBoardTilePosition(int tile) => BoardPosition(tile);

        /// <summary>Центр места буфера (для тестов и руки-указателя).</summary>
        public Vector3 GetBufferSlotPosition(int index) => _layout.BufferSlotCenter(index);

        /// <summary>Отображение плитки (для тестов).</summary>
        public TileView GetTileView(int tile) => _views[tile];

        /// <summary>Сколько мест лотка нарисовано (7 или 8) и видны ли места буфера (для тестов).</summary>
        public int VisibleTraySlots
        {
            get
            {
                int n = 0;
                for (int i = 0; i < _slots.Length; i++) if (_slots[i].enabled) n++;
                return n;
            }
        }

        public bool BufferSlotsVisible => _bufferSlots[0].enabled;

        private Vector3 BoardPosition(int t) =>
            _layout.TileCenter(_board.GetX(t), _board.GetY(t), _board.GetZ(t));

        // ------------------------------------------------------------ ввод

        /// <summary>Нажатие в мировых координатах: плитка буфера или верхняя видимая плитка поля → тап в Core.</summary>
        public void HandlePointerDown(Vector2 world)
        {
            if (!InputEnabled || _state == null || _state.Status != GameStatus.Playing) return;
            int tile = HitTestBuffer(world);
            if (tile < 0) tile = HitTest(world);
            if (tile < 0) return;

            TapResult result = _state.Tap(tile);
            if (result == TapResult.Blocked || result == TapResult.Locked)
                _views[tile].Shake(_settings.ShakeDuration);
            AfterStateChange(false);
        }

        private int HitTestBuffer(Vector2 world)
        {
            float half = _layout.SlotSize * 0.5f;
            for (int i = 0; i < _state.BufferCount; i++)
            {
                Vector3 c = _layout.BufferSlotCenter(i);
                if (Mathf.Abs(world.x - c.x) <= half && Mathf.Abs(world.y - c.y) <= half) return _state.GetBufferTile(i);
            }
            return -1;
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

        // ------------------------------------------------------------ бустеры и второй шанс (кнопки → Core)

        public bool UseUndo() => Act(_state != null && _state.Undo());
        public bool UseShuffle(IRandom random) => Act(_state != null && _state.Shuffle(random));
        public bool UseHint() => Act(_state != null && _state.UseHint());
        public bool UseExtraSlot() => Act(_state != null && _state.UseExtraSlot());
        public bool UseSecondChance() => Act(_state != null && _state.UseSecondChance());

        /// <summary>«Сдаться» на экране переполнения → Lost с причиной «переполнение» (§7.6).</summary>
        public bool DeclineRescue() => _state != null && _state.DeclineRescue();

        private bool Act(bool done)
        {
            if (done) AfterStateChange(true);
            return done;
        }

        /// <summary>
        /// После действия: разложить лоток, буфер и вернувшиеся плитки по состоянию Core; при переполнении — предложить
        /// спасение, а если спасти нечем — сразу отказ (§7.6: «предложить нечего → Lost»).
        /// </summary>
        private void AfterStateChange(bool booster)
        {
            if (booster) SyncViews(Mathf.Max(0f, _burnEnd - Time.time));
            else SyncBuffer();

            if (_state.Status != GameStatus.Overflow) return;
            InputEnabled = false;
            if (!_state.CanUseSecondChance && !_state.CanUseExtraSlot)
            {
                _state.DeclineRescue();
                return;
            }
            float delay = Mathf.Max(0f, _animEnd - Time.time) + _settings.EndScreenDelay;
            _onOverflow?.Invoke(delay);
        }

        /// <summary>Сдвинуть плитки к местам из Core: лоток, буфер, вернувшиеся на поле. Без аллокаций.</summary>
        private void SyncViews(float trayDelay)
        {
            LayoutTraySlots();
            int capacity = _state.TrayCapacity;
            for (int s = 0; s < _state.TrayCount; s++)
            {
                int t = _state.GetTrayTile(s);
                _location[t] = ViewLocation.Tray;
                MoveIfNeeded(t, _layout.SlotCenter(s, capacity), TrayTileSize, trayDelay, _settings.ShiftDuration);
            }
            SyncBuffer();
            for (int t = 0; t < _views.Length; t++)
            {
                if (!_state.IsOnBoard(t) || _location[t] == ViewLocation.Board) continue;
                ReturnToBoard(t);
            }
            if (_state.Status == GameStatus.Playing) InputEnabled = true;
        }

        private void SyncBuffer()
        {
            bool visible = _state.BufferCount > 0;
            for (int i = 0; i < _bufferSlots.Length; i++) _bufferSlots[i].enabled = visible;
            for (int i = 0; i < _state.BufferCount; i++)
            {
                int t = _state.GetBufferTile(i);
                _location[t] = ViewLocation.Buffer;
                MoveIfNeeded(t, _layout.BufferSlotCenter(i), TrayTileSize, 0f, _settings.FlightDuration);
            }
        }

        private void MoveIfNeeded(int t, Vector3 target, float size, float delay, float duration)
        {
            if ((_views[t].TargetPosition - target).sqrMagnitude < 1e-6f) return;
            _views[t].MoveTo(target, size, delay, duration);
            ExtendAnimEnd(Time.time + delay + duration);
        }

        private void ReturnToBoard(int t)
        {
            TileView v = _views[t];
            _location[t] = ViewLocation.Board;
            v.SetSortingBase(t * OrderStride);
            v.SetShadowVisible(true);
            v.SetBrightnessImmediate(_state.IsOpen(t) ? 1f : _settings.ClosedBrightness);
            v.MoveTo(BoardPosition(t), BoardTileSize, 0f, _settings.FlightDuration);
            ExtendAnimEnd(Time.time + _settings.FlightDuration);
        }

        // ------------------------------------------------------------ события Core

        public void OnIceBroken(int tile) => _views[tile].HideIce();

        public void OnTileToTray(int tile, int slot)
        {
            float now = Time.time;
            int capacity = _state.TrayCapacity;
            TileView v = _views[tile];
            _location[tile] = ViewLocation.Tray;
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
            // «Подсказка» собирает тройку мимо лотка: плитки с поля и из буфера сначала слетаются над лотком.
            GatherForBurn(tileA, 0);
            GatherForBurn(tileB, 1);
            GatherForBurn(tileC, 2);
            float landed = Mathf.Max(_views[tileA].MoveEndTime, Mathf.Max(_views[tileB].MoveEndTime, _views[tileC].MoveEndTime));
            float delay = Mathf.Max(0f, landed - now);
            _views[tileA].Burn(delay, _settings.BurnDuration);
            _views[tileB].Burn(delay, _settings.BurnDuration);
            _views[tileC].Burn(delay, _settings.BurnDuration);
            _location[tileA] = ViewLocation.Gone;
            _location[tileB] = ViewLocation.Gone;
            _location[tileC] = ViewLocation.Gone;
            _burnEnd = now + delay + _settings.BurnDuration * 0.6f;
            ExtendAnimEnd(now + delay + _settings.BurnDuration);
            ShiftTray(-1, _burnEnd - now);
        }

        private void GatherForBurn(int tile, int index)
        {
            if (_location[tile] == ViewLocation.Tray) return;
            TileView v = _views[tile];
            v.SetSortingBase(FlyingOrderBase + tile * OrderStride);
            v.SetShadowVisible(false);
            v.SetBrightnessImmediate(1f);
            var target = new Vector3(_layout.TrayCenter.x + (index - 1) * _layout.SlotStep,
                _layout.BufferCenter.y, 0f);
            v.MoveTo(target, TrayTileSize, 0f, _settings.FlightDuration);
            ExtendAnimEnd(Time.time + _settings.FlightDuration);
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

        public void OnTileToBuffer(int tile, int bufferSlot)
        {
            TileView v = _views[tile];
            _location[tile] = ViewLocation.Buffer;
            v.Lift(1.1f, _settings.FlightDuration);
            v.MoveTo(_layout.BufferSlotCenter(bufferSlot), TrayTileSize, 0f, _settings.FlightDuration);
            ExtendAnimEnd(Time.time + _settings.FlightDuration);
        }

        public void OnTileReturned(int tile, int bufferSlot)
        {
            if (bufferSlot < 0)
            {
                ReturnToBoard(tile); // «Отмена»: плитка летит обратно на своё место
            }
            else
            {
                _location[tile] = ViewLocation.Buffer;
                _views[tile].MoveTo(_layout.BufferSlotCenter(bufferSlot), TrayTileSize, 0f, _settings.FlightDuration);
                ExtendAnimEnd(Time.time + _settings.FlightDuration);
            }
        }

        public void OnTileClosed(int tile) => _views[tile].AnimateBrightness(_settings.ClosedBrightness, _settings.OpenDuration);

        public void OnIceRestored(int tile) => _views[tile].ShowIce();

        public void OnShuffled()
        {
            // Плитки на поле получают новые виды: лицевые переворачиваются с новой иконкой, «?» — без изменений.
            for (int t = 0; t < _views.Length; t++)
            {
                if (!_state.IsOnBoard(t)) continue;
                int k = _state.GetKind(t);
                _views[t].ChangeKind(Skin.KindIcons[k], Skin.KindColors[k], Skin.KindIconScale[k], _settings.FlipDuration);
            }
            ExtendAnimEnd(Time.time + _settings.FlipDuration);
        }

        public void OnTrayCapacityChanged(int capacity) => LayoutTraySlots();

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
                MoveIfNeeded(t, _layout.SlotCenter(s, capacity), TrayTileSize, delay, _settings.ShiftDuration);
            }
        }

        private void ExtendAnimEnd(float time)
        {
            if (time > _animEnd) _animEnd = time;
        }
    }
}
