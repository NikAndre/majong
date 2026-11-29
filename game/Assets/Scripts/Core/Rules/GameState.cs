using System;
using TileMatch.Core.Levels;

namespace TileMatch.Core.Rules
{
    /// <summary>
    /// Изменяемое состояние одной попытки по правилам §3.2, §6, §7, §7.6 схемы уровня.
    /// Один и тот же код для игры, редактора, бот-солвера и тестов.
    ///
    /// Этот файл — поле, тап, лоток, сгорание, проверка §7 п. 7, снимок. Бустеры, второй шанс, «Отмена»
    /// и «подсказать ход» — в GameState.Boosters.cs.
    ///
    /// Горячие пути (тап, бустеры кроме «Перемешать», снимок, запросы) не аллоцируют: все рабочие массивы
    /// созданы в конструкторе. Не потокобезопасен: для параллельного перебора — свой экземпляр на поток (Board общий).
    /// </summary>
    public sealed partial class GameState
    {
        /// <summary>Размер лотка (§14), «+1 слот» даёт 8.</summary>
        public const int DefaultTrayCapacity = 7;
        public const int MaxTrayCapacity = 8;
        /// <summary>Буфер второго шанса — 3 места (§7.6).</summary>
        public const int BufferCapacity = 3;

        private readonly Board _board;
        private readonly int _tileCount;
        private readonly bool _comboEnabled;
        private readonly GoalType _goalType;
        private readonly int[] _orderKinds;
        private readonly int[] _orderTriples;

        // Плитки
        private readonly int[] _kind;       // текущий вид: меняет только «Перемешать»
        private readonly bool[] _onBoard;
        private readonly bool[] _inBuffer;
        private readonly int[] _coverCount;
        private readonly bool[] _iceIntact;
        private readonly bool[] _faceDown;

        // Лоток: ряд слева направо, плитки одного вида всегда стоят подряд (§7, п. 3).
        private readonly int[] _tray = new int[MaxTrayCapacity];
        private readonly int[] _trayKindCount = new int[Board.MaxKinds];
        private int _trayCount;
        private int _trayCapacity;

        // Буфер второго шанса (§7.6): ряд из 3 мест, порядок — порядок выбора.
        private readonly int[] _buffer = new int[BufferCapacity];
        private int _bufferCount;

        private readonly int[] _burnedTriples = new int[Board.MaxKinds];
        private int _tilesOnBoard;
        private int _accessibleCount;
        private int _comboStreak;
        private int _actionCount;
        private GameStatus _status;
        private LossReason _lossReason;

        public GameState(Board board)
        {
            _board = board ?? throw new ArgumentNullException(nameof(board));
            _tileCount = board.TileCount;
            LevelDefinition level = board.Level;
            _comboEnabled = level.ComboEnabled;
            _goalType = level.Goal.Type;
            int items = level.Goal.Items.Count;
            _orderKinds = new int[items];
            _orderTriples = new int[items];
            for (int i = 0; i < items; i++)
            {
                _orderKinds[i] = level.Goal.Items[i].Kind;
                _orderTriples[i] = level.Goal.Items[i].Triples;
            }

            _kind = new int[_tileCount];
            _onBoard = new bool[_tileCount];
            _inBuffer = new bool[_tileCount];
            _coverCount = new int[_tileCount];
            _iceIntact = new bool[_tileCount];
            _faceDown = new bool[_tileCount];
            _history = new UndoRecord[_tileCount + MaxTrayCapacity + BufferCapacity + 4];
            _scratchTiles = new int[_tileCount];
            _scratchKinds = new int[_tileCount];
            _scratchWork = new int[_tileCount];
            _scratchReach = new bool[_tileCount];
            Reset();
        }

        /// <summary>Удобная перегрузка: поле строится из уровня. Для перебора создавайте Board один раз.</summary>
        public GameState(LevelDefinition level) : this(new Board(level)) { }

        public Board Board => _board;

        /// <summary>
        /// Слушатель событий; null — без событий (солвер). События хода до назначения слушателя не приходят:
        /// после создания смотрите <see cref="Status"/> (уровень в обход валидатора может быть в тупике со старта).
        /// </summary>
        public IGameListener Listener { get; set; }

