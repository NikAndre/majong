using System;

namespace TileMatch.Core.Rules
{
    /// <summary>Что отменяет «Отмена» (§7.6).</summary>
    internal enum UndoKind : byte
    {
        BreakIce,
        TakeFromBoard,
        TakeFromBuffer
    }

    /// <summary>Запись истории «Отмены»: действие, плитка, место в буфере (для взятия из буфера), комбо до действия.</summary>
    internal struct UndoRecord
    {
        public UndoKind Kind;
        public int Tile;
        public int BufferSlot;
        public int ComboBefore;
    }

    /// <summary>
    /// Бустеры, второй шанс, «Отмена» и «подсказать ход» по §7.6 схемы уровня.
    /// Все, кроме «Перемешать», без аллокаций; «Перемешать» тоже работает на заранее созданных массивах.
    /// После каждого действия — проверка §7, п. 7 (EvaluateStatus).
    /// </summary>
    public sealed partial class GameState
    {
        /// <summary>Сколько случайных перестановок пробует «Перемешать», прежде чем оставить раскладку как есть.</summary>
        public const int MaxShuffleAttempts = 1000;

        // История «Отмены»: только действия после последнего сгорания, второго шанса, «Перемешать», «Подсказки».
        private readonly UndoRecord[] _history;
        private int _historyCount;

        private bool _extraSlotUsed;
        private int _secondChancesUsed;
        private bool _usedSecondChance;
        private bool _usedBoosters;

        // Рабочие массивы (без аллокаций в действиях).
        private readonly int[] _scratchTiles;
        private readonly int[] _scratchKinds;
        private readonly int[] _scratchWork;
        private readonly bool[] _scratchReach;
        private readonly int[] _kindCountA = new int[Board.MaxKinds];
        private readonly int[] _kindCountB = new int[Board.MaxKinds];
        private readonly int[] _kindCountC = new int[Board.MaxKinds];
        private readonly bool[] _kindOpened = new bool[Board.MaxKinds];

        /// <summary>Сколько вторых шансов разрешено за попытку (удалённый конфиг, по умолчанию 1).</summary>
        public int SecondChanceLimit { get; set; } = 1;

        public int SecondChancesUsed => _secondChancesUsed;
        public bool ExtraSlotUsed => _extraSlotUsed;
        /// <summary>Флаг победы «был второй шанс» (§7.6).</summary>
        public bool UsedSecondChance => _usedSecondChance;
        /// <summary>Флаг победы «были бустеры»: «Отмена», «Перемешать», «Подсказка», «+1 слот» (§7.6).</summary>
        public bool UsedBoosters => _usedBoosters;
        /// <summary>Сколько действий можно отменить подряд.</summary>
        public int UndoDepth => _historyCount;

        private void PushHistory(UndoKind kind, int tile, int bufferSlot)
        {
            if (_historyCount == _history.Length)
            {
                // Не бывает (между сгораниями действий не больше, чем льда + мест лотка + буфера); на всякий случай — сдвиг.
                Array.Copy(_history, 1, _history, 0, _historyCount - 1);
                _historyCount--;
            }
            _history[_historyCount++] = new UndoRecord { Kind = kind, Tile = tile, BufferSlot = bufferSlot, ComboBefore = _comboStreak };
        }

        // ---------------------------------------------------------------- «Отмена»

        public bool CanUndo => _status == GameStatus.Playing && _historyCount > 0;

