using System.Collections.Generic;
using TileMatch.Core.Levels;

namespace TileMatch.Core.Icons
{
    /// <summary>Иконка пака из pack.json: стабильный id и группа оттенка (§4.3).</summary>
    public readonly struct PackIcon
    {
        public readonly string Id;
        public readonly string Hue;

        public PackIcon(string id, string hue)
        {
            Id = id;
            Hue = hue;
        }
    }

    /// <summary>
    /// Сопоставление видов уровня иконкам пака (§4.2). Одна функция для игры и редактора.
    /// Результат зависит только от (count, seed, pins, иконки пака в порядке манифеста). Загрузка не падает никогда:
    /// при нехватке иконок или оттенков пишется предупреждение.
    /// </summary>
    public static class IconAssignment
    {
        public const int MaxPerHue = 2;

        /// <summary>
        /// Вернуть id иконки для каждого вида 0..count-1.
        /// warnings может быть null.
        /// </summary>
        public static string[] Assign(int count, uint seed, IReadOnlyList<KindPin> pins, IReadOnlyList<PackIcon> icons,
            List<string> warnings)
        {
            var result = new string[count];
            if (count <= 0) return result;
            if (icons == null || icons.Count == 0)
            {
                warnings?.Add("в паке нет иконок");
                return result;
            }

            var hueUsed = new Dictionary<string, int>();
            var used = new bool[icons.Count];

            // 1. Закреплённые виды.
            if (pins != null)
            {
                for (int i = 0; i < pins.Count; i++)
                {
                    KindPin pin = pins[i];
                    if (pin.Kind < 0 || pin.Kind >= count) continue;
                    int idx = IndexOf(icons, pin.Icon);
                    if (idx < 0)
                    {
                        warnings?.Add($"закреплённой иконки {pin.Icon} нет в паке — вид {pin.Kind} получит иконку по сиду");
                        continue;
                    }
                    result[pin.Kind] = icons[idx].Id;
                    used[idx] = true;
                    AddHue(hueUsed, icons[idx].Hue);
                }
            }

            // 2. Остальные иконки — тасование Фишера — Йетса, j = next() mod (i + 1), от последнего к первому.
            var shuffled = new List<int>(icons.Count);
            for (int i = 0; i < icons.Count; i++)
            {
                if (!used[i]) shuffled.Add(i);
            }
            var rng = new SplitMix64(seed);
            for (int i = shuffled.Count - 1; i > 0; i--)
            {
                int j = (int)(rng.Next() % (ulong)(i + 1));
                int tmp = shuffled[i];
                shuffled[i] = shuffled[j];
                shuffled[j] = tmp;
            }

            // 3–4. Незакреплённые виды по возрастанию берут следующую иконку, если в её группе < 2;
            // иначе — следующую без учёта правила, с предупреждением.
            var taken = new bool[shuffled.Count];
            for (int kind = 0; kind < count; kind++)
            {
                if (result[kind] != null) continue;
                int pick = -1;
                for (int s = 0; s < shuffled.Count; s++)
                {
                    if (taken[s]) continue;
                    if (GetHue(hueUsed, icons[shuffled[s]].Hue) < MaxPerHue)
                    {
                        pick = s;
                        break;
                    }
                }
                if (pick < 0)
                {
                    for (int s = 0; s < shuffled.Count; s++)
                    {
                        if (taken[s]) continue;
                        pick = s;
                        warnings?.Add($"вид {kind}: не хватает разнообразия оттенков, правило «≤ 2 одного оттенка» нарушено");
                        break;
                    }
                }
                if (pick < 0)
                {
                    // Иконок меньше, чем видов: повторяем по кругу, чтобы загрузка не упала.
                    int idx = shuffled.Count > 0 ? shuffled[kind % shuffled.Count] : 0;
                    result[kind] = icons[idx].Id;
                    warnings?.Add($"вид {kind}: в паке меньше иконок, чем видов — иконка повторяется");
                    continue;
                }
                taken[pick] = true;
                result[kind] = icons[shuffled[pick]].Id;
                AddHue(hueUsed, icons[shuffled[pick]].Hue);
            }
            return result;
        }

        private static int IndexOf(IReadOnlyList<PackIcon> icons, string id)
        {
            for (int i = 0; i < icons.Count; i++)
            {
                if (icons[i].Id == id) return i;
            }
            return -1;
        }

        private static void AddHue(Dictionary<string, int> hueUsed, string hue)
        {
            string key = hue ?? string.Empty;
            hueUsed.TryGetValue(key, out int c);
            hueUsed[key] = c + 1;
        }

        private static int GetHue(Dictionary<string, int> hueUsed, string hue)
        {
            hueUsed.TryGetValue(hue ?? string.Empty, out int c);
            return c;
        }
    }
}
