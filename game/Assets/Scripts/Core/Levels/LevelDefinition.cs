using System;
using System.Collections.Generic;

namespace TileMatch.Core.Levels
{
    /// <summary>Ступень сложности (§2.2). Незнакомое значение читается как Hard (§10.3, п. 5).</summary>
    public enum Difficulty
    {
        Easy,
        Medium,
        Hard
    }

    /// <summary>Тип цели (§6).</summary>
    public enum GoalType
    {
        ClearBoard,
        Order
    }

    /// <summary>Маска иллюстрации (§8.1). Незнакомое значение читается как Footprint.</summary>
    public enum IllustrationMask
    {
        Footprint,
        Bounds
    }

    /// <summary>Бустер в шаге обучения (§2.3).</summary>
    public enum BoosterId
    {
        Undo,
        Shuffle,
        Hint,
        ExtraSlot
    }

    /// <summary>Модификаторы одной плитки (§7). Новый модификатор — новое поле здесь и запись в <see cref="Mechanics"/>.</summary>
    public readonly struct TileMods
    {
        public readonly bool Ice;
        public readonly bool Hidden;
        /// <summary>Вид-ключ замка или -1, если замка нет (§7.3).</summary>
        public readonly int LockKeyKind;

        public TileMods(bool ice, bool hidden, int lockKeyKind)
        {
            Ice = ice;
            Hidden = hidden;
            LockKeyKind = lockKeyKind;
        }

        public bool HasLock => LockKeyKind >= 0;
        public bool IsEmpty => !Ice && !Hidden && !HasLock;

        public static TileMods None => new TileMods(false, false, -1);
    }

    /// <summary>Плитка из файла уровня (§3). Индекс в <see cref="LevelDefinition.Tiles"/> — id плитки.</summary>
    public readonly struct TileDefinition
    {
        public readonly int X;
        public readonly int Y;
        public readonly int Z;
        public readonly int Kind;
        public readonly TileMods Mods;

        public TileDefinition(int x, int y, int z, int kind, TileMods mods)
        {
            X = x;
            Y = y;
            Z = z;
            Kind = kind;
            Mods = mods;
        }
    }

    /// <summary>Закрепление вида за иконкой пака (§4.1).</summary>
    public readonly struct KindPin
    {
        public readonly int Kind;
        public readonly string Icon;

        public KindPin(int kind, string icon)
        {
            Kind = kind;
            Icon = icon;
        }
    }

    /// <summary>Пункт заказа (§6).</summary>
    public readonly struct OrderItem
    {
        public readonly int Kind;
        public readonly int Triples;

        public OrderItem(int kind, int triples)
        {
            Kind = kind;
            Triples = triples;
        }
    }

    /// <summary>Шаг руки-указателя (§2.3): либо плитка, либо бустер.</summary>
    public readonly struct TutorialStep
    {
        /// <summary>Индекс плитки или -1, если шаг — бустер.</summary>
        public readonly int Tile;
        public readonly BoosterId Booster;

        public TutorialStep(int tile, BoosterId booster)
        {
            Tile = tile;
            Booster = booster;
        }

        public bool IsTile => Tile >= 0;
    }

    public sealed class KindsDefinition
    {
        public int Count { get; }
        public uint Seed { get; }
        public IReadOnlyList<KindPin> Pins { get; }

        public KindsDefinition(int count, uint seed, IReadOnlyList<KindPin> pins)
        {
            Count = count;
            Seed = seed;
            Pins = pins ?? Array.Empty<KindPin>();
        }
    }

    public sealed class GoalDefinition
    {
        public GoalType Type { get; }
        /// <summary>Пункты заказа; пусто для clearBoard.</summary>
        public IReadOnlyList<OrderItem> Items { get; }

        public GoalDefinition(GoalType type, IReadOnlyList<OrderItem> items)
        {
            Type = type;
            Items = items ?? Array.Empty<OrderItem>();
        }