        /// <summary>
        /// «Отмена» последнего действия (§7.6): взятая плитка возвращается на своё место на поле или в буфере,
        /// лоток сдвигается влево; разбитый лёд возвращается. «?» остаётся перевёрнутой, «+1 слот» — в силе,
        /// счётчик комбо восстанавливается. Не переходит через сгорание, второй шанс, «Перемешать», «Подсказку».
        /// </summary>
        public bool Undo()
        {
            if (!CanUndo) return false;
            UndoRecord r = _history[--_historyCount];
            int t = r.Tile;
            _actionCount++;
            _usedBoosters = true;
            switch (r.Kind)
            {
                case UndoKind.BreakIce:
                    _iceIntact[t] = true;
                    Listener?.OnIceRestored(t);
                    break;

                case UndoKind.TakeFromBoard:
                    RemoveFromTray(t);
                    _onBoard[t] = true;
                    _tilesOnBoard++;
                    _accessibleCount++; // в момент взятия плитка была доступна, всё, что выше, снято раньше
                    Listener?.OnTileReturned(t, -1);
                    CoverBelow(t);
                    break;

                case UndoKind.TakeFromBuffer:
                    RemoveFromTray(t);
                    int slot = Math.Min(r.BufferSlot, _bufferCount);
                    for (int i = _bufferCount; i > slot; i--) _buffer[i] = _buffer[i - 1];
                    _buffer[slot] = t;
                    _bufferCount++;
                    _inBuffer[t] = true;
                    Listener?.OnTileReturned(t, slot);
                    break;
            }
            _comboStreak = r.ComboBefore;
            EvaluateStatus();
            return true;
        }

        private void CoverBelow(int tile)
        {
            ReadOnlySpan<int> covered = _board.GetCovered(tile);
            for (int i = 0; i < covered.Length; i++)
            {
                int c = covered[i];
                if (_coverCount[c]++ != 0 || !_onBoard[c]) continue;
                Listener?.OnTileClosed(c);
                if (!IsLockedNow(c)) _accessibleCount--;
            }
        }

        // ---------------------------------------------------------------- «+1 слот»

        public bool CanUseExtraSlot =>
            !_extraSlotUsed && (_status == GameStatus.Playing || _status == GameStatus.Overflow);

        /// <summary>
        /// «+1 слот»: лоток вмещает 8 плиток до конца попытки, не больше раза за попытку. Можно до старта, в партии
        /// и в Overflow (тогда партия возвращается в Playing и сразу проверяется §7, п. 7). Историю «Отмены» не трогает.
        /// </summary>
        public bool UseExtraSlot()
        {
            if (!CanUseExtraSlot) return false;
            _extraSlotUsed = true;
            _usedBoosters = true;
            _actionCount++;
            _trayCapacity = MaxTrayCapacity;
            Listener?.OnTrayCapacityChanged(_trayCapacity);
            if (_status == GameStatus.Overflow) _status = GameStatus.Playing;
            EvaluateStatus();
            return true;
        }

        // ---------------------------------------------------------------- второй шанс

        public bool CanUseSecondChance =>
            _status == GameStatus.Overflow && _secondChancesUsed < SecondChanceLimit && _bufferCount == 0;

        /// <summary>
        /// Второй шанс (§7.6): три плитки из лотка уходят в буфер — сначала плитки видов, которых в лотке по одной,
        /// затем пары, в каждой группе слева направо. В буфере — в порядке выбора. s = 0, история «Отмены» обнуляется,
        /// партия возвращается в Playing и проверяется §7, п. 7.
        /// </summary>
        public bool UseSecondChance()
        {
            if (!CanUseSecondChance) return false;

            int picked = 0;
            for (int group = 1; group <= 2 && picked < BufferCapacity; group++)
            {
                for (int i = 0; i < _trayCount && picked < BufferCapacity; i++)
                {
                    int t = _tray[i];
                    if (_trayKindCount[_kind[t]] == group) _scratchTiles[picked++] = t;
                }
            }
            for (int j = 0; j < picked; j++)
            {
                int t = _scratchTiles[j];
                RemoveFromTray(t);
                _buffer[_bufferCount] = t;
                _inBuffer[t] = true;
                Listener?.OnTileToBuffer(t, _bufferCount);
                _bufferCount++;
            }

            _secondChancesUsed++;
            _usedSecondChance = true;
            _comboStreak = 0;
            _historyCount = 0;
            _actionCount++;
            _status = GameStatus.Playing;
            EvaluateStatus();
            return true;
        }

        // ---------------------------------------------------------------- «Подсказка» (бустер)

        public bool CanUseHint => _status == GameStatus.Playing && ChooseHintKind() >= 0;

