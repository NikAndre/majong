using System.Collections.Generic;
using System.Linq;
using System.Text;
using NUnit.Framework;
using TileMatch.Core.Json;
using TileMatch.Core.Levels;

namespace TileMatch.Core.Tests
{
    /// <summary>
    /// Коды проблем загрузчика, которые не были покрыты (P1-4 отчёта QA 2026-11-28-core-prototype),
    /// и тест глубины JSON (P1-5, часть «до вердикта по прототипу»).
    /// </summary>
    public sealed class LevelIssueCodeTests
    {
        private static LevelLoadResult Replace(string file, string from, string to)
        {
            string json = TestLevels.ReadExample(file);
            Assert.That(json.Contains(from), $"в {file} нет «{from}»");
            return LevelLoader.Load(json.Replace(from, to));
        }

        private static void AssertInvalid(LevelLoadResult r, LevelIssueCode code)
        {
            Assert.That(r.Status, Is.EqualTo(LevelLoadStatus.Invalid), r.ToString());
            Assert.That(r.Level, Is.Null);
            Assert.That(r.Issues.Select(i => i.Code), Does.Contain(code), r.ToString());
        }

        // ------------------------------------------------------------ формат (§12.1)

        [Test]
        public void MissingField() =>
            AssertInvalid(Replace(TestLevels.Example01, "\"kinds\": { \"count\": 3, \"seed\": 1001 },", ""), LevelIssueCode.MissingField);

        [Test]
        public void WrongType() =>
            AssertInvalid(Replace(TestLevels.Example01, "\"revision\": 1,", "\"revision\": \"1\","), LevelIssueCode.WrongType);

        [Test]
        public void WrongType_FractionalInteger() =>
            AssertInvalid(Replace(TestLevels.Example01, "\"revision\": 1,", "\"revision\": 1.5,"), LevelIssueCode.WrongType);

        [Test]
        public void OutOfRange() =>
            AssertInvalid(Replace(TestLevels.Example01, "\"number\": 1,", "\"number\": 10000,"), LevelIssueCode.OutOfRange);

        [Test]
        public void BadPattern() =>
            AssertInvalid(Replace(TestLevels.Example01, "\"id\": \"ny-001\"", "\"id\": \"NY_001\""), LevelIssueCode.BadPattern);

        [Test]
        public void DuplicateValue() =>
            AssertInvalid(Replace(TestLevels.Example03, "\"requires\": [\"ice\", \"hidden\"]", "\"requires\": [\"ice\", \"ice\", \"hidden\"]"),
                LevelIssueCode.DuplicateValue);

        [Test]
        public void PinsWithoutPack() =>
            AssertInvalid(Replace(TestLevels.Example04, "\"pack\": \"Sweets\",", ""), LevelIssueCode.PinsWithoutPack);

        // ------------------------------------------------------------ виды и замки (§12.2, пп. 4, 11)

        [Test]
        public void KindOutOfRange()
        {
            var tiles = new List<string>();
            for (int i = 0; i < 6; i++) tiles.Add(TestLevels.Tile(i * 2, 0, 0, i < 3 ? 0 : 2));
            AssertInvalid(LevelLoader.Load(TestLevels.Level(2, tiles)), LevelIssueCode.KindOutOfRange);
        }

        [Test]
        public void LockKeyKindOutOfRange() =>
            AssertInvalid(Replace(TestLevels.Example04, "\"keyKind\": 2", "\"keyKind\": 9"), LevelIssueCode.LockKeyKindOutOfRange);

        // ------------------------------------------------------------ заказ (§12.2, п. 12)

        [Test]
        public void OrderKindOutOfRange() =>
            AssertInvalid(Replace(TestLevels.Example04, "{ \"kind\": 1, \"triples\": 1 }", "{ \"kind\": 9, \"triples\": 1 }"),
                LevelIssueCode.OrderKindOutOfRange);

