using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TileMatch.Core.Json;
using TileMatch.Core.Levels;

namespace TileMatch.Core.Tests
{
    public sealed class LevelLoaderTests
    {
        // ------------------------------------------------------------ примеры спецификации

        [TestCase(TestLevels.Example01)]
        [TestCase(TestLevels.Example02)]
        [TestCase(TestLevels.Example03)]
        [TestCase(TestLevels.Example04)]
        public void Example_Loads(string file)
        {
            LevelDefinition level = TestLevels.LoadExample(file);
            Assert.That(level.SchemaVersion, Is.EqualTo(1));
            Assert.That(level.Tiles.Count, Is.GreaterThanOrEqualTo(3));
        }

        [Test]
        public void Example01_Fields()
        {
            LevelDefinition l = TestLevels.LoadExample(TestLevels.Example01);
            Assert.That(l.Id, Is.EqualTo("ny-001"));
            Assert.That(l.Revision, Is.EqualTo(1));
            Assert.That(l.Number, Is.EqualTo(1));
            Assert.That(l.Pack, Is.EqualTo("NewYear"));
            Assert.That(l.Difficulty, Is.EqualTo(Difficulty.Easy));
            Assert.That(l.CannotLose, Is.True);
            Assert.That(l.Tutorial.Topic, Is.EqualTo("basics"));
            Assert.That(l.Tutorial.Steps.Select(s => s.Tile), Is.EqualTo(new[] { 0, 5, 7 }));
            Assert.That(l.Goal.Type, Is.EqualTo(GoalType.ClearBoard));
            Assert.That(l.Kinds.Count, Is.EqualTo(3));
            Assert.That(l.Kinds.Seed, Is.EqualTo(1001u));
            Assert.That(l.ComboEnabled, Is.False);
            Assert.That(l.Requires, Is.EqualTo(Mechanic.None));
            Assert.That(l.Tiles.Count, Is.EqualTo(9));
            Assert.That(l.SatisfiesCannotLoseLemma, Is.True);
        }

        [Test]
        public void Example02_ShapeAndIllustration()
        {
            LevelDefinition l = TestLevels.LoadExample(TestLevels.Example02);
            Assert.That(l.Shape, Is.EqualTo("tree"));
            Assert.That(l.Illustration.Variant, Is.EqualTo(0));
            Assert.That(l.Illustration.Mask, Is.EqualTo(IllustrationMask.Footprint));
            Assert.That(l.ComboEnabled, Is.True, "по умолчанию комбо включено");
            Assert.That(l.Tiles.Count, Is.EqualTo(33));
            Assert.That(l.Difficulty, Is.EqualTo(Difficulty.Medium));
        }

        [Test]
        public void Example03_IceAndHidden()
        {
            LevelDefinition l = TestLevels.LoadExample(TestLevels.Example03);
            Assert.That(l.Pack, Is.Null);
            Assert.That(l.Requires, Is.EqualTo(Mechanic.Ice | Mechanic.Hidden));
            Assert.That(l.Tiles.Count(t => t.Mods.Ice), Is.EqualTo(4));
            Assert.That(l.Tiles.Count(t => t.Mods.Hidden), Is.EqualTo(3));
            Assert.That(l.Kinds.Seed, Is.EqualTo(140140u));
        }

        [Test]
        public void Example04_OrderLockPins()
        {
            LevelDefinition l = TestLevels.LoadExample(TestLevels.Example04);
            Assert.That(l.Difficulty, Is.EqualTo(Difficulty.Hard));
            Assert.That(l.Requires, Is.EqualTo(Mechanic.Order | Mechanic.Lock));
            Assert.That(l.Goal.Type, Is.EqualTo(GoalType.Order));
            Assert.That(l.Goal.Items.Count, Is.EqualTo(2));
            Assert.That(l.Goal.Items[0].Kind, Is.EqualTo(0));
            Assert.That(l.Goal.Items[0].Triples, Is.EqualTo(3));
            Assert.That(l.Goal.Items[1].Kind, Is.EqualTo(1));
            Assert.That(l.Goal.Items[1].Triples, Is.EqualTo(1));
            Assert.That(l.Kinds.Pins.Count, Is.EqualTo(1));
            Assert.That(l.Kinds.Pins[0].Icon, Is.EqualTo("donut"));
            Assert.That(l.Tiles[25].Mods.LockKeyKind, Is.EqualTo(2));
            Assert.That(l.Tiles[26].Mods.LockKeyKind, Is.EqualTo(2));
            Assert.That(l.Tiles[0].Mods.HasLock, Is.False);
        }