        /// <summary>
        /// Вид для «Подсказки» по §7.6, пп. 1–3, или -1, если набираемых видов нет. Без аллокаций.
        /// </summary>
        public int ChooseHintKind()
        {
            // A — плиток вида в буфере и незапертых на поле (в том числе закрытых); B — в буфере и доступных на поле.
            Array.Clear(_kindCountA, 0, _kindCountA.Length);
            Array.Clear(_kindCountB, 0, _kindCountB.Length);
            for (int t = 0; t < _tileCount; t++)
            {
                if (!_onBoard[t] || IsLockedNow(t)) continue;
                _kindCountA[_kind[t]]++;
                if (_coverCount[t] == 0) _kindCountB[_kind[t]]++;
            }
            for (int i = 0; i < _bufferCount; i++)
            {
                int k = _kind[_buffer[i]];
                _kindCountA[k]++;
                _kindCountB[k]++;
            }

            // п. 2: среди видов-кандидатов из лотка — тот, которого в лотке больше; при равенстве — левее.
            int best = -1, bestTray = 0;
            for (int i = 0; i < _trayCount; i++)
            {
                int k = _kind[_tray[i]];
                int inTray = _trayKindCount[k];
                if (inTray > bestTray && inTray + _kindCountA[k] >= 3)
                {
                    best = k;
                    bestTray = inTray;
                }
            }
            if (best >= 0) return best;

            // п. 3: иначе — кандидат с наибольшим числом доступных плиток (буфер + доступные на поле); при равенстве — меньший.
            int bestQuick = -1;
            for (int k = 0; k < Board.MaxKinds; k++)
            {
                if (_trayKindCount[k] + _kindCountA[k] < 3) continue;
                if (_kindCountB[k] > bestQuick)
                {
                    best = k;
                    bestQuick = _kindCountB[k];
                }
            }
            return best;
        }

        /// <summary>
        /// «Подсказка» (§7.6): атомарно собирает тройку вида из <see cref="ChooseHintKind"/>. Недостающие плитки — из буфера
        /// слева направо, затем доступные на поле по индексу, затем закрытые незапертые по (числу перекрывающих, индексу).
        /// Лёд разбивается, «?» переворачиваются; тройка сгорает мимо лотка. Комбо не меняет, историю «Отмены» обнуляет.
        /// </summary>
        public bool UseHint()
        {
            if (_status != GameStatus.Playing) return false;
            int kind = ChooseHintKind();
            if (kind < 0) return false;

            // Всё выбирается по состоянию до нажатия.
            int need = 3 - _trayKindCount[kind];
            int picked = 0;
            for (int i = 0; i < _bufferCount && picked < need; i++)
            {
                if (_kind[_buffer[i]] == kind) _scratchTiles[picked++] = _buffer[i];
            }
            for (int t = 0; t < _tileCount && picked < need; t++)
            {
                if (_kind[t] == kind && IsAccessible(t)) _scratchTiles[picked++] = t;
            }
            while (picked < need)
            {
                int pick = -1;
                for (int t = 0; t < _tileCount; t++)
                {
                    if (!_onBoard[t] || _kind[t] != kind || _coverCount[t] == 0 || IsLockedNow(t) || _scratchReach[t]) continue;
                    if (pick < 0 || _coverCount[t] < _coverCount[pick]) pick = t;
                }
                if (pick < 0) break; // не бывает: вид — кандидат
                _scratchReach[pick] = true;
                _scratchTiles[picked++] = pick;
            }
            for (int i = 0; i < picked; i++) _scratchReach[_scratchTiles[i]] = false;

            // Плитки вида в лотке (стоят подряд).
            int firstSlot = -1, inTray = 0, trayA = -1, trayB = -1;
            for (int i = 0; i < _trayCount; i++)
            {
                if (_kind[_tray[i]] != kind) continue;
                if (firstSlot < 0) firstSlot = i;
                if (inTray == 0) trayA = _tray[i];
                else trayB = _tray[i];
                inTray++;
            }

            // Взятие с поля и из буфера.
            for (int i = 0; i < picked; i++)
            {
                int t = _scratchTiles[i];
                if (_inBuffer[t])
                {
                    RemoveFromBuffer(t);
                    continue;
                }
                bool wasAccessible = IsAccessible(t);
                if (_faceDown[t])
                {
                    _faceDown[t] = false;
                    Listener?.OnTileRevealed(t);
                }
                _iceIntact[t] = false;
                _onBoard[t] = false;
                _tilesOnBoard--;
                if (wasAccessible) _accessibleCount--;
                UncoverBelow(t);
            }
            if (trayA >= 0) RemoveFromTray(trayA);
            if (trayB >= 0) RemoveFromTray(trayB);

            int a, b, c;
            if (inTray == 0) { a = _scratchTiles[0]; b = _scratchTiles[1]; c = _scratchTiles[2]; }
            else if (inTray == 1) { a = trayA; b = _scratchTiles[0]; c = _scratchTiles[1]; }
            else { a = trayA; b = trayB; c = _scratchTiles[0]; }

            _usedBoosters = true;
            _actionCount++;
            CompleteBurn(kind, a, b, c, firstSlot); // комбо s не меняется (§8.3)
            EvaluateStatus();
            return true;
        }

