using System.Collections.Generic;
using TileMatch.Core.Levels;

namespace TileMatch.LevelTools.Validation
{
    /// <summary>Опубликованная версия уровня из прошлой levels.csv (для §12.2, п. 22).</summary>
    public readonly struct PublishedLevel
    {
        public readonly int Revision;
        public readonly string Hash;

        public PublishedLevel(int revision, string hash)
        {
            Revision = revision;
            Hash = hash;
        }
    }

    public sealed class SetIssue
    {
        public string Rule { get; }
        public bool IsError { get; }
        /// <summary>id уровня или последовательность, к которой относится проблема.</summary>
        public string Subject { get; }
        public string Message { get; }

        public SetIssue(string rule, bool isError, string subject, string message)
        {
            Rule = rule;
            IsError = isError;
            Subject = subject;
            Message = message;
        }

        public override string ToString() => $"{(IsError ? "ERROR" : "WARN")} п. {Rule} [{Subject}]: {Message}";
    }

    /// <summary>
    /// Проверки набора уровней §12.2, пп. 18–22, плюс P2-1 из отчёта QA (первый hard после блока cannotLose
    /// и хвост последовательности). Пила (п. 20, P2-1) — предупреждения; в режиме релиза — ошибки.
    /// </summary>
    public static class LevelSetValidator
    {
        public const int SawMin = 5;
        public const int SawMax = 7;
        public const int MechanicSpacing = 15;
        private static readonly string[] Mechanics = { "ice", "hidden", "lock", "order", "combo" };

        public static List<SetIssue> Validate(IReadOnlyList<LevelReport> levels,
            IReadOnlyDictionary<string, PublishedLevel> published, bool releaseMode)
        {
            var issues = new List<SetIssue>();
            CheckIds(levels, issues);
            CheckRevisions(levels, published, issues);

            var bySequence = new SortedDictionary<string, List<LevelReport>>(System.StringComparer.Ordinal);
            for (int i = 0; i < levels.Count; i++)
            {
                LevelReport r = levels[i];
                string seq = r.Sequence ?? "Main";
                if (!bySequence.TryGetValue(seq, out List<LevelReport> list)) bySequence[seq] = list = new List<LevelReport>();
                list.Add(r);
            }
            foreach (KeyValuePair<string, List<LevelReport>> pair in bySequence)
            {
                List<LevelReport> seq = pair.Value;
                seq.Sort((a, b) => a.Number.CompareTo(b.Number));
                CheckNumbering(pair.Key, seq, issues);
                CheckFirstLevels(pair.Key, seq, issues);
                CheckRampUpKinds(pair.Key, seq, issues);
                CheckSaw(pair.Key, seq, issues, releaseMode);
                CheckMechanicIntroduction(pair.Key, seq, issues);
            }
            return issues;
        }

        // п. 18: id уникален, (последовательность, number) уникальна.
        private static void CheckIds(IReadOnlyList<LevelReport> levels, List<SetIssue> issues)
        {
            var ids = new Dictionary<string, string>();
            var numbers = new Dictionary<string, string>();
            for (int i = 0; i < levels.Count; i++)
            {
                LevelReport r = levels[i];
                if (string.IsNullOrEmpty(r.Id)) continue;
                if (ids.TryGetValue(r.Id, out string other))
                    issues.Add(new SetIssue("18", true, r.Id, $"id повторяется: {other} и {r.Path}"));
                else ids[r.Id] = r.Path;
                string key = (r.Sequence ?? "Main") + "#" + r.Number;
                if (numbers.TryGetValue(key, out string otherId))
                    issues.Add(new SetIssue("18", true, r.Id, $"номер {r.Number} в последовательности {r.Sequence} уже у {otherId}"));
                else numbers[key] = r.Id;
            }
        }

