using System.Collections.Generic;
using System.Text.RegularExpressions;
using TileMatch.Core.Json;

namespace TileMatch.Core.Levels
{
    /// <summary>
    /// Разбор JSON уровня в <see cref="LevelDefinition"/> по схеме v1: типы, диапазоны, шаблоны
    /// и правила совместимости §10.3. Структурные правила §12.2 проверяет <see cref="LevelStructureValidator"/>.
    /// Обычно вызывается через <see cref="LevelLoader"/>. Не горячий путь.
    /// </summary>
    public static class LevelParser
    {
        public const int MinTiles = 3;
        public const int MaxTiles = 300;
        public const int MaxCoordinate = 30;
        public const int MaxLayer = 15;
        public const int MaxKinds = 15;

        private static readonly Regex IdPattern = new Regex("^[a-z0-9]+(-[a-z0-9]+)*$", RegexOptions.CultureInvariant);
        private static readonly Regex PackPattern = new Regex("^[A-Z][A-Za-z0-9]{1,31}$", RegexOptions.CultureInvariant);
        private static readonly Regex ShapePattern = new Regex("^[a-z][a-zA-Z0-9]{0,31}$", RegexOptions.CultureInvariant);
        private static readonly Regex IconPattern = new Regex("^[a-z][a-z0-9_]{0,47}$", RegexOptions.CultureInvariant);

        /// <summary>
        /// Разобрать JSON. Level != null только если нет ни одной проблемы.
        /// Проблемы добавляются в <paramref name="issues"/>.
        /// </summary>
        public static LevelDefinition Parse(string json, List<LevelIssue> issues)
        {
            int issuesBefore = issues.Count;
            if (!JsonParser.TryParse(json, out JsonNode root, out string error))
            {
                issues.Add(new LevelIssue(LevelIssueCode.MalformedJson, "", error));
                return null;
            }
            if (root.Kind != JsonKind.Object)
            {
                issues.Add(new LevelIssue(LevelIssueCode.WrongType, "", "корень уровня должен быть объектом"));
                return null;
            }

            var ctx = new Context(issues);

            // §10.3, п. 1: версия формата проверяется первой — дальше формат может быть другим.
            int schemaVersion = ctx.Int(root, "schemaVersion", "schemaVersion", true, 1, int.MaxValue, 0);
            if (schemaVersion > LevelDefinition.MaxSupportedSchemaVersion)
            {
                issues.Add(new LevelIssue(LevelIssueCode.UnsupportedSchemaVersion, "schemaVersion",
                    $"schemaVersion {schemaVersion} новее поддерживаемой {LevelDefinition.MaxSupportedSchemaVersion}"));
                return null;
            }

            Mechanic requires = ParseRequires(ctx, root.Get("requires"));

            string id = ctx.String(root, "id", "id", true, null);
            if (id != null && (id.Length > 32 || !IdPattern.IsMatch(id)))
                ctx.Add(LevelIssueCode.BadPattern, "id", "id не соответствует ^[a-z0-9]+(-[a-z0-9]+)*$ или длиннее 32");

            int revision = ctx.Int(root, "revision", "revision", true, 1, int.MaxValue, 1);
            int number = ctx.Int(root, "number", "number", true, 1, 9999, 1);

            string pack = ctx.String(root, "pack", "pack", false, null);
            if (pack != null && !PackPattern.IsMatch(pack))
                ctx.Add(LevelIssueCode.BadPattern, "pack", "pack не соответствует ^[A-Z][A-Za-z0-9]{1,31}$");

            string difficultyText = ctx.String(root, "difficulty", "difficulty", true, "hard");
            Difficulty difficulty = difficultyText == "easy" ? Difficulty.Easy
                : difficultyText == "medium" ? Difficulty.Medium
                : Difficulty.Hard; // §10.3, п. 5: незнакомое — как hard

            bool cannotLose = ctx.Bool(root, "cannotLose", "cannotLose", false);
            TutorialDefinition tutorial = ParseTutorial(ctx, root.Get("tutorial"));
            GoalDefinition goal = ParseGoal(ctx, root.Get("goal"));
            KindsDefinition kinds = ParseKinds(ctx, root.Get("kinds"));
            List<TileDefinition> tiles = ParseTiles(ctx, root.Get("tiles"));

            string shape = ctx.String(root, "shape", "shape", false, null);
            if (shape != null && !ShapePattern.IsMatch(shape))
                ctx.Add(LevelIssueCode.BadPattern, "shape", "shape не соответствует ^[a-z][a-zA-Z0-9]{0,31}$");

            IllustrationDefinition illustration = ParseIllustration(ctx, root.Get("illustration"));
            bool comboEnabled = ParseCombo(ctx, root.Get("combo"));

            // Перекрёстные правила JSON Schema (§12.1).
            if (difficultyText == "hard" && (cannotLose || tutorial != null))
                ctx.Add(LevelIssueCode.HardWithCannotLoseOrTutorial, "difficulty", "hard не сочетается с cannotLose и tutorial");
            if (kinds != null && kinds.Pins.Count > 0 && pack == null)
                ctx.Add(LevelIssueCode.PinsWithoutPack, "kinds.pins", "pins допустимы только при заданном pack");
            if (tiles != null && goal != null)
                CheckRequiresMatchesUsage(ctx, requires, goal, tiles);

            if (issues.Count > issuesBefore) return null;

            return new LevelDefinition(schemaVersion, id, revision, number, pack, difficulty, cannotLose, tutorial,
                requires, goal, kinds, tiles.ToArray(), shape, illustration, comboEnabled);
        }

