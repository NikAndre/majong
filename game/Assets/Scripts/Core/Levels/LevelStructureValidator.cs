using System.Collections.Generic;
using TileMatch.Core.Rules;

namespace TileMatch.Core.Levels
{
    /// <summary>
    /// Структурные правила §12.2, пп. 1–4 и 10–14 — те, что Core выполняет и на устройстве (§11).
    /// Валидатор редактора (level-designer) вызывает этот же код и добавляет свои пункты (5–9, 15–22).
    ///
    /// Ограничения этого захода:
    /// - п. 13: наличие иконок в pack.json и группы оттенков не проверяются (нужен манифест пака);
    /// - п. 14: шаг shuffle случаен, поэтому после него прогон не продолжается (он и так обязан быть последним).
    /// </summary>
    public static class LevelStructureValidator
    {
        /// <summary>Проверить уровень, проблемы добавить в issues. Возвращает true, если проблем не нашлось.</summary>
        public static bool Validate(LevelDefinition level, List<LevelIssue> issues)
        {
            int before = issues.Count;
            IReadOnlyList<TileDefinition> tiles = level.Tiles;
            int n = tiles.Count;
            int kindCount = level.Kinds.Count;

            CheckSameLayerOverlap(tiles, issues);                       // п. 1
            CheckNormalized(tiles, issues);                             // п. 2
            CheckCanonicalOrder(tiles, issues);                         // п. 3
            bool kindsOk = CheckKinds(tiles, kindCount, issues);        // п. 4
            if (!kindsOk) return false; // дальше индексы видов используются как индексы массивов

            var board = new Board(level);
            CheckHidden(board, issues);                                 // п. 10
            CheckLocks(board, issues);                                  // п. 11
            CheckOrder(level, board, issues);                           // п. 12
            CheckPins(level, issues);                                   // п. 13 (без pack.json)

            bool structureOk = issues.Count == before;
            CheckTutorial(level, board, structureOk, issues);           // п. 14
            return issues.Count == before;
        }

        private static void CheckSameLayerOverlap(IReadOnlyList<TileDefinition> tiles, List<LevelIssue> issues)
        {
            for (int a = 0; a < tiles.Count; a++)
            {
                for (int b = a + 1; b < tiles.Count; b++)
                {
                    TileDefinition ta = tiles[a], tb = tiles[b];
                    if (ta.Z != tb.Z) continue;
                    int dx = ta.X - tb.X, dy = ta.Y - tb.Y;
                    if (dx > -2 && dx < 2 && dy > -2 && dy < 2)
                        issues.Add(new LevelIssue(LevelIssueCode.SameLayerOverlap, $"tiles[{b}]",
                            $"плитки {a} и {b} пересекаются в слое {ta.Z}"));
                }
            }
        }

        private static void CheckNormalized(IReadOnlyList<TileDefinition> tiles, List<LevelIssue> issues)
        {
            if (tiles.Count == 0) return;
            int minX = int.MaxValue, minY = int.MaxValue, minZ = int.MaxValue;
            for (int i = 0; i < tiles.Count; i++)
            {
                if (tiles[i].X < minX) minX = tiles[i].X;
                if (tiles[i].Y < minY) minY = tiles[i].Y;
                if (tiles[i].Z < minZ) minZ = tiles[i].Z;
            }
            if (minX != 0 || minY != 0 || minZ != 0)
                issues.Add(new LevelIssue(LevelIssueCode.NotNormalized, "tiles",
                    $"минимальные x, y, z = {minX}, {minY}, {minZ}, должны быть 0"));
        }