        // п. 18: номера 1..N без пропусков.
        private static void CheckNumbering(string sequence, List<LevelReport> seq, List<SetIssue> issues)
        {
            int expected = 1;
            for (int i = 0; i < seq.Count; i++)
            {
                if (i > 0 && seq[i].Number == seq[i - 1].Number) continue;
                if (seq[i].Number != expected)
                {
                    issues.Add(new SetIssue("18", true, sequence, $"пропуск в номерах: ожидался {expected}, найден {seq[i].Number}"));
                    expected = seq[i].Number;
                }
                expected++;
            }
        }


        public const int RampUpLevels = 3;

        // п. 5, часть набора (решение владельца 29.11): 5–7 видов — только у RampUpLevels уровней сразу после
        // обучающих уровней в начале последовательности.
        private static void CheckRampUpKinds(string sequence, List<LevelReport> seq, List<SetIssue> issues)
        {
            int tutorialEnd = 0;
            for (int i = 0; i < seq.Count; i++)
            {
                LevelReport r = seq[i];
                if (r.Level == null || r.Level.Tutorial == null || r.Number != tutorialEnd + 1) break;
                tutorialEnd = r.Number;
            }
            for (int i = 0; i < seq.Count; i++)
            {
                LevelReport r = seq[i];
                if (r.Level == null || r.Level.Tutorial != null || r.Level.CannotLose) continue;
                int kinds = r.Level.Kinds.Count;
                if (kinds >= 8) continue;
                bool rampUp = r.Number > tutorialEnd && r.Number <= tutorialEnd + RampUpLevels;
                if (!rampUp)
                    issues.Add(new SetIssue("5", true, r.Id,
                        $"{kinds} видов у уровня {r.Number}: 5–7 можно только уровням разгона {tutorialEnd + 1}–{tutorialEnd + RampUpLevels}"));
            }
        }
        // п. 19 (решение владельца 28.11, было «первые 10»): обучающие уровни в начале последовательности
        // (подряд с номера 1) — cannotLose; у уровня без tutorial cannotLose — ошибка.
        private static void CheckFirstLevels(string sequence, List<LevelReport> seq, List<SetIssue> issues)
        {
            bool inLeadingTutorials = true;
            int expected = 1;
            for (int i = 0; i < seq.Count; i++)
            {
                LevelReport r = seq[i];
                if (r.Level == null) continue;
                bool tutorial = r.Level.Tutorial != null;
                if (inLeadingTutorials && (!tutorial || r.Number != expected)) inLeadingTutorials = false;
                if (inLeadingTutorials)
                {
                    expected++;
                    if (!r.Level.CannotLose)
                        issues.Add(new SetIssue("19", true, r.Id, $"обучающий уровень {r.Number} в начале последовательности без cannotLose"));
                }
                if (!tutorial && r.Level.CannotLose)
                    issues.Add(new SetIssue("19", true, r.Id, $"cannotLose у уровня {r.Number} без tutorial: вне обучения проиграть должно быть можно"));
            }
        }

        // п. 20 и P2-1.
        private static void CheckSaw(string sequence, List<LevelReport> seq, List<SetIssue> issues, bool releaseMode)
        {
            int blockEnd = 0;
            for (int i = 0; i < seq.Count; i++)
            {
                if (seq[i].Level == null || !seq[i].Level.CannotLose || seq[i].Number != blockEnd + 1) break;
                blockEnd = seq[i].Number;
            }
            var hards = new List<int>();
            int last = 0;
            for (int i = 0; i < seq.Count; i++)
            {
                if (seq[i].Number > last) last = seq[i].Number;
                if (seq[i].Level != null && seq[i].Level.Difficulty == Difficulty.Hard) hards.Add(seq[i].Number);
            }
            for (int i = 1; i < hards.Count; i++)
            {
                int d = hards[i] - hards[i - 1];
                if (d < SawMin || d > SawMax)
                    issues.Add(new SetIssue("20", releaseMode, sequence,
                        $"соседние hard {hards[i - 1]} и {hards[i]}: разница {d}, нужно {SawMin}–{SawMax}"));
            }
            if (hards.Count == 0)
            {
                if (last - blockEnd > SawMax)
                    issues.Add(new SetIssue("P2-1", releaseMode, sequence,
                        $"нет ни одного hard, а после блока cannotLose (1–{blockEnd}) ещё {last - blockEnd} уровней"));
                return;
            }
            int first = hards[0] - blockEnd;
            if (first < SawMin || first > SawMax)
                issues.Add(new SetIssue("P2-1", releaseMode, sequence,
                    $"первый hard {hards[0]}: от конца блока cannotLose ({blockEnd}) {first} уровней, нужно {SawMin}–{SawMax}"));
            int tail = last - hards[hards.Count - 1];
            if (tail > SawMax)
                issues.Add(new SetIssue("P2-1", releaseMode, sequence,
                    $"после последнего hard {hards[hards.Count - 1]} ещё {tail} уровней без hard (> {SawMax})"));
        }