        [Test]
        public void OrderKindDuplicate() =>
            AssertInvalid(Replace(TestLevels.Example04, "{ \"kind\": 1, \"triples\": 1 }", "{ \"kind\": 0, \"triples\": 1 }"),
                LevelIssueCode.OrderKindDuplicate);

        // ------------------------------------------------------------ pins (§12.2, п. 13)

        private const string Pins = "\"pins\": [{ \"kind\": 0, \"icon\": \"donut\" }]";

        [Test]
        public void PinKindOutOfRange() =>
            AssertInvalid(Replace(TestLevels.Example04, Pins, "\"pins\": [{ \"kind\": 9, \"icon\": \"donut\" }]"),
                LevelIssueCode.PinKindOutOfRange);

        [Test]
        public void PinKindDuplicate() =>
            AssertInvalid(Replace(TestLevels.Example04, Pins, "\"pins\": [{ \"kind\": 0, \"icon\": \"donut\" }, { \"kind\": 0, \"icon\": \"cake\" }]"),
                LevelIssueCode.PinKindDuplicate);

        [Test]
        public void PinIconDuplicate() =>
            AssertInvalid(Replace(TestLevels.Example04, Pins, "\"pins\": [{ \"kind\": 0, \"icon\": \"donut\" }, { \"kind\": 1, \"icon\": \"donut\" }]"),
                LevelIssueCode.PinIconDuplicate);

        // ------------------------------------------------------------ обучение (§12.2, п. 14)

        private const string Steps01 = "\"steps\": [{ \"tile\": 0 }, { \"tile\": 5 }, { \"tile\": 7 }]";

        [Test]
        public void TutorialTopicNotRequired() =>
            AssertInvalid(Replace(TestLevels.Example01, "\"topic\": \"basics\"", "\"topic\": \"ice\""),
                LevelIssueCode.TutorialTopicNotRequired);

        [Test]
        public void TutorialShuffleNotLast() =>
            AssertInvalid(Replace(TestLevels.Example01, Steps01, "\"steps\": [{ \"booster\": \"shuffle\" }, { \"tile\": 0 }]"),
                LevelIssueCode.TutorialShuffleNotLast);

        [Test]
        public void TutorialShuffleLast_Allowed()
        {
            LevelLoadResult r = Replace(TestLevels.Example01, Steps01, "\"steps\": [{ \"tile\": 0 }, { \"booster\": \"shuffle\" }]");
            Assert.That(r.Status, Is.EqualTo(LevelLoadStatus.Loaded), r.ToString());
        }

        [Test]
        public void TutorialBoosterWithoutLemma()
        {
            // cannotLose с 4 видами — лемма §2.2 не выполнена, шаг hint запрещён.
            var tiles = new List<string>();
            for (int i = 0; i < 12; i++) tiles.Add(TestLevels.Tile((i % 6) * 2, (i / 6) * 2, 0, i % 4));
            string json = TestLevels.Level(4, tiles, null,
                "\"cannotLose\": true, \"tutorial\": { \"topic\": \"boosters\", \"steps\": [{ \"booster\": \"hint\" }] }");
            AssertInvalid(LevelLoader.Load(json), LevelIssueCode.TutorialBoosterWithoutLemma);
        }

        [Test]
        public void TutorialStepLeadsToOverflowOrLost()
        {
            // 7 разных видов подряд — лоток полон на седьмом шаге.
            var steps = new StringBuilder();
            for (int t = 0; t < 7; t++) steps.Append(t == 0 ? "" : ", ").Append("{ \"tile\": ").Append(t).Append(" }");
            string json = TestLevels.FlatEightKinds($"\"tutorial\": {{ \"topic\": \"tray\", \"steps\": [{steps}] }}");
            AssertInvalid(LevelLoader.Load(json), LevelIssueCode.TutorialStepLeadsToOverflowOrLost);
        }

