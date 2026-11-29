namespace TileMatch.Core.Packs
{
    /// <summary>Код проблемы пака (pack-manifest.md §6). Ошибка или предупреждение — в <see cref="PackIssue.IsError"/>.</summary>
    public enum PackIssueCode
    {
        // Манифест (§6.1, пп. 1–5, 9)
        MalformedJson,
        UnsupportedSchemaVersion,
        MissingField,
        WrongType,
        OutOfRange,
        BadPattern,
        UnknownField,
        FolderNameMismatch,
        IconCount,
        DuplicateIconId,
        DuplicateIconFile,
        HueCapacity,
        BadPath,
        BadColor,
        UnknownParticlePreset,

        // Файлы (§6.1, пп. 6–8)
        MissingFile,
        BadImage,
        IconBackgroundNotTransparent,
        IconTooEmpty,
        MissingBackground,

        // Предупреждения (§6.2)
        IconTouchesEdge,
        IconOffCenter,
        IconFill,
        LargeHueGroup,
        LowContrast,
        UnreferencedFile,
        RevisionNotIncreased
    }

    public sealed class PackIssue
    {
        public PackIssueCode Code { get; }
        public bool IsError { get; }
        /// <summary>Путь в манифесте (icons[3].hue) или файл пака; пусто — пак целиком.</summary>
        public string Path { get; }
        public string Message { get; }

        public PackIssue(PackIssueCode code, bool isError, string path, string message)
        {
            Code = code;
            IsError = isError;
            Path = path ?? string.Empty;
            Message = message;
        }

        public override string ToString() =>
            $"{(IsError ? "ОШИБКА" : "предупреждение")} {Code}{(string.IsNullOrEmpty(Path) ? "" : " [" + Path + "]")}: {Message}";
    }
}