        public GameStatus Status => _status;
        public LossReason LossReason => _lossReason;
        public int TilesOnBoard => _tilesOnBoard;
        /// <summary>Сколько плиток на поле доступно для тапа прямо сейчас (буфер не считается).</summary>
        public int AccessibleCount => _accessibleCount;
        public int TrayCount => _trayCount;
        public int TrayCapacity => _trayCapacity;
        public int BufferCount => _bufferCount;
        /// <summary>Счётчик комбо-серии s (§8.3); всегда 0, если комбо выключено в уровне.</summary>
        public int ComboStreak => _comboStreak;
        /// <summary>Число действий, изменивших состояние: тапы, бустеры, второй шанс, «Отмена».</summary>
        public int ActionCount => _actionCount;

        /// <summary>Вернуть партию в начало уровня (новая попытка). Лимит вторых шансов сохраняется.</summary>
        public void Reset()
        {
            // Сначала сгоревшие тройки: от них зависит IsLockedNow в цикле ниже (P1-1 QA 28.11).
            Array.Clear(_burnedTriples, 0, _burnedTriples.Length);
            _tilesOnBoard = _tileCount;
            _accessibleCount = 0;
            for (int t = 0; t < _tileCount; t++)
            {
                _kind[t] = _board.GetKind(t);
                _onBoard[t] = true;
                _inBuffer[t] = false;
                int cover = _board.GetInitialCoverCount(t);
                _coverCount[t] = cover;
                _iceIntact[t] = _board.HasIce(t);
                // «?» лежит рубашкой вверх, пока закрыта (§7.2). Открытая на старте — ошибка валидатора (§12.2, п. 10);
                // если такой уровень всё же пришёл, она сразу считается перевёрнутой.
                _faceDown[t] = _board.IsHidden(t) && cover > 0;
                if (cover == 0 && !IsLockedNow(t)) _accessibleCount++;
            }
            Array.Clear(_tray, 0, _tray.Length);
            Array.Clear(_trayKindCount, 0, _trayKindCount.Length);
            _trayCount = 0;
            _trayCapacity = DefaultTrayCapacity;
            Array.Clear(_buffer, 0, _buffer.Length);
            _bufferCount = 0;
            _comboStreak = 0;
            _actionCount = 0;
            _historyCount = 0;
            _extraSlotUsed = false;
            _secondChancesUsed = 0;
            _usedSecondChance = false;
            _usedBoosters = false;
            _status = GameStatus.Playing;
            _lossReason = LossReason.None;
            // Защита от уровня, обошедшего валидатор: тупик с первого хода.
            EvaluateStatus();
        }

        // ---------------------------------------------------------------- запросы по плиткам

        /// <summary>Текущий вид плитки. Совпадает с Board.GetKind, пока не было «Перемешать».</summary>
        public int GetKind(int tile) => _kind[tile];

        public bool IsOnBoard(int tile) => _onBoard[tile];

        /// <summary>Плитка в буфере второго шанса.</summary>
        public bool IsInBuffer(int tile) => _inBuffer[tile];

        /// <summary>Плитка на поле и её не перекрывает ни одна плитка на поле (§3.2).</summary>
        public bool IsOpen(int tile) => _onBoard[tile] && _coverCount[tile] == 0;

        /// <summary>Плитка на поле открыта и не заперта — по ней можно тапнуть (§3.2). Лёд доступности не отменяет.</summary>
        public bool IsAccessible(int tile) => _onBoard[tile] && _coverCount[tile] == 0 && !IsLockedNow(tile);

        /// <summary>Замок на плитке ещё закрыт (§7.3).</summary>
        public bool IsLockedNow(int tile)
        {
            int key = _board.GetLockKeyKind(tile);
            return key >= 0 && _burnedTriples[key] == 0;
        }

        public bool HasIntactIce(int tile) => _iceIntact[tile];

        /// <summary>«?» лежит рубашкой вверх: вид игроку не виден (§7.2).</summary>
        public bool IsFaceDown(int tile) => _faceDown[tile];

        /// <summary>Сколько плиток на поле сейчас перекрывают данную (счётчик §3.2).</summary>
        public int GetCoverCount(int tile) => _coverCount[tile];

        /// <summary>Записать доступные для тапа плитки поля по возрастанию индекса (без буфера). Возвращает их число.</summary>
        public int CopyAccessibleTiles(int[] output)
        {
            int count = 0;
            for (int t = 0; t < _tileCount && count < output.Length; t++)
            {
                if (IsAccessible(t)) output[count++] = t;
            }
            return count;
        }