        // п. 21: обучающий → 2 easy → hard не раньше 4-го уровня с механикой; обучения не ближе 15 номеров.
        private static void CheckMechanicIntroduction(string sequence, List<LevelReport> seq, List<SetIssue> issues)
        {
            var tutorialNumbers = new List<KeyValuePair<int, string>>();
            for (int m = 0; m < Mechanics.Length; m++)
            {
                string mech = Mechanics[m];
                int index = 0;
                for (int i = 0; i < seq.Count; i++)
                {
                    LevelReport r = seq[i];
                    if (r.Level == null || !Uses(r, mech)) continue;
                    index++;
                    if (index == 1)
                    {
                        if (r.Level.Tutorial == null || r.Level.Tutorial.Topic != mech)
                            issues.Add(new SetIssue("21", true, r.Id, $"первый уровень с {mech} не обучающий (tutorial.topic = {mech})"));
                        tutorialNumbers.Add(new KeyValuePair<int, string>(r.Number, mech));
                    }
                    else if (index <= 3 && r.Level.Difficulty != Difficulty.Easy)
                    {
                        issues.Add(new SetIssue("21", true, r.Id, $"{index}-й уровень с {mech} должен быть easy"));
                    }
                    if (index < 4 && r.Level.Difficulty == Difficulty.Hard)
                        issues.Add(new SetIssue("21", true, r.Id, $"hard с {mech} раньше 4-го уровня с ней ({index}-й)"));
                }
            }
            tutorialNumbers.Sort((a, b) => a.Key.CompareTo(b.Key));
            for (int i = 1; i < tutorialNumbers.Count; i++)
            {
                int d = tutorialNumbers[i].Key - tutorialNumbers[i - 1].Key;
                if (d < MechanicSpacing)
                    issues.Add(new SetIssue("21", false, sequence,
                        $"обучение {tutorialNumbers[i - 1].Value} ({tutorialNumbers[i - 1].Key}) и {tutorialNumbers[i].Value} " +
                        $"({tutorialNumbers[i].Key}) ближе {MechanicSpacing} номеров"));
            }
        }

        private static bool Uses(LevelReport r, string mechanic)
        {
            if (mechanic == "combo") return r.Level.ComboEnabled;
            return r.RequiresIds.Contains(mechanic);
        }

        // п. 22: изменённый опубликованный уровень получил больший revision.
        private static void CheckRevisions(IReadOnlyList<LevelReport> levels,
            IReadOnlyDictionary<string, PublishedLevel> published, List<SetIssue> issues)
        {
            if (published == null) return;
            for (int i = 0; i < levels.Count; i++)
            {
                LevelReport r = levels[i];
                if (string.IsNullOrEmpty(r.Id) || !published.TryGetValue(r.Id, out PublishedLevel old)) continue;
                if (r.Revision < old.Revision)
                    issues.Add(new SetIssue("22", true, r.Id, $"revision {r.Revision} меньше опубликованного {old.Revision}"));
                else if (r.ContentHash != old.Hash && r.Revision == old.Revision)
                    issues.Add(new SetIssue("22", true, r.Id, $"содержимое изменилось (хеш {old.Hash} → {r.ContentHash}), а revision остался {r.Revision}"));
            }
        }
    }
}