        private static void CheckCanonicalOrder(IReadOnlyList<TileDefinition> tiles, List<LevelIssue> issues)
        {
            for (int i = 1; i < tiles.Count; i++)
            {
                TileDefinition p = tiles[i - 1], c = tiles[i];
                int cmp = p.Z != c.Z ? p.Z.CompareTo(c.Z) : p.Y != c.Y ? p.Y.CompareTo(c.Y) : p.X.CompareTo(c.X);
                if (cmp >= 0)
                {
                    issues.Add(new LevelIssue(LevelIssueCode.NotCanonicalOrder, $"tiles[{i}]",
                        "плитки не в каноническом порядке (z, затем y, затем x)"));
                    return;
                }
            }
        }

        private static bool CheckKinds(IReadOnlyList<TileDefinition> tiles, int kindCount, List<LevelIssue> issues)
        {
            bool ok = true;
            var perKind = new int[Board.MaxKinds];
            for (int i = 0; i < tiles.Count; i++)
            {
                int k = tiles[i].Kind;
                if (k >= kindCount)
                {
                    issues.Add(new LevelIssue(LevelIssueCode.KindOutOfRange, $"tiles[{i}].kind",
                        $"вид {k} ≥ kinds.count {kindCount}"));
                    ok = false;
                    continue;
                }
                perKind[k]++;
            }
            for (int k = 0; k < kindCount; k++)
            {
                if (perKind[k] == 0)
                    issues.Add(new LevelIssue(LevelIssueCode.KindUnused, "kinds.count", $"вид {k} не используется"));
                else if (perKind[k] % 3 != 0)
                    issues.Add(new LevelIssue(LevelIssueCode.KindNotMultipleOfThree, "tiles",
                        $"плиток вида {k}: {perKind[k]}, не кратно 3"));
            }
            for (int i = 0; i < tiles.Count; i++)
            {
                int key = tiles[i].Mods.LockKeyKind;
                if (key >= kindCount)
                {
                    issues.Add(new LevelIssue(LevelIssueCode.LockKeyKindOutOfRange, $"tiles[{i}].mods.lock.keyKind",
                        $"keyKind {key} ≥ kinds.count {kindCount}"));
                    ok = false;
                }
            }
            return ok;
        }

        private static void CheckHidden(Board board, List<LevelIssue> issues)
        {
            for (int t = 0; t < board.TileCount; t++)
            {
                if (board.IsHidden(t) && board.GetInitialCoverCount(t) == 0)
                    issues.Add(new LevelIssue(LevelIssueCode.HiddenOpenAtStart, $"tiles[{t}].mods.hidden",
                        "плитка «?» открыта на старте"));
            }
        }