        // ---------------------------------------------------------------- видимое состояние (§13)

        /// <summary>
        /// Маска накрытых четвертей плитки плитками выше, лежащими на поле:
        /// бит 0 — левая верхняя, 1 — правая верхняя, 2 — левая нижняя, 3 — правая нижняя.
        /// Считается по запросу (бот, редактор), в игре на каждом тапе не нужен.
        /// </summary>
        public int GetCoveredQuartersMask(int tile)
        {
            int tx = _board.GetX(tile);
            int ty = _board.GetY(tile);
            int mask = 0;
            ReadOnlySpan<int> coverers = _board.GetCoverers(tile);
            for (int i = 0; i < coverers.Length; i++)
            {
                int a = coverers[i];
                if (!_onBoard[a]) continue;
                int dx = _board.GetX(a) - tx; // -1..1
                int dy = _board.GetY(a) - ty;
                // Клетка (tx+qx, ty+qy) лежит в [ax, ax+2) ⇔ dx ∈ {qx-1, qx}.
                bool left = dx <= 0;   // qx = 0
                bool right = dx >= 0;  // qx = 1
                bool top = dy <= 0;    // qy = 0
                bool bottom = dy >= 0; // qy = 1
                if (left && top) mask |= 1;
                if (right && top) mask |= 2;
                if (left && bottom) mask |= 4;
                if (right && bottom) mask |= 8;
            }
            return mask;
        }

        /// <summary>Сколько четвертей плитки (0–4) не накрыто плитками на поле выше (§13).</summary>
        public int GetUncoveredQuarters(int tile)
        {
            int mask = GetCoveredQuartersMask(tile);
            int covered = (mask & 1) + ((mask >> 1) & 1) + ((mask >> 2) & 1) + ((mask >> 3) & 1);
            return 4 - covered;
        }

        /// <summary>Известен ли игроку вид плитки на поле: нет у «?» рубашкой вверх (§13).</summary>
        public bool IsKindKnown(int tile) => !_faceDown[tile];

        // ---------------------------------------------------------------- лоток, буфер, цель

        /// <summary>Плитка на месте slot лотка (0 — левое).</summary>
        public int GetTrayTile(int slot)
        {
            if ((uint)slot >= (uint)_trayCount) throw new ArgumentOutOfRangeException(nameof(slot));
            return _tray[slot];
        }

        public int GetTrayCountOfKind(int kind) => _trayKindCount[kind];

        /// <summary>Плитка на месте index буфера (0 — левое).</summary>
        public int GetBufferTile(int index)
        {
            if ((uint)index >= (uint)_bufferCount) throw new ArgumentOutOfRangeException(nameof(index));
            return _buffer[index];
        }

        /// <summary>Сколько троек вида сгорело с начала попытки (заказ, замки).</summary>
        public int GetBurnedTriples(int kind) => _burnedTriples[kind];

        /// <summary>Цель уровня выполнена (§6).</summary>
        public bool IsGoalMet()
        {
            // Механика: новый тип цели — новая ветка здесь и в LevelParser.ParseGoal.
            switch (_goalType)
            {
                case GoalType.Order:
                    for (int i = 0; i < _orderKinds.Length; i++)
                    {
                        if (_burnedTriples[_orderKinds[i]] < _orderTriples[i]) return false;
                    }
                    return true;
                default:
                    return _tilesOnBoard == 0 && _bufferCount == 0;
            }
        }

        // ---------------------------------------------------------------- тап