        private static Mechanic ParseRequires(Context ctx, JsonNode node)
        {
            if (node == null) return Mechanic.None;
            if (node.Kind != JsonKind.Array)
            {
                ctx.Add(LevelIssueCode.WrongType, "requires", "requires должен быть массивом");
                return Mechanic.None;
            }
            Mechanic result = Mechanic.None;
            var seen = new HashSet<string>();
            for (int i = 0; i < node.Items.Count; i++)
            {
                string path = $"requires[{i}]";
                JsonNode item = node.Items[i];
                if (item.Kind != JsonKind.String)
                {
                    ctx.Add(LevelIssueCode.WrongType, path, "id механики должен быть строкой");
                    continue;
                }
                if (!seen.Add(item.StringValue))
                {
                    ctx.Add(LevelIssueCode.DuplicateValue, path, $"механика {item.StringValue} указана дважды");
                    continue;
                }
                if (Mechanics.TryParse(item.StringValue, out Mechanic m)) result |= m;
                else ctx.Add(LevelIssueCode.UnknownMechanic, path, $"механика {item.StringValue} не известна клиенту");
            }
            return result;
        }

        private static TutorialDefinition ParseTutorial(Context ctx, JsonNode node)
        {
            if (node == null) return null;
            if (node.Kind != JsonKind.Object)
            {
                ctx.Add(LevelIssueCode.WrongType, "tutorial", "tutorial должен быть объектом");
                return null;
            }
            string topic = ctx.String(node, "topic", "tutorial.topic", true, null);
            var steps = new List<TutorialStep>();
            JsonNode stepsNode = node.Get("steps");
            if (stepsNode != null)
            {
                if (stepsNode.Kind != JsonKind.Array || stepsNode.Count < 1 || stepsNode.Count > 30)
                {
                    ctx.Add(LevelIssueCode.WrongType, "tutorial.steps", "steps — массив из 1..30 шагов");
                }
                else
                {
                    for (int i = 0; i < stepsNode.Items.Count; i++)
                    {
                        string path = $"tutorial.steps[{i}]";
                        JsonNode s = stepsNode.Items[i];
                        if (s.Kind != JsonKind.Object)
                        {
                            ctx.Add(LevelIssueCode.WrongType, path, "шаг должен быть объектом");
                            continue;
                        }
                        JsonNode tileNode = s.Get("tile");
                        JsonNode boosterNode = s.Get("booster");
                        if (tileNode != null && boosterNode != null)
                        {
                            ctx.Add(LevelIssueCode.WrongType, path, "шаг — либо tile, либо booster");
                            continue;
                        }
                        if (tileNode != null)
                        {
                            int tile = ctx.Int(s, "tile", path + ".tile", true, 0, MaxTiles - 1, 0);
                            steps.Add(new TutorialStep(tile, default));
                        }
                        else if (boosterNode != null)
                        {
                            if (boosterNode.Kind == JsonKind.String && TryParseBooster(boosterNode.StringValue, out BoosterId b))
                                steps.Add(new TutorialStep(-1, b));
                            else
                                ctx.Add(LevelIssueCode.UnknownTutorialStep, path + ".booster", "незнакомый бустер в шаге обучения");
                        }
                        else
                        {
                            // §10.3, п. 3: принудительный шаг незнакомого типа пропустить нельзя.
                            ctx.Add(LevelIssueCode.UnknownTutorialStep, path, "шаг без tile и booster");
                        }
                    }
                }
            }
            return new TutorialDefinition(topic, steps.ToArray());
        }

