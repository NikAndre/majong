namespace TileMatch.Core.Levels
{
    /// <summary>Код проблемы уровня. Unsupported-коды делают уровень «не поддерживается» (§10.3), остальные — «неверный».</summary>
    public enum LevelIssueCode
    {
        // Разбор и формат (§1, §12.1)
        MalformedJson,
        MissingField,
        WrongType,
        OutOfRange,
        BadPattern,
        DuplicateValue,
        EmptyMods,
        HardWithCannotLoseOrTutorial,
        PinsWithoutPack,
        RequiresMismatch,

        // Не поддерживается клиентом (§10.3)
        UnsupportedSchemaVersion,
        UnknownMechanic,
        UnknownModifier,
        UnknownModifierParameter,
        UnknownGoal,
        UnknownGoalField,
        UnknownTutorialStep,

        // Структурные правила (§12.2, пп. 1–4, 10–14)
        SameLayerOverlap,
        NotNormalized,
        NotCanonicalOrder,
        KindOutOfRange,
        KindUnused,
        KindNotMultipleOfThree,
        HiddenOpenAtStart,
        LockCombinedWithModifier,
        LockKeyKindOutOfRange,
        LockKeysUnreachable,
        OrderKindOutOfRange,
        OrderKindDuplicate,
        OrderNotEnoughTiles,
        PinKindOutOfRange,
        PinKindDuplicate,
        PinIconDuplicate,
        TutorialTileOutOfRange,
        TutorialTopicNotRequired,
        TutorialShuffleNotLast,
        TutorialBoosterWithoutLemma,
        TutorialStepNotAccessible,
        TutorialStepLeadsToOverflowOrLost,
        TutorialStepAfterWin
    }

    /// <summary>Проблема в уровне: код, путь в JSON и текст для человека.</summary>
    public sealed class LevelIssue
    {
        public LevelIssueCode Code { get; }
        /// <summary>Путь в JSON вида tiles[3].mods.lock.keyKind; пусто — уровень целиком.</summary>
        public string Path { get; }
        public string Message { get; }

        public LevelIssue(LevelIssueCode code, string path, string message)
        {
            Code = code;
            Path = path ?? string.Empty;
            Message = message;
        }

        public bool IsUnsupported => IsUnsupportedCode(Code);

        public static bool IsUnsupportedCode(LevelIssueCode code)
        {
            switch (code)
            {
                case LevelIssueCode.UnsupportedSchemaVersion:
                case LevelIssueCode.UnknownMechanic:
                case LevelIssueCode.UnknownModifier:
                case LevelIssueCode.UnknownModifierParameter:
                case LevelIssueCode.UnknownGoal:
                case LevelIssueCode.UnknownGoalField:
                case LevelIssueCode.UnknownTutorialStep:
                    return true;
                default:
                    return false;
            }
        }

        public override string ToString() => string.IsNullOrEmpty(Path) ? $"{Code}: {Message}" : $"{Code} [{Path}]: {Message}";
    }
}