        /// <summary>
        /// п. 11. «Хотя бы 3 плитки вида keyKind берутся без открытия этого замка» считается неподвижной точкой:
        /// плитка достижима, если она не заперта ключом K (а запертая другим ключом — если тот ключ уже открыт)
        /// и все её перекрывающие достижимы; ключ K' ≠ K открыт, если достижимы ≥ 3 плиток вида K'.
        /// Это же ловит циклы в графе зависимостей замков. Лоток и порядок ходов не учитываются — это делает солвер.
        /// </summary>
        private static void CheckLocks(Board board, List<LevelIssue> issues)
        {
            if (!board.HasLocks) return;
            int n = board.TileCount;
            for (int t = 0; t < n; t++)
            {
                if (board.GetLockKeyKind(t) >= 0 && (board.HasIce(t) || board.IsHidden(t)))
                    issues.Add(new LevelIssue(LevelIssueCode.LockCombinedWithModifier, $"tiles[{t}].mods",
                        "замок не сочетается с ice и hidden (§7.5)"));
            }

            // Порядок обработки: от верхних слоёв к нижним, чтобы перекрывающие были посчитаны раньше.
            var order = new int[n];
            for (int i = 0; i < n; i++) order[i] = i;
            System.Array.Sort(order, (a, b) => board.GetZ(b).CompareTo(board.GetZ(a)));

            var checkedKeys = new bool[Board.MaxKinds];
            var reachable = new bool[n];
            var opened = new bool[Board.MaxKinds];
            var reachableOfKind = new int[Board.MaxKinds];
            for (int t0 = 0; t0 < n; t0++)
            {
                int key = board.GetLockKeyKind(t0);
                if (key < 0 || checkedKeys[key]) continue;
                checkedKeys[key] = true;

                System.Array.Clear(opened, 0, opened.Length);
                bool changed = true;
                while (changed)
                {
                    changed = false;
                    System.Array.Clear(reachableOfKind, 0, reachableOfKind.Length);
                    for (int oi = 0; oi < n; oi++)
                    {
                        int t = order[oi];
                        int lk = board.GetLockKeyKind(t);
                        bool ok = lk < 0 || (lk != key && opened[lk]);
                        if (ok)
                        {
                            System.ReadOnlySpan<int> coverers = board.GetCoverers(t);
                            for (int i = 0; i < coverers.Length && ok; i++) ok = reachable[coverers[i]];
                        }
                        reachable[t] = ok;
                        if (ok) reachableOfKind[board.GetKind(t)]++;
                    }
                    for (int k = 0; k < Board.MaxKinds; k++)
                    {
                        if (k == key || opened[k] || reachableOfKind[k] < 3) continue;
                        opened[k] = true;
                        changed = true;
                    }
                }
                if (reachableOfKind[key] < 3)
                    issues.Add(new LevelIssue(LevelIssueCode.LockKeysUnreachable, "tiles",
                        $"без открытия замка с ключом {key} можно взять только {reachableOfKind[key]} плиток вида {key} " +
                        "(нужно 3; возможен цикл замков)"));
            }
        }

        private static void CheckOrder(LevelDefinition level, Board board, List<LevelIssue> issues)
        {
            if (level.Goal.Type != GoalType.Order) return;
            var seen = new bool[Board.MaxKinds];
            for (int i = 0; i < level.Goal.Items.Count; i++)
            {
                OrderItem item = level.Goal.Items[i];
                string path = $"goal.items[{i}]";
                if (item.Kind >= level.Kinds.Count)
                {
                    issues.Add(new LevelIssue(LevelIssueCode.OrderKindOutOfRange, path + ".kind",
                        $"вид {item.Kind} ≥ kinds.count"));
                    continue;
                }
                if (seen[item.Kind])
                    issues.Add(new LevelIssue(LevelIssueCode.OrderKindDuplicate, path + ".kind",
                        $"вид {item.Kind} уже есть в заказе"));
                seen[item.Kind] = true;
                if (board.GetTileCountOfKind(item.Kind) < 3 * item.Triples)
                    issues.Add(new LevelIssue(LevelIssueCode.OrderNotEnoughTiles, path + ".triples",
                        $"плиток вида {item.Kind}: {board.GetTileCountOfKind(item.Kind)}, нужно ≥ {3 * item.Triples}"));
            }
        }

        private static void CheckPins(LevelDefinition level, List<LevelIssue> issues)
        {
            IReadOnlyList<KindPin> pins = level.Kinds.Pins;
            var seenKinds = new bool[Board.MaxKinds];
            var seenIcons = new HashSet<string>();
            for (int i = 0; i < pins.Count; i++)
            {
                string path = $"kinds.pins[{i}]";
                if (pins[i].Kind >= level.Kinds.Count)
                    issues.Add(new LevelIssue(LevelIssueCode.PinKindOutOfRange, path + ".kind", $"вид {pins[i].Kind} ≥ kinds.count"));
                else if (seenKinds[pins[i].Kind])
                    issues.Add(new LevelIssue(LevelIssueCode.PinKindDuplicate, path + ".kind", $"вид {pins[i].Kind} закреплён дважды"));
                else seenKinds[pins[i].Kind] = true;
                if (pins[i].Icon != null && !seenIcons.Add(pins[i].Icon))
                    issues.Add(new LevelIssue(LevelIssueCode.PinIconDuplicate, path + ".icon", $"иконка {pins[i].Icon} закреплена дважды"));
            }
        }