        public static GoalDefinition ClearBoard { get; } = new GoalDefinition(GoalType.ClearBoard, null);
    }

    public sealed class TutorialDefinition
    {
        /// <summary>Тема; незнакомая не мешает (§10.3, п. 4).</summary>
        public string Topic { get; }
        /// <summary>Шаги; пусто — рука по «подсказать ход» (§2.3).</summary>
        public IReadOnlyList<TutorialStep> Steps { get; }

        public TutorialDefinition(string topic, IReadOnlyList<TutorialStep> steps)
        {
            Topic = topic;
            Steps = steps ?? Array.Empty<TutorialStep>();
        }
    }

    public sealed class IllustrationDefinition
    {
        public int Variant { get; }
        public IllustrationMask Mask { get; }

        public IllustrationDefinition(int variant, IllustrationMask mask)
        {
            Variant = variant;
            Mask = mask;
        }
    }

    /// <summary>
    /// Неизменяемое описание уровня по docs/specs/level-schema.md v1.
    /// Получается через <see cref="LevelLoader"/>; правила партии — в <see cref="Rules.GameState"/>.
    /// </summary>
    public sealed class LevelDefinition
    {
        public const int MaxSupportedSchemaVersion = 1;

        public int SchemaVersion { get; }
        public string Id { get; }
        public int Revision { get; }
        public int Number { get; }
        /// <summary>Id пака или null для общего уровня (§2.1).</summary>
        public string Pack { get; }
        public Difficulty Difficulty { get; }
        public bool CannotLose { get; }
        /// <summary>null — уровень не обучающий.</summary>
        public TutorialDefinition Tutorial { get; }
        /// <summary>Механики из requires (§10.2).</summary>
        public Mechanic Requires { get; }
        public GoalDefinition Goal { get; }
        public KindsDefinition Kinds { get; }
        public IReadOnlyList<TileDefinition> Tiles { get; }
        /// <summary>Тег силуэта или null (§8.2).</summary>
        public string Shape { get; }
        /// <summary>null — без картинки под плитками (§8.1).</summary>
        public IllustrationDefinition Illustration { get; }
        public bool ComboEnabled { get; }

        public LevelDefinition(
            int schemaVersion, string id, int revision, int number, string pack,
            Difficulty difficulty, bool cannotLose, TutorialDefinition tutorial, Mechanic requires,
            GoalDefinition goal, KindsDefinition kinds, IReadOnlyList<TileDefinition> tiles,
            string shape, IllustrationDefinition illustration, bool comboEnabled)
        {
            SchemaVersion = schemaVersion;
            Id = id;
            Revision = revision;
            Number = number;
            Pack = pack;
            Difficulty = difficulty;
            CannotLose = cannotLose;
            Tutorial = tutorial;
            Requires = requires;
            Goal = goal ?? GoalDefinition.ClearBoard;
            Kinds = kinds ?? throw new ArgumentNullException(nameof(kinds));
            Tiles = tiles ?? throw new ArgumentNullException(nameof(tiles));
            Shape = shape;
            Illustration = illustration;
            ComboEnabled = comboEnabled;
        }

        /// <summary>
        /// Условие леммы §2.2: не больше 3 видов, в requires только ice, hidden, order.
        /// Game по нему решает, предлагать ли «Перемешать» и «Подсказку» на уровне с cannotLose.
        /// </summary>
        public bool SatisfiesCannotLoseLemma =>
            Kinds.Count <= 3 && (Requires & ~(Mechanic.Ice | Mechanic.Hidden | Mechanic.Order)) == 0;

        /// <summary>
        /// Можно ли предлагать «Перемешать» и «Подсказку» (§2.2): на уровне с cannotLose — только при выполненной лемме,
        /// иначе гарантия «проиграть нельзя» не покрывает эти бустеры.
        /// </summary>
        public bool AllowsShuffleAndHint => !CannotLose || SatisfiesCannotLoseLemma;
    }
}
