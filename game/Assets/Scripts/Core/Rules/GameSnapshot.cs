namespace TileMatch.Core.Rules
{
    /// <summary>
    /// Снимок партии для перебора и восстановления. Привязан к одному <see cref="Rules.Board"/>.
    /// Создаётся один раз (<see cref="GameState.CreateSnapshot"/> или конструктор) и переиспользуется:
    /// <see cref="GameState.CaptureTo"/> и <see cref="GameState.RestoreFrom"/> не аллоцируют.
    /// Поля внутренние: формат снимка может расти вместе с бустерами.
    /// </summary>
    public sealed class GameSnapshot
    {
        internal readonly bool[] OnBoard;
        internal readonly int[] CoverCount;
        internal readonly bool[] IceIntact;
        internal readonly bool[] FaceDown;
        internal readonly int[] Tray = new int[GameState.MaxTrayCapacity];
        internal readonly int[] TrayKindCount = new int[Rules.Board.MaxKinds];
        internal readonly int[] Buffer = new int[GameState.BufferCapacity];
        internal readonly int[] BurnedTriples = new int[Rules.Board.MaxKinds];
        internal int TrayCount;
        internal int TrayCapacity;
        internal int BufferCount;
        internal int TilesOnBoard;
        internal int AccessibleCount;
        internal int ComboStreak;
        internal int ActionCount;
        internal GameStatus Status;
        internal LossReason LossReason;

        public Board Board { get; }

        public GameSnapshot(Board board)
        {
            Board = board ?? throw new System.ArgumentNullException(nameof(board));
            int n = board.TileCount;
            OnBoard = new bool[n];
            CoverCount = new int[n];
            IceIntact = new bool[n];
            FaceDown = new bool[n];
        }

        /// <summary>Статус партии в момент снимка (без восстановления).</summary>
        public GameStatus SnapshotStatus => Status;
    }
}