        /// <summary>
        /// Тап по плитке поля или буфера (§7, пп. 1–7). Плитка буфера всегда доступна и уходит в лоток
        /// по тем же правилам (§7.6). Без аллокаций.
        /// </summary>
        public TapResult Tap(int tile)
        {
            if (_status != GameStatus.Playing || (uint)tile >= (uint)_tileCount) return TapResult.Ignored;
            if (_inBuffer[tile]) return TakeFromBuffer(tile);
            if (!_onBoard[tile]) return TapResult.NotOnBoard;
            if (_coverCount[tile] > 0) return TapResult.Blocked;
            // Механика lock: открытую запертую плитку взять нельзя (§7.3).
            if (IsLockedNow(tile)) return TapResult.Locked;

            _actionCount++;

            // Механика ice: тап разбивает лёд, ход заканчивается (§7.1). Это отдельное действие для «Отмены».
            if (_iceIntact[tile])
            {
                _iceIntact[tile] = false;
                PushHistory(UndoKind.BreakIce, tile, -1);
                Listener?.OnIceBroken(tile);
                EvaluateStatus();
                return TapResult.IceBroken;
            }

            // п. 3: плитка уходит с поля в лоток.
            PushHistory(UndoKind.TakeFromBoard, tile, -1);
            _onBoard[tile] = false;
            _tilesOnBoard--;
            _accessibleCount--;
            int kind = _kind[tile];
            int slot = InsertIntoTray(tile, kind);
            Listener?.OnTileToTray(tile, slot);

            // п. 4: счётчики перекрытий плиток под взятой, «?» переворачиваются.
            UncoverBelow(tile);

            // пп. 5–6: сгорание (обнуляет историю «Отмены»), замки, заказ.
            TryBurn(kind);

            // п. 7.
            EvaluateStatus();
            return TapResult.Taken;
        }

        private TapResult TakeFromBuffer(int tile)
        {
            int index = RemoveFromBuffer(tile);
            _actionCount++;
            PushHistory(UndoKind.TakeFromBuffer, tile, index);
            int kind = _kind[tile];
            int slot = InsertIntoTray(tile, kind);
            Listener?.OnTileToTray(tile, slot);
            TryBurn(kind);
            EvaluateStatus();
            return TapResult.Taken;
        }

        /// <summary>Отказ от второго шанса и «+1 слот» в Overflow → Lost с причиной «переполнение» (§7.6).</summary>
        public bool DeclineRescue()
        {
            if (_status != GameStatus.Overflow) return false;
            SetLost(LossReason.Overflow);
            return true;
        }

        /// <summary>Перезапуск или выход в меню: попытка завершается как Lost «брошено» (§7.6).</summary>
        public bool Abandon()
        {
            if (_status != GameStatus.Playing && _status != GameStatus.Overflow) return false;
            SetLost(LossReason.Abandoned);
            return true;
        }

        // ---------------------------------------------------------------- общие шаги

        private int InsertIntoTray(int tile, int kind)
        {
            // Встаёт сразу за последней плиткой своего вида, иначе — в конец (§7, п. 3).
            int pos = _trayCount;
            if (_trayKindCount[kind] > 0)
            {
                for (int i = _trayCount - 1; i >= 0; i--)
                {
                    if (_kind[_tray[i]] == kind)
                    {
                        pos = i + 1;
                        break;
                    }
                }
            }
            for (int i = _trayCount; i > pos; i--) _tray[i] = _tray[i - 1];
            _tray[pos] = tile;
            _trayCount++;
            _trayKindCount[kind]++;
            return pos;
        }

        /// <summary>Убрать плитку из лотка со сдвигом влево. Возвращает её место.</summary>
        private int RemoveFromTray(int tile)
        {
            int pos = 0;
            while (_tray[pos] != tile) pos++;
            for (int i = pos; i + 1 < _trayCount; i++) _tray[i] = _tray[i + 1];
            _trayCount--;
            _tray[_trayCount] = 0;
            _trayKindCount[_kind[tile]]--;
            return pos;
        }

        /// <summary>Убрать плитку из буфера со сдвигом влево. Возвращает её место.</summary>
        private int RemoveFromBuffer(int tile)
        {
            int pos = 0;
            while (_buffer[pos] != tile) pos++;
            for (int i = pos; i + 1 < _bufferCount; i++) _buffer[i] = _buffer[i + 1];
            _bufferCount--;
            _buffer[_bufferCount] = 0;
            _inBuffer[tile] = false;
            return pos;
        }

        private void UncoverBelow(int tile)
        {
            ReadOnlySpan<int> covered = _board.GetCovered(tile);
            for (int i = 0; i < covered.Length; i++)
            {
                int c = covered[i];
                if (--_coverCount[c] != 0 || !_onBoard[c]) continue;
                Listener?.OnTileOpened(c);
                // Механика hidden: открывшаяся «?» переворачивается навсегда (§7.2).
                if (_faceDown[c])
                {
                    _faceDown[c] = false;
                    Listener?.OnTileRevealed(c);
                }
                if (!IsLockedNow(c)) _accessibleCount++;
            }
        }

