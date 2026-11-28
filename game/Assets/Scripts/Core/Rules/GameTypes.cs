namespace TileMatch.Core.Rules
{
    /// <summary>Состояние партии (§7.6).</summary>
    public enum GameStatus
    {
        /// <summary>Принимаются тапы (и позже бустеры).</summary>
        Playing,
        /// <summary>После хода лоток полон: ждём второй шанс, «+1 слот» или отказ.</summary>
        Overflow,
        Won,
        Lost
    }

    /// <summary>Причина проигрыша (§7.6).</summary>
    public enum LossReason
    {
        None,
        /// <summary>Переполнение лотка, от которого игрок не спасся (отказ в Overflow).</summary>
        Overflow,
        /// <summary>Тупик: нет доступных плиток ни на поле, ни в буфере (§7.4).</summary>
        Deadlock,
        /// <summary>Перезапуск или выход в меню.</summary>
        Abandoned
    }

    /// <summary>Итог тапа по плитке (§7, п. 1–3).</summary>
    public enum TapResult
    {
        /// <summary>Партия не в Playing или индекс вне поля — ничего не изменилось.</summary>
        Ignored,
        /// <summary>Плитки уже нет на поле.</summary>
        NotOnBoard,
        /// <summary>Плитка закрыта (её перекрывают) — ничего не изменилось.</summary>
        Blocked,
        /// <summary>Плитка открыта, но заперта — отклик «заперто», ничего не изменилось.</summary>
        Locked,
        /// <summary>Разбит лёд, плитка осталась на месте.</summary>
        IceBroken,
        /// <summary>Плитка ушла в лоток (и, возможно, тройка сгорела).</summary>
        Taken
    }

    /// <summary>
    /// События партии для Game (анимации, звук) и аналитики. Вызываются синхронно внутри хода, без аллокаций.
    /// Солверу слушатель не нужен — по умолчанию его нет.
    /// </summary>
    public interface IGameListener
    {
        /// <summary>Лёд на плитке разбит (§7.1).</summary>
        void OnIceBroken(int tile);

        /// <summary>Плитка встала в лоток на место slot; плитки правее сдвинулись на одно место вправо.</summary>
        void OnTileToTray(int tile, int slot);

        /// <summary>Плитка стала открытой: с поля ушла последняя перекрывавшая её плитка (анимация открытия).</summary>
        void OnTileOpened(int tile);

        /// <summary>Скрытая «?» перевернулась (§7.2). Приходит сразу после OnTileOpened этой плитки.</summary>
        void OnTileRevealed(int tile);

        /// <summary>
        /// Тройка сгорела: плитки a, b, c занимали места firstSlot..firstSlot+2, плитки правее сдвинулись влево на 3.
        /// comboStreak — счётчик серии s после этого сгорания (§8.3).
        /// </summary>
        void OnTripleBurned(int kind, int tileA, int tileB, int tileC, int firstSlot, int comboStreak);

        /// <summary>Открылись все замки с ключом keyKind (§7.3).</summary>
        void OnLocksOpened(int keyKind);

        /// <summary>Вход в Overflow: лоток полон после хода (§7.6, событие overflow).</summary>
        void OnOverflow();

        void OnWon();

        void OnLost(LossReason reason);
    }
}