        private static bool TryParseBooster(string text, out BoosterId booster)
        {
            switch (text)
            {
                case "undo": booster = BoosterId.Undo; return true;
                case "shuffle": booster = BoosterId.Shuffle; return true;
                case "hint": booster = BoosterId.Hint; return true;
                case "extraSlot": booster = BoosterId.ExtraSlot; return true;
                default: booster = default; return false;
            }
        }

        private static GoalDefinition ParseGoal(Context ctx, JsonNode node)
        {
            if (node == null) return GoalDefinition.ClearBoard;
            if (node.Kind != JsonKind.Object)
            {
                ctx.Add(LevelIssueCode.WrongType, "goal", "goal должен быть объектом");
                return null;
            }
            JsonNode typeNode = node.Get("type");
            if (typeNode == null || typeNode.Kind != JsonKind.String)
            {
                ctx.Add(LevelIssueCode.MissingField, "goal.type", "нет goal.type");
                return null;
            }
            // Механика: новый тип цели — новая ветка здесь и в GameState.IsGoalMet.
            switch (typeNode.StringValue)
            {
                case "clearBoard":
                    if (!CheckOnlyKnownFields(ctx, node, "goal", LevelIssueCode.UnknownGoalField, "type")) return null;
                    return GoalDefinition.ClearBoard;
                case "order":
                    if (!CheckOnlyKnownFields(ctx, node, "goal", LevelIssueCode.UnknownGoalField, "type", "items")) return null;
                    JsonNode items = node.Get("items");
                    if (items == null || items.Kind != JsonKind.Array || items.Count < 1 || items.Count > 4)
                    {
                        ctx.Add(LevelIssueCode.WrongType, "goal.items", "items — массив из 1..4 пунктов");
                        return null;
                    }
                    var list = new List<OrderItem>();
                    for (int i = 0; i < items.Items.Count; i++)
                    {
                        string path = $"goal.items[{i}]";
                        JsonNode it = items.Items[i];
                        if (it.Kind != JsonKind.Object)
                        {
                            ctx.Add(LevelIssueCode.WrongType, path, "пункт заказа должен быть объектом");
                            continue;
                        }
                        // Незнакомое поле в пункте заказа меняет правила цели (§10.3, п. 3).
                        CheckOnlyKnownFields(ctx, it, path, LevelIssueCode.UnknownGoalField, "kind", "triples");
                        int kind = ctx.Int(it, "kind", path + ".kind", true, 0, MaxKinds - 1, 0);
                        int triples = ctx.Int(it, "triples", path + ".triples", true, 1, 20, 1);
                        list.Add(new OrderItem(kind, triples));
                    }
                    return new GoalDefinition(GoalType.Order, list.ToArray());
                default:
                    ctx.Add(LevelIssueCode.UnknownGoal, "goal.type", $"тип цели {typeNode.StringValue} не известен клиенту");
                    return null;
            }
        }

        private static KindsDefinition ParseKinds(Context ctx, JsonNode node)
        {
            if (node == null)
            {
                ctx.Add(LevelIssueCode.MissingField, "kinds", "нет kinds");
                return null;
            }
            if (node.Kind != JsonKind.Object)
            {
                ctx.Add(LevelIssueCode.WrongType, "kinds", "kinds должен быть объектом");
                return null;
            }
            int count = ctx.Int(node, "count", "kinds.count", true, 1, MaxKinds, 1);
            uint seed = 0;
            JsonNode seedNode = node.Get("seed");
            if (seedNode == null) ctx.Add(LevelIssueCode.MissingField, "kinds.seed", "нет kinds.seed");
            else if (!seedNode.IsInteger) ctx.Add(LevelIssueCode.WrongType, "kinds.seed", "seed должен быть целым");
            else if (seedNode.NumberValue < 0 || seedNode.NumberValue > uint.MaxValue)
                ctx.Add(LevelIssueCode.OutOfRange, "kinds.seed", "seed вне 0..4294967295");
            else seed = (uint)seedNode.NumberValue;

            var pins = new List<KindPin>();
            JsonNode pinsNode = node.Get("pins");
            if (pinsNode != null)
            {
                if (pinsNode.Kind != JsonKind.Array || pinsNode.Count < 1 || pinsNode.Count > MaxKinds)
                {
                    ctx.Add(LevelIssueCode.WrongType, "kinds.pins", "pins — массив из 1..15 элементов");
                }
                else
                {
                    for (int i = 0; i < pinsNode.Items.Count; i++)
                    {
                        string path = $"kinds.pins[{i}]";
                        JsonNode p = pinsNode.Items[i];
                        if (p.Kind != JsonKind.Object)
                        {
                            ctx.Add(LevelIssueCode.WrongType, path, "pin должен быть объектом");
                            continue;
                        }
                        int kind = ctx.Int(p, "kind", path + ".kind", true, 0, MaxKinds - 1, 0);
                        string icon = ctx.String(p, "icon", path + ".icon", true, null);
                        if (icon != null && !IconPattern.IsMatch(icon))
                            ctx.Add(LevelIssueCode.BadPattern, path + ".icon", "icon не соответствует ^[a-z][a-z0-9_]{0,47}$");
                        pins.Add(new KindPin(kind, icon));
                    }
                }
            }
            return new KindsDefinition(count, seed, pins.ToArray());
        }

