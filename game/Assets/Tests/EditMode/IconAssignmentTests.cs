using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TileMatch.Core.Icons;
using TileMatch.Core.Levels;

namespace TileMatch.Core.Tests
{
    /// <summary>Сопоставление видов иконкам (§4.2): ГПСЧ и алгоритм зафиксированы эталонами.</summary>
    public sealed class IconAssignmentTests
    {
        [Test]
        public void SplitMix64_ReferenceValues()
        {
            // Эталон SplitMix64 для seed = 0 (Vigna, splitmix64.c); посчитан независимо (Node.js BigInt).
            var rng = new SplitMix64(0);
            Assert.That(rng.Next(), Is.EqualTo(0xE220A8397B1DCDAFUL));
            Assert.That(rng.Next(), Is.EqualTo(0x6E789E6AA1B965F4UL));
            Assert.That(rng.Next(), Is.EqualTo(0x06C45D188009454FUL));
        }

        private static List<PackIcon> Pack24()
        {
            // 24 иконки, 12 групп оттенка по 2.
            var icons = new List<PackIcon>();
            for (int i = 0; i < 24; i++) icons.Add(new PackIcon($"icon_{i:00}", $"hue{i / 2}"));
            return icons;
        }

        [Test]
        public void Assign_IsDeterministic_AndDependsOnSeed()
        {
            List<PackIcon> icons = Pack24();
            string[] a = IconAssignment.Assign(8, 2701, null, icons, null);
            string[] b = IconAssignment.Assign(8, 2701, null, icons, null);
            string[] c = IconAssignment.Assign(8, 2702, null, icons, null);
            Assert.That(a, Is.EqualTo(b));
            Assert.That(a, Is.Not.EqualTo(c));
            Assert.That(a.Distinct().Count(), Is.EqualTo(8));
        }

        [Test]
        public void Assign_RespectsPinsAndHueLimit()
        {
            // Пять иконок одного оттенка: больше двух из них не берётся.
            var icons = new List<PackIcon>();
            for (int i = 0; i < 5; i++) icons.Add(new PackIcon($"red_{i}", "red"));
            for (int i = 0; i < 10; i++) icons.Add(new PackIcon($"other_{i}", $"hue{i}"));
            var pins = new[] { new KindPin(3, "red_4") };
            var warnings = new List<string>();
            for (uint seed = 0; seed < 50; seed++)
            {
                string[] r = IconAssignment.Assign(10, seed, pins, icons, warnings);
                Assert.That(r[3], Is.EqualTo("red_4"));
                Assert.That(r.Count(id => id.StartsWith("red_")), Is.LessThanOrEqualTo(2), $"seed {seed}");
                Assert.That(r.Distinct().Count(), Is.EqualTo(10));
            }
            Assert.That(warnings, Is.Empty);
        }

        [Test]
        public void Assign_ReferenceResult()
        {
            // Эталон: случайная правка ГПСЧ или порядка шагов перетасует иконки во всех уровнях — тест это ловит.
            // Ожидание посчитано отдельно от кода Core (Node.js BigInt, тот же алгоритм §4.2).
            string[] r = IconAssignment.Assign(4, 0, null, Pack24(), null);
            Assert.That(r, Is.EqualTo(new[] { "icon_16", "icon_02", "icon_08", "icon_11" }));
        }
    }
}