        private static void CheckTutorial(LevelDefinition level, Board board, bool structureOk, List<LevelIssue> issues)
        {
            TutorialDefinition tutorial = level.Tutorial;
            if (tutorial == null) return;
            IReadOnlyList<TutorialStep> steps = tutorial.Steps;

            bool indicesOk = true;
            for (int i = 0; i < steps.Count; i++)
            {
                string path = $"tutorial.steps[{i}]";
                TutorialStep s = steps[i];
                if (s.IsTile && s.Tile >= board.TileCount)
                {
                    issues.Add(new LevelIssue(LevelIssueCode.TutorialTileOutOfRange, path + ".tile",
                        $"плитки {s.Tile} нет (всего {board.TileCount})"));
                    indicesOk = false;
                }
                if (!s.IsTile && s.Booster == BoosterId.Shuffle && i != steps.Count - 1)
                    issues.Add(new LevelIssue(LevelIssueCode.TutorialShuffleNotLast, path, "шаг shuffle — только последний"));
                if (!s.IsTile && (s.Booster == BoosterId.Hint || s.Booster == BoosterId.Shuffle)
                    && level.CannotLose && !level.SatisfiesCannotLoseLemma)
                    issues.Add(new LevelIssue(LevelIssueCode.TutorialBoosterWithoutLemma, path,
                        "на уровне cannotLose без леммы §2.2 шаги hint и shuffle запрещены"));
            }

            if (tutorial.Topic != null && Mechanics.IsRegistryId(tutorial.Topic))
            {
                bool declared = Mechanics.TryParse(tutorial.Topic, out Mechanic m) && (level.Requires & m) != 0;
                if (!declared)
                    issues.Add(new LevelIssue(LevelIssueCode.TutorialTopicNotRequired, "tutorial.topic",
                        $"тема {tutorial.Topic} — механика, её нет в requires"));
            }

            if (!structureOk || !indicesOk) return;

            // Прогон шагов от старта по правилам Core.
            var state = new GameState(board);
            for (int i = 0; i < steps.Count; i++)
            {
                string path = $"tutorial.steps[{i}]";
                if (state.Status == GameStatus.Won)
                {
                    issues.Add(new LevelIssue(LevelIssueCode.TutorialStepAfterWin, path, "шаг после победы"));
                    return;
                }
                TutorialStep s = steps[i];
                if (!s.IsTile)
                {
                    // Кнопка бустера шага должна быть доступна; после действия — проверка §7, п. 7 (в Core).
                    bool available;
                    switch (s.Booster)
                    {
                        case BoosterId.Undo: available = state.Undo(); break;
                        case BoosterId.Hint: available = state.UseHint(); break;
                        case BoosterId.ExtraSlot: available = state.UseExtraSlot(); break;
                        default: available = state.CanShuffle; break;
                    }
                    if (!available)
                    {
                        issues.Add(new LevelIssue(LevelIssueCode.TutorialStepNotAccessible, path,
                            $"кнопка {s.Booster} недоступна в момент шага"));
                        return;
                    }
                    if (s.Booster == BoosterId.Shuffle) return; // случайно: шаги после него не проверить (и их нет)
                }
                else
                {
                    if (!state.IsAccessible(s.Tile) && !state.IsInBuffer(s.Tile))
                    {
                        issues.Add(new LevelIssue(LevelIssueCode.TutorialStepNotAccessible, path,
                            $"плитка {s.Tile} недоступна в момент шага"));
                        return;
                    }
                    state.Tap(s.Tile);
                }
                if (state.Status == GameStatus.Overflow || state.Status == GameStatus.Lost)
                {
                    issues.Add(new LevelIssue(LevelIssueCode.TutorialStepLeadsToOverflowOrLost, path,
                        $"после шага партия в {state.Status}"));
                    return;
                }
            }
        }
    }
}