        [Test]
        public void TutorialStepAfterWin() =>
            AssertInvalid(Replace(TestLevels.Example01, Steps01,
                    "\"steps\": [{ \"tile\": 0 }, { \"tile\": 5 }, { \"tile\": 7 }, { \"tile\": 1 }, { \"tile\": 3 }, { \"tile\": 8 }, " +
                    "{ \"tile\": 2 }, { \"tile\": 4 }, { \"tile\": 6 }, { \"tile\": 0 }]"),
                LevelIssueCode.TutorialStepAfterWin);

        // ------------------------------------------------------------ глубина JSON (P1-5)

        [Test]
        public void Json_DepthOver64_Rejected()
        {
            string deep = new string('[', 70) + new string(']', 70);
            Assert.That(JsonParser.TryParse(deep, out _, out string error), Is.False);
            Assert.That(error, Does.Contain("вложенность"));
            AssertInvalid(LevelLoader.Load(deep), LevelIssueCode.MalformedJson);
        }

        [Test]
        public void Json_Depth64_Accepted()
        {
            string ok = new string('[', 60) + new string(']', 60);
            Assert.That(JsonParser.TryParse(ok, out _, out string error), Is.True, error);
        }

        // ------------------------------------------------------------ контроль полноты

        /// <summary>Каждый код LevelIssueCode встречается хотя бы в одном тесте этой сборки (список ниже — ручной, но сверяется).</summary>
        [Test]
        public void EveryIssueCodeHasATest()
        {
            var covered = new HashSet<LevelIssueCode>
            {
                // LevelLoaderTests
                LevelIssueCode.MalformedJson, LevelIssueCode.EmptyMods, LevelIssueCode.HardWithCannotLoseOrTutorial,
                LevelIssueCode.RequiresMismatch, LevelIssueCode.UnsupportedSchemaVersion, LevelIssueCode.UnknownMechanic,
                LevelIssueCode.UnknownModifier, LevelIssueCode.UnknownModifierParameter, LevelIssueCode.UnknownGoal,
                LevelIssueCode.UnknownGoalField, LevelIssueCode.UnknownTutorialStep, LevelIssueCode.SameLayerOverlap,
                LevelIssueCode.NotNormalized, LevelIssueCode.NotCanonicalOrder, LevelIssueCode.KindUnused,
                LevelIssueCode.KindNotMultipleOfThree, LevelIssueCode.HiddenOpenAtStart, LevelIssueCode.LockCombinedWithModifier,
                LevelIssueCode.LockKeysUnreachable, LevelIssueCode.OrderNotEnoughTiles, LevelIssueCode.TutorialTileOutOfRange,
                LevelIssueCode.TutorialStepNotAccessible,
                // этот файл
                LevelIssueCode.MissingField, LevelIssueCode.WrongType, LevelIssueCode.OutOfRange, LevelIssueCode.BadPattern,
                LevelIssueCode.DuplicateValue, LevelIssueCode.PinsWithoutPack, LevelIssueCode.KindOutOfRange,
                LevelIssueCode.LockKeyKindOutOfRange, LevelIssueCode.OrderKindOutOfRange, LevelIssueCode.OrderKindDuplicate,
                LevelIssueCode.PinKindOutOfRange, LevelIssueCode.PinKindDuplicate, LevelIssueCode.PinIconDuplicate,
                LevelIssueCode.TutorialTopicNotRequired, LevelIssueCode.TutorialShuffleNotLast,
                LevelIssueCode.TutorialBoosterWithoutLemma, LevelIssueCode.TutorialStepLeadsToOverflowOrLost,
                LevelIssueCode.TutorialStepAfterWin
            };
            var missing = System.Enum.GetValues(typeof(LevelIssueCode)).Cast<LevelIssueCode>().Where(c => !covered.Contains(c)).ToList();
            Assert.That(missing, Is.Empty, "коды без теста: " + string.Join(", ", missing));
        }
    }
}