        private void TryBurn(int kind)
        {
            if (_trayKindCount[kind] < 3) return;

            int first = 0;
            while (_kind[_tray[first]] != kind) first++;
            int a = _tray[first], b = _tray[first + 1], c = _tray[first + 2];
            for (int i = first; i + 3 < _trayCount; i++) _tray[i] = _tray[i + 3];
            _trayCount -= 3;
            _tray[_trayCount] = 0;
            _tray[_trayCount + 1] = 0;
            _tray[_trayCount + 2] = 0;
            _trayKindCount[kind] = 0;

            // Комбо (§8.3): лоток пуст после сгорания → s+1, иначе 0. Буфер не учитывается.
            if (_comboEnabled) _comboStreak = _trayCount == 0 ? _comboStreak + 1 : 0;

            CompleteBurn(kind, a, b, c, first);
        }

        /// <summary>Общая часть сгорания (тап и «Подсказка»): счёт, событие, замки, история «Отмены».</summary>
        private void CompleteBurn(int kind, int a, int b, int c, int firstSlot)
        {
            _burnedTriples[kind]++;
            // Сгорание необратимо: «Отмена» не переходит через него (§7, п. 5).
            _historyCount = 0;
            Listener?.OnTripleBurned(kind, a, b, c, firstSlot, _comboStreak);

            // Механика lock: первая сгоревшая тройка вида открывает все замки с этим ключом (§7.3).
            if (_burnedTriples[kind] == 1 && _board.HasLocks) OpenLocks(kind);
        }

        private void OpenLocks(int keyKind)
        {
            bool any = false;
            for (int t = 0; t < _tileCount; t++)
            {
                if (_board.GetLockKeyKind(t) != keyKind) continue;
                any = true;
                if (_onBoard[t] && _coverCount[t] == 0) _accessibleCount++;
            }
            if (any) Listener?.OnLocksOpened(keyKind);
        }

        /// <summary>
        /// §7, п. 7: победа → Won; лоток полон → Overflow; тупик → Lost.
        /// Вызывается после каждого действия, меняющего состояние, в том числе после бустеров и второго шанса.
        /// </summary>
        private void EvaluateStatus()
        {
            if (_status != GameStatus.Playing) return;
            if (IsGoalMet())
            {
                _status = GameStatus.Won;
                Listener?.OnWon(_usedSecondChance, _usedBoosters);
                return;
            }
            if (_trayCount >= _trayCapacity)
            {
                _status = GameStatus.Overflow;
                Listener?.OnOverflow();
                return;
            }
            // Тупик (§7.4): ни на поле, ни в буфере нет доступной плитки.
            if (_accessibleCount == 0 && _bufferCount == 0) SetLost(LossReason.Deadlock);
        }

        private void SetLost(LossReason reason)
        {
            _status = GameStatus.Lost;
            _lossReason = reason;
            Listener?.OnLost(reason);
        }

        // ---------------------------------------------------------------- снимок для перебора

        /// <summary>Создать снимок, совместимый с этим полем (аллоцирует — создавайте заранее и переиспользуйте).</summary>
        public GameSnapshot CreateSnapshot()
        {
            var s = new GameSnapshot(_board);
            CaptureTo(s);
            return s;
        }

        /// <summary>Записать состояние в снимок без аллокаций (включая историю «Отмены» и флаги бустеров).</summary>
        public void CaptureTo(GameSnapshot snapshot)
        {
            CheckSnapshot(snapshot);
            Array.Copy(_kind, snapshot.Kind, _tileCount);
            Array.Copy(_onBoard, snapshot.OnBoard, _tileCount);
            Array.Copy(_inBuffer, snapshot.InBuffer, _tileCount);
            Array.Copy(_coverCount, snapshot.CoverCount, _tileCount);
            Array.Copy(_iceIntact, snapshot.IceIntact, _tileCount);
            Array.Copy(_faceDown, snapshot.FaceDown, _tileCount);
            Array.Copy(_tray, snapshot.Tray, MaxTrayCapacity);
            Array.Copy(_trayKindCount, snapshot.TrayKindCount, Board.MaxKinds);
            Array.Copy(_buffer, snapshot.Buffer, BufferCapacity);
            Array.Copy(_burnedTriples, snapshot.BurnedTriples, Board.MaxKinds);
            Array.Copy(_history, snapshot.History, _historyCount);
            snapshot.HistoryCount = _historyCount;
            snapshot.TrayCount = _trayCount;
            snapshot.TrayCapacity = _trayCapacity;
            snapshot.BufferCount = _bufferCount;
            snapshot.TilesOnBoard = _tilesOnBoard;
            snapshot.AccessibleCount = _accessibleCount;
            snapshot.ComboStreak = _comboStreak;
            snapshot.ActionCount = _actionCount;
            snapshot.Status = _status;
            snapshot.LossReason = _lossReason;
            snapshot.ExtraSlotUsed = _extraSlotUsed;
            snapshot.SecondChancesUsed = _secondChancesUsed;
            snapshot.UsedSecondChance = _usedSecondChance;
            snapshot.UsedBoosters = _usedBoosters;
        }