        // ---------------------------------------------------------------- «Перемешать»

        public bool CanShuffle => _status == GameStatus.Playing && CountShuffleable() >= 2;

        private int CountShuffleable()
        {
            int m = 0;
            for (int t = 0; t < _tileCount; t++)
            {
                if (_onBoard[t] && !IsLockedNow(t)) m++;
            }
            return m;
        }

        /// <summary>
        /// «Перемешать» (§7.6): случайно переставляет виды между незапертыми плитками на поле (лоток, буфер и запертые
        /// не трогает; «?» остаются рубашкой вверх). Перестановка обязана сохранить достижимость ключей закрытых замков
        /// (<see cref="AreLockKeysReachable"/>): неподходящая отбрасывается и берётся следующая. Если за
        /// <see cref="MaxShuffleAttempts"/> попыток подходящей нет, раскладка остаётся прежней (она подходит).
        /// Обнуляет историю «Отмены». Аллокаций нет, но время — до MaxShuffleAttempts перестановок с проверкой.
        /// </summary>
        public bool Shuffle(IRandom random)
        {
            if (random == null) throw new ArgumentNullException(nameof(random));
            if (_status != GameStatus.Playing) return false;

            int m = 0;
            for (int t = 0; t < _tileCount; t++)
            {
                if (_onBoard[t] && !IsLockedNow(t)) _scratchTiles[m++] = t;
            }
            if (m < 2) return false;
            for (int i = 0; i < m; i++) _scratchKinds[i] = _kind[_scratchTiles[i]];

            bool ok = false;
            for (int attempt = 0; attempt < MaxShuffleAttempts && !ok; attempt++)
            {
                for (int i = 0; i < m; i++) _scratchWork[i] = _scratchKinds[i];
                for (int i = m - 1; i > 0; i--)
                {
                    int j = random.Next(i + 1);
                    int tmp = _scratchWork[i];
                    _scratchWork[i] = _scratchWork[j];
                    _scratchWork[j] = tmp;
                }
                for (int i = 0; i < m; i++) _kind[_scratchTiles[i]] = _scratchWork[i];
                ok = !_board.HasLocks || AreLockKeysReachable();
            }
            if (!ok)
            {
                for (int i = 0; i < m; i++) _kind[_scratchTiles[i]] = _scratchKinds[i];
            }

            _historyCount = 0;
            _usedBoosters = true;
            _actionCount++;
            Listener?.OnShuffled();
            EvaluateStatus();
            return true;
        }