        // ------------------------------------------------------------ §10.3: не поддерживается

        private static LevelLoadResult LoadReplaced(string file, string from, string to)
        {
            string json = TestLevels.ReadExample(file);
            Assert.That(json.Contains(from), $"в {file} нет «{from}»");
            return LevelLoader.Load(json.Replace(from, to));
        }

        private static void AssertUnsupported(LevelLoadResult r, LevelIssueCode code)
        {
            Assert.That(r.Status, Is.EqualTo(LevelLoadStatus.Unsupported), r.ToString());
            Assert.That(r.Level, Is.Null);
            Assert.That(r.Issues.Select(i => i.Code), Does.Contain(code), r.ToString());
        }

        [Test]
        public void UnknownMechanicInRequires_NotLoaded()
        {
            LevelLoadResult r = LoadReplaced(TestLevels.Example03, "\"requires\": [\"ice\", \"hidden\"]",
                "\"requires\": [\"ice\", \"hidden\", \"teleport\"]");
            AssertUnsupported(r, LevelIssueCode.UnknownMechanic);
        }

        [Test]
        public void ReservedMechanicInRequires_NotLoaded()
        {
            LevelLoadResult r = LoadReplaced(TestLevels.Example03, "\"requires\": [\"ice\", \"hidden\"]",
                "\"requires\": [\"ice\", \"hidden\", \"bomb\"]");
            AssertUnsupported(r, LevelIssueCode.UnknownMechanic);
        }

        [Test]
        public void NewerSchemaVersion_NotLoaded()
        {
            LevelLoadResult r = LoadReplaced(TestLevels.Example01, "\"schemaVersion\": 1", "\"schemaVersion\": 2");
            AssertUnsupported(r, LevelIssueCode.UnsupportedSchemaVersion);
        }

        [Test]
        public void UnknownModifier_NotLoaded()
        {
            LevelLoadResult r = LoadReplaced(TestLevels.Example03, "\"kind\": 5, \"mods\": { \"ice\": {} }",
                "\"kind\": 5, \"mods\": { \"bomb\": {} }");
            AssertUnsupported(r, LevelIssueCode.UnknownModifier);
        }

        [Test]
        public void UnknownModifierParameter_NotLoaded()
        {
            LevelLoadResult r = LoadReplaced(TestLevels.Example04, "{ \"lock\": { \"keyKind\": 2 } }",
                "{ \"lock\": { \"keyKind\": 2, \"triples\": 2 } }");
            AssertUnsupported(r, LevelIssueCode.UnknownModifierParameter);
        }

        [Test]
        public void UnknownGoalType_NotLoaded()
        {
            LevelLoadResult r = LoadReplaced(TestLevels.Example01, "{ \"type\": \"clearBoard\" }", "{ \"type\": \"timed\" }");
            AssertUnsupported(r, LevelIssueCode.UnknownGoal);
        }

        [Test]
        public void UnknownGoalField_NotLoaded()
        {
            LevelLoadResult r = LoadReplaced(TestLevels.Example01, "{ \"type\": \"clearBoard\" }",
                "{ \"type\": \"clearBoard\", \"moves\": 30 }");
            AssertUnsupported(r, LevelIssueCode.UnknownGoalField);
        }

        [Test]
        public void UnknownTutorialBooster_NotLoaded()
        {
            LevelLoadResult r = LoadReplaced(TestLevels.Example01, "{ \"tile\": 7 }", "{ \"booster\": \"rocket\" }");
            AssertUnsupported(r, LevelIssueCode.UnknownTutorialStep);
        }

        [Test]
        public void TutorialStepOfUnknownType_NotLoaded()
        {
            LevelLoadResult r = LoadReplaced(TestLevels.Example01, "{ \"tile\": 7 }", "{ \"wait\": 2 }");
            AssertUnsupported(r, LevelIssueCode.UnknownTutorialStep);
        }

        // ------------------------------------------------------------ §10.3, пп. 4–5: игнорируется