        /// <summary>Восстановить состояние из снимка без аллокаций. События не шлются.</summary>
        public void RestoreFrom(GameSnapshot snapshot)
        {
            CheckSnapshot(snapshot);
            Array.Copy(snapshot.Kind, _kind, _tileCount);
            Array.Copy(snapshot.OnBoard, _onBoard, _tileCount);
            Array.Copy(snapshot.InBuffer, _inBuffer, _tileCount);
            Array.Copy(snapshot.CoverCount, _coverCount, _tileCount);
            Array.Copy(snapshot.IceIntact, _iceIntact, _tileCount);
            Array.Copy(snapshot.FaceDown, _faceDown, _tileCount);
            Array.Copy(snapshot.Tray, _tray, MaxTrayCapacity);
            Array.Copy(snapshot.TrayKindCount, _trayKindCount, Board.MaxKinds);
            Array.Copy(snapshot.Buffer, _buffer, BufferCapacity);
            Array.Copy(snapshot.BurnedTriples, _burnedTriples, Board.MaxKinds);
            Array.Copy(snapshot.History, _history, snapshot.HistoryCount);
            _historyCount = snapshot.HistoryCount;
            _trayCount = snapshot.TrayCount;
            _trayCapacity = snapshot.TrayCapacity;
            _bufferCount = snapshot.BufferCount;
            _tilesOnBoard = snapshot.TilesOnBoard;
            _accessibleCount = snapshot.AccessibleCount;
            _comboStreak = snapshot.ComboStreak;
            _actionCount = snapshot.ActionCount;
            _status = snapshot.Status;
            _lossReason = snapshot.LossReason;
            _extraSlotUsed = snapshot.ExtraSlotUsed;
            _secondChancesUsed = snapshot.SecondChancesUsed;
            _usedSecondChance = snapshot.UsedSecondChance;
            _usedBoosters = snapshot.UsedBoosters;
        }

        /// <summary>Копия партии (аллоцирует) — для отладки и редактора, в переборе используйте снимки.</summary>
        public GameState Clone()
        {
            var copy = new GameState(_board) { SecondChanceLimit = SecondChanceLimit };
            copy.RestoreFrom(CreateSnapshot());
            return copy;
        }

        private void CheckSnapshot(GameSnapshot snapshot)
        {
            if (snapshot == null) throw new ArgumentNullException(nameof(snapshot));
            if (!ReferenceEquals(snapshot.Board, _board))
                throw new ArgumentException("Снимок создан для другого поля", nameof(snapshot));
        }

        // ---------------------------------------------------------------- ключ состояния для мемоизации

        /// <summary>Длина ключа <see cref="WriteStateKey"/> в ulong.</summary>
        public int StateKeyLength => (2 * _tileCount + 63) / 64;

        /// <summary>
        /// Ключ состояния для перебора (§2.2): какие плитки сняты с поля и где разбит лёд.
        /// Лоток по нему однозначен только без бустеров и второго шанса (так считает солвер, §12.2, п. 7):
        /// тогда в лотке n mod 3 плиток каждого вида, а порядок мест на правила не влияет. Без аллокаций.
        /// </summary>
        public void WriteStateKey(ulong[] key)
        {
            if (key.Length < StateKeyLength) throw new ArgumentException("Короткий буфер ключа", nameof(key));
            Array.Clear(key, 0, StateKeyLength);
            for (int t = 0; t < _tileCount; t++)
            {
                if (!_onBoard[t]) key[t >> 6] |= 1UL << (t & 63);
                int b = _tileCount + t;
                if (_onBoard[t] && _board.HasIce(t) && !_iceIntact[t]) key[b >> 6] |= 1UL << (b & 63);
            }
        }
    }
}