        private static List<TileDefinition> ParseTiles(Context ctx, JsonNode node)
        {
            if (node == null)
            {
                ctx.Add(LevelIssueCode.MissingField, "tiles", "нет tiles");
                return null;
            }
            if (node.Kind != JsonKind.Array)
            {
                ctx.Add(LevelIssueCode.WrongType, "tiles", "tiles должен быть массивом");
                return null;
            }
            if (node.Count < MinTiles || node.Count > MaxTiles)
                ctx.Add(LevelIssueCode.OutOfRange, "tiles", $"плиток {node.Count}, допустимо {MinTiles}..{MaxTiles}");

            var tiles = new List<TileDefinition>(node.Count);
            for (int i = 0; i < node.Items.Count; i++)
            {
                string path = $"tiles[{i}]";
                JsonNode t = node.Items[i];
                if (t.Kind != JsonKind.Object)
                {
                    ctx.Add(LevelIssueCode.WrongType, path, "плитка должна быть объектом");
                    continue;
                }
                int x = ctx.Int(t, "x", path + ".x", true, 0, MaxCoordinate, 0);
                int y = ctx.Int(t, "y", path + ".y", true, 0, MaxCoordinate, 0);
                int z = ctx.Int(t, "z", path + ".z", true, 0, MaxLayer, 0);
                int kind = ctx.Int(t, "kind", path + ".kind", true, 0, MaxKinds - 1, 0);
                TileMods mods = ParseMods(ctx, t.Get("mods"), path + ".mods");
                tiles.Add(new TileDefinition(x, y, z, kind, mods));
            }
            return tiles;
        }

        /// <summary>
        /// Модификаторы плитки (§7). Механика: новый модификатор — новая ветка здесь,
        /// поле в <see cref="TileMods"/> и правило в GameState.
        /// </summary>
        private static TileMods ParseMods(Context ctx, JsonNode node, string path)
        {
            if (node == null) return TileMods.None;
            if (node.Kind != JsonKind.Object)
            {
                ctx.Add(LevelIssueCode.WrongType, path, "mods должен быть объектом");
                return TileMods.None;
            }
            if (node.Count == 0)
            {
                ctx.Add(LevelIssueCode.EmptyMods, path, "пустой mods запрещён: нет модификаторов — нет поля");
                return TileMods.None;
            }

            bool ice = false, hidden = false;
            int lockKey = -1;
            for (int i = 0; i < node.Members.Count; i++)
            {
                string key = node.Members[i].Key;
                JsonNode value = node.Members[i].Value;
                string modPath = path + "." + key;
                if (value.Kind != JsonKind.Object)
                {
                    ctx.Add(LevelIssueCode.WrongType, modPath, "параметры модификатора — объект");
                    continue;
                }
                switch (key)
                {
                    case Mechanics.IceId:
                        CheckOnlyKnownFields(ctx, value, modPath, LevelIssueCode.UnknownModifierParameter);
                        ice = true;
                        break;
                    case Mechanics.HiddenId:
                        CheckOnlyKnownFields(ctx, value, modPath, LevelIssueCode.UnknownModifierParameter);
                        hidden = true;
                        break;
                    case Mechanics.LockId:
                        CheckOnlyKnownFields(ctx, value, modPath, LevelIssueCode.UnknownModifierParameter, "keyKind");
                        lockKey = ctx.Int(value, "keyKind", modPath + ".keyKind", true, 0, MaxKinds - 1, 0);
                        break;
                    default:
                        ctx.Add(LevelIssueCode.UnknownModifier, modPath, $"модификатор {key} не известен клиенту");
                        break;
                }
            }
            return new TileMods(ice, hidden, lockKey);
        }