        [Test]
        public void UnknownFieldsOutsideRules_Ignored()
        {
            string json = TestLevels.ReadExample(TestLevels.Example02)
                .Replace("\"seed\": 2701 }", "\"seed\": 2701, \"keys\": [1] }")
                .Replace("\"mask\": \"footprint\" }", "\"mask\": \"radial\", \"blur\": 3 }")
                .Replace("\"shape\": \"tree\",", "\"shape\": \"tree\", \"future\": { \"a\": 1 },")
                .Replace("\"difficulty\": \"medium\"", "\"difficulty\": \"extreme\"");
            LevelLoadResult r = LevelLoader.Load(json);
            Assert.That(r.Status, Is.EqualTo(LevelLoadStatus.Loaded), r.ToString());
            Assert.That(r.Level.Illustration.Mask, Is.EqualTo(IllustrationMask.Footprint));
            Assert.That(r.Level.Difficulty, Is.EqualTo(Difficulty.Hard));
        }

        // ------------------------------------------------------------ формат и структура (§12.1, §12.2)

        private static LevelLoadResult LoadTiles(int kinds, params string[] tiles) =>
            LevelLoader.Load(TestLevels.Level(kinds, tiles));

        private static void AssertInvalid(LevelLoadResult r, LevelIssueCode code)
        {
            Assert.That(r.Status, Is.EqualTo(LevelLoadStatus.Invalid), r.ToString());
            Assert.That(r.Issues.Select(i => i.Code), Does.Contain(code), r.ToString());
        }

        [Test]
        public void MalformedJson_Invalid()
        {
            AssertInvalid(LevelLoader.Load("{ \"schemaVersion\": 1, "), LevelIssueCode.MalformedJson);
        }

        [Test]
        public void SameLayerOverlap_Invalid()
        {
            AssertInvalid(LoadTiles(1, TestLevels.Tile(0, 0, 0, 0), TestLevels.Tile(1, 0, 0, 0), TestLevels.Tile(4, 0, 0, 0)),
                LevelIssueCode.SameLayerOverlap);
        }

        [Test]
        public void NotNormalized_Invalid()
        {
            AssertInvalid(LoadTiles(1, TestLevels.Tile(2, 0, 0, 0), TestLevels.Tile(4, 0, 0, 0), TestLevels.Tile(6, 0, 0, 0)),
                LevelIssueCode.NotNormalized);
        }

        [Test]
        public void NotCanonicalOrder_Invalid()
        {
            AssertInvalid(LoadTiles(1, TestLevels.Tile(2, 0, 0, 0), TestLevels.Tile(0, 0, 0, 0), TestLevels.Tile(4, 0, 0, 0)),
                LevelIssueCode.NotCanonicalOrder);
        }

        [Test]
        public void KindNotMultipleOfThree_Invalid()
        {
            AssertInvalid(LoadTiles(2, TestLevels.Tile(0, 0, 0, 0), TestLevels.Tile(2, 0, 0, 0), TestLevels.Tile(4, 0, 0, 1)),
                LevelIssueCode.KindNotMultipleOfThree);
        }

        [Test]
        public void KindUnused_Invalid()
        {
            AssertInvalid(LoadTiles(2, TestLevels.Tile(0, 0, 0, 0), TestLevels.Tile(2, 0, 0, 0), TestLevels.Tile(4, 0, 0, 0)),
                LevelIssueCode.KindUnused);
        }

        [Test]
        public void RequiresMismatch_Invalid()
        {
            LevelLoadResult r = LoadReplaced(TestLevels.Example03, "\"requires\": [\"ice\", \"hidden\"]", "\"requires\": [\"ice\"]");
            AssertInvalid(r, LevelIssueCode.RequiresMismatch);
        }

        [Test]
        public void EmptyMods_Invalid()
        {
            AssertInvalid(LoadTiles(1, TestLevels.Tile(0, 0, 0, 0, "{}"), TestLevels.Tile(2, 0, 0, 0), TestLevels.Tile(4, 0, 0, 0)),
                LevelIssueCode.EmptyMods);
        }

        [Test]
        public void HardWithCannotLose_Invalid()
        {
            LevelLoadResult r = LoadReplaced(TestLevels.Example01, "\"difficulty\": \"easy\"", "\"difficulty\": \"hard\"");
            AssertInvalid(r, LevelIssueCode.HardWithCannotLoseOrTutorial);
        }