        /// <summary>
        /// Условие §7.6 для «Перемешать» (и §12.2, п. 11 в середине партии): для каждого ещё закрытого замка с ключом K
        /// плиток вида K в лотке и буфере вместе с теми, что можно взять с поля, не открывая этот замок, не меньше 3.
        /// «Можно взять» — неподвижная точка: плитка не заперта ключом K (запертая другим ключом — только если тот уже
        /// открыт или открывается тройкой, собираемой без K) и все её перекрывающие на поле тоже берутся.
        /// Лоток и порядок ходов не учитываются. Без аллокаций.
        /// </summary>
        public bool AreLockKeysReachable()
        {
            if (!_board.HasLocks) return true;
            ReadOnlySpan<int> order = _board.TopDownOrder;

            // C — плиток вида в лотке и буфере.
            Array.Clear(_kindCountC, 0, _kindCountC.Length);
            for (int k = 0; k < Board.MaxKinds; k++) _kindCountC[k] = _trayKindCount[k];
            for (int i = 0; i < _bufferCount; i++) _kindCountC[_kind[_buffer[i]]]++;

            for (int key = 0; key < Board.MaxKinds; key++)
            {
                if (!_board.IsLockKey(key) || _burnedTriples[key] > 0) continue;

                Array.Clear(_kindOpened, 0, _kindOpened.Length);
                bool changed = true;
                while (changed)
                {
                    changed = false;
                    Array.Clear(_kindCountA, 0, _kindCountA.Length);
                    for (int oi = 0; oi < order.Length; oi++)
                    {
                        int t = order[oi];
                        if (!_onBoard[t])
                        {
                            _scratchReach[t] = true; // снятая плитка ничего не загораживает
                            continue;
                        }
                        int lk = _board.GetLockKeyKind(t);
                        bool ok = lk < 0 || _burnedTriples[lk] > 0 || (lk != key && _kindOpened[lk]);
                        if (ok)
                        {
                            ReadOnlySpan<int> coverers = _board.GetCoverers(t);
                            for (int i = 0; i < coverers.Length && ok; i++) ok = _scratchReach[coverers[i]];
                        }
                        _scratchReach[t] = ok;
                        if (ok) _kindCountA[_kind[t]]++;
                    }
                    for (int k = 0; k < Board.MaxKinds; k++)
                    {
                        if (k == key || _kindOpened[k] || _kindCountC[k] + _kindCountA[k] < 3) continue;
                        _kindOpened[k] = true;
                        changed = true;
                    }
                }
                bool holds = _kindCountC[key] + _kindCountA[key] >= 3;
                Array.Clear(_scratchReach, 0, _scratchReach.Length);
                if (!holds) return false;
            }
            return true;
        }

        // ---------------------------------------------------------------- «подсказать ход» для руки-указателя

        /// <summary>
        /// «Подсказать ход» (§2.3, §7.6) — не бустер, состояние не меняет. Плитка на поле или в буфере, по которой можно
        /// тапнуть, или -1. Порядок: больше плиток её вида в лотке → больше доступных плиток её вида (буфер + поле) →
        /// без льда раньше ледяной → буфер раньше поля → меньший индекс (в буфере — левее). Ход, после которого лоток
        /// переполнится, не предлагается. Без аллокаций.
        /// </summary>
        public int SuggestMove()
        {
            if (_status != GameStatus.Playing) return -1;

            Array.Clear(_kindCountB, 0, _kindCountB.Length);
            for (int t = 0; t < _tileCount; t++)
            {
                if (IsAccessible(t)) _kindCountB[_kind[t]]++;
            }
            for (int i = 0; i < _bufferCount; i++) _kindCountB[_kind[_buffer[i]]]++;

            int best = -1, bestTray = -1, bestAvail = -1;
            bool bestIce = true;
            // Буфер раньше поля и меньший индекс раньше — порядком обхода: заменяем только на строго лучшего.
            for (int i = 0; i < _bufferCount; i++)
                Consider(_buffer[i], false, ref best, ref bestTray, ref bestAvail, ref bestIce);
            for (int t = 0; t < _tileCount; t++)
            {
                if (IsAccessible(t)) Consider(t, _iceIntact[t], ref best, ref bestTray, ref bestAvail, ref bestIce);
            }
            return best;
        }

        private void Consider(int tile, bool ice, ref int best, ref int bestTray, ref int bestAvail, ref bool bestIce)
        {
            int k = _kind[tile];
            int inTray = _trayKindCount[k];
            // Разбить лёд лоток не меняет; взятие без сгорания при почти полном лотке — переполнение.
            if (!ice && inTray < 2 && _trayCount + 1 >= _trayCapacity) return;
            int avail = _kindCountB[k];
            bool better = best < 0
                          || inTray > bestTray
                          || (inTray == bestTray && avail > bestAvail)
                          || (inTray == bestTray && avail == bestAvail && !ice && bestIce);
            if (!better) return;
            best = tile;
            bestTray = inTray;
            bestAvail = avail;
            bestIce = ice;
        }
    }
}