        private static IllustrationDefinition ParseIllustration(Context ctx, JsonNode node)
        {
            if (node == null) return null;
            if (node.Kind != JsonKind.Object)
            {
                ctx.Add(LevelIssueCode.WrongType, "illustration", "illustration должен быть объектом");
                return null;
            }
            int variant = ctx.Int(node, "variant", "illustration.variant", false, 0, 15, 0);
            JsonNode maskNode = node.Get("mask");
            IllustrationMask mask = maskNode != null && maskNode.Kind == JsonKind.String && maskNode.StringValue == "bounds"
                ? IllustrationMask.Bounds
                : IllustrationMask.Footprint; // §10.3, п. 4: незнакомая маска — footprint
            return new IllustrationDefinition(variant, mask);
        }

        private static bool ParseCombo(Context ctx, JsonNode node)
        {
            if (node == null) return true;
            if (node.Kind != JsonKind.Object)
            {
                ctx.Add(LevelIssueCode.WrongType, "combo", "combo должен быть объектом");
                return true;
            }
            return ctx.Bool(node, "enabled", "combo.enabled", true);
        }

        /// <summary>requires равен множеству реально использованных механик (§10.2, §12.1).</summary>
        private static void CheckRequiresMatchesUsage(Context ctx, Mechanic requires, GoalDefinition goal, List<TileDefinition> tiles)
        {
            Mechanic used = Mechanic.None;
            for (int i = 0; i < tiles.Count; i++)
            {
                TileMods m = tiles[i].Mods;
                if (m.Ice) used |= Mechanic.Ice;
                if (m.Hidden) used |= Mechanic.Hidden;
                if (m.HasLock) used |= Mechanic.Lock;
            }
            if (goal.Type == GoalType.Order) used |= Mechanic.Order;
            if (used != requires)
                ctx.Add(LevelIssueCode.RequiresMismatch, "requires",
                    $"requires ({requires}) не равен использованным механикам ({used})");
        }

        private static bool CheckOnlyKnownFields(Context ctx, JsonNode obj, string path, LevelIssueCode code, params string[] known)
        {
            bool ok = true;
            for (int i = 0; i < obj.Members.Count; i++)
            {
                string key = obj.Members[i].Key;
                if (System.Array.IndexOf(known, key) >= 0) continue;
                ctx.Add(code, path + "." + key, $"незнакомое поле {key}");
                ok = false;
            }
            return ok;
        }

        private sealed class Context
        {
            private readonly List<LevelIssue> _issues;

            public Context(List<LevelIssue> issues) => _issues = issues;

            public void Add(LevelIssueCode code, string path, string message) => _issues.Add(new LevelIssue(code, path, message));

            public int Int(JsonNode obj, string key, string path, bool required, int min, int max, int fallback)
            {
                JsonNode n = obj.Get(key);
                if (n == null)
                {
                    if (required) Add(LevelIssueCode.MissingField, path, $"нет поля {key}");
                    return fallback;
                }
                if (!n.IsInteger)
                {
                    Add(LevelIssueCode.WrongType, path, $"{key} должен быть целым");
                    return fallback;
                }
                if (n.NumberValue < min || n.NumberValue > max)
                {
                    Add(LevelIssueCode.OutOfRange, path, $"{key} = {n.NumberValue} вне {min}..{max}");
                    return fallback;
                }
                return (int)n.NumberValue;
            }

            public string String(JsonNode obj, string key, string path, bool required, string fallback)
            {
                JsonNode n = obj.Get(key);
                if (n == null)
                {
                    if (required) Add(LevelIssueCode.MissingField, path, $"нет поля {key}");
                    return fallback;
                }
                if (n.Kind != JsonKind.String)
                {
                    Add(LevelIssueCode.WrongType, path, $"{key} должен быть строкой");
                    return fallback;
                }
                return n.StringValue;
            }

            public bool Bool(JsonNode obj, string key, string path, bool fallback)
            {
                JsonNode n = obj.Get(key);
                if (n == null) return fallback;
                if (n.Kind != JsonKind.Bool)
                {
                    Add(LevelIssueCode.WrongType, path, $"{key} должен быть true или false");
                    return fallback;
                }
                return n.BoolValue;
            }
        }
    }
}
