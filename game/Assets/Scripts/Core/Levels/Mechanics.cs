using System;

namespace TileMatch.Core.Levels
{
    /// <summary>
    /// Механики, меняющие правила (§10.2). Значение флага — то, что клиент умеет.
    /// Новая механика: флаг здесь, id в <see cref="Mechanics.TryParse"/>, параметры в LevelParser.ParseMods,
    /// правило в GameState (точки расширения помечены «Механика:»).
    /// </summary>
    [Flags]
    public enum Mechanic
    {
        None = 0,
        Ice = 1 << 0,
        Hidden = 1 << 1,
        Lock = 1 << 2,
        Order = 1 << 3
    }

    public static class Mechanics
    {
        public const string IceId = "ice";
        public const string HiddenId = "hidden";
        public const string LockId = "lock";
        public const string OrderId = "order";

        /// <summary>Зарезервированы (§9): формат занят, клиент v1 их не знает и уровень не грузит.</summary>
        public static readonly string[] ReservedIds = { "bomb", "glue", "sideStack" };

        /// <summary>Механики, которые знает этот клиент.</summary>
        public const Mechanic Supported = Mechanic.Ice | Mechanic.Hidden | Mechanic.Lock | Mechanic.Order;

        /// <summary>Id механики из requires → флаг. false — механика незнакома клиенту (в т.ч. зарезервированная).</summary>
        public static bool TryParse(string id, out Mechanic mechanic)
        {
            switch (id)
            {
                case IceId: mechanic = Mechanic.Ice; return true;
                case HiddenId: mechanic = Mechanic.Hidden; return true;
                case LockId: mechanic = Mechanic.Lock; return true;
                case OrderId: mechanic = Mechanic.Order; return true;
                default: mechanic = Mechanic.None; return false;
            }
        }

        /// <summary>Id из реестра requires, включая зарезервированные (§10.2).</summary>
        public static bool IsRegistryId(string id)
        {
            if (TryParse(id, out _)) return true;
            for (int i = 0; i < ReservedIds.Length; i++)
            {
                if (ReservedIds[i] == id) return true;
            }
            return false;
        }
    }
}