        [Test]
        public void HiddenOpenAtStart_Invalid()
        {
            string json = TestLevels.Level(1, new[]
            {
                TestLevels.Tile(0, 0, 0, 0, "{ \"hidden\": {} }"), TestLevels.Tile(2, 0, 0, 0), TestLevels.Tile(4, 0, 0, 0)
            }, "[\"hidden\"]");
            AssertInvalid(LevelLoader.Load(json), LevelIssueCode.HiddenOpenAtStart);
        }

        [Test]
        public void LockCycle_Invalid()
        {
            // Вид 0 заперт ключом 1, вид 1 — ключом 0: ни одну тройку не собрать.
            var tiles = new List<string>();
            for (int i = 0; i < 6; i++) tiles.Add(TestLevels.Tile(i * 2, 0, 0, i / 3, $"{{ \"lock\": {{ \"keyKind\": {1 - i / 3} }} }}"));
            LevelLoadResult r = LevelLoader.Load(TestLevels.Level(2, tiles, "[\"lock\"]"));
            AssertInvalid(r, LevelIssueCode.LockKeysUnreachable);
            Assert.That(r.Issues.Count(i => i.Code == LevelIssueCode.LockKeysUnreachable), Is.EqualTo(2));
        }

        [Test]
        public void LockWithIce_Invalid()
        {
            var tiles = new List<string>
            {
                TestLevels.Tile(0, 0, 0, 0, "{ \"lock\": { \"keyKind\": 1 }, \"ice\": {} }"),
                TestLevels.Tile(2, 0, 0, 0), TestLevels.Tile(4, 0, 0, 0),
                TestLevels.Tile(6, 0, 0, 1), TestLevels.Tile(8, 0, 0, 1), TestLevels.Tile(10, 0, 0, 1)
            };
            AssertInvalid(LevelLoader.Load(TestLevels.Level(2, tiles, "[\"ice\", \"lock\"]")), LevelIssueCode.LockCombinedWithModifier);
        }

        [Test]
        public void OrderNotEnoughTiles_Invalid()
        {
            LevelLoadResult r = LoadReplaced(TestLevels.Example04, "{ \"kind\": 1, \"triples\": 1 }", "{ \"kind\": 1, \"triples\": 5 }");
            AssertInvalid(r, LevelIssueCode.OrderNotEnoughTiles);
        }

        [Test]
        public void TutorialStepOnClosedTile_Invalid()
        {
            // Пример 02: плитка 0 закрыта плиткой 22 (5,1,z1).
            string json = TestLevels.ReadExample(TestLevels.Example02)
                .Replace("\"difficulty\": \"medium\",", "\"difficulty\": \"easy\", \"tutorial\": { \"topic\": \"layers\", \"steps\": [{ \"tile\": 0 }] },");
            AssertInvalid(LevelLoader.Load(json), LevelIssueCode.TutorialStepNotAccessible);
        }

        [Test]
        public void TutorialTileOutOfRange_Invalid()
        {
            LevelLoadResult r = LoadReplaced(TestLevels.Example01, "{ \"tile\": 7 }", "{ \"tile\": 42 }");
            AssertInvalid(r, LevelIssueCode.TutorialTileOutOfRange);
        }

        // ------------------------------------------------------------ JSON

        [Test]
        public void Json_ParsesEscapesAndNumbers()
        {
            Assert.That(JsonParser.TryParse("{\"a\":\"x\\u0041\\n\",\"b\":[1,-2.5e1,true,null]}", out JsonNode root, out string error), error);
            Assert.That(root.Get("a").StringValue, Is.EqualTo("xA\n"));
            Assert.That(root.Get("b").Items[1].NumberValue, Is.EqualTo(-25.0));
            Assert.That(root.Get("b").Items[2].BoolValue, Is.True);
            Assert.That(root.Get("b").Items[3].Kind, Is.EqualTo(JsonKind.Null));
        }

        [TestCase("{\"a\":1,\"a\":2}")]
        [TestCase("{\"a\":01}")]
        [TestCase("[1,]")]
        [TestCase("{\"a\":1} x")]
        [TestCase("\"abc")]
        public void Json_RejectsMalformed(string text)
        {
            Assert.That(JsonParser.TryParse(text, out _, out string error), Is.False);
            Assert.That(error, Is.Not.Empty);
        }
    }
}
