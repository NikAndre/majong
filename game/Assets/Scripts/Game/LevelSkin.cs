using System.Collections.Generic;
using TileMatch.Core.Icons;
using TileMatch.Core.Levels;
using UnityEngine;

namespace TileMatch.Game
{
    /// <summary>
    /// Внешний вид одной партии: иконка и цвет для каждого вида уровня, цвета плитки, лотка и фона.
    /// Из пака — через сопоставление Core (§4.2 схемы уровня, с учётом групп оттенков и pins);
    /// без пака — заглушки (отладочный фолбэк). Собирается при загрузке уровня, не в горячем пути.
    /// </summary>
    public sealed class LevelSkin
    {
        public Sprite[] KindIcons { get; private set; }
        public Color[] KindColors { get; private set; }
        /// <summary>Масштаб иконки внутри плитки (доля стороны плитки на сторону спрайта).</summary>
        public float[] KindIconScale { get; private set; }
        /// <summary>id иконки пака для каждого вида (null для заглушек) — для отладки и аналитики.</summary>
        public string[] KindIconIds { get; private set; }
        public Color TileFace { get; private set; }
        public Color TileBack { get; private set; }
        public Color TrayPanel { get; private set; }
        public Color TraySlot { get; private set; }
        public Color Background { get; private set; }
        public Sprite BackgroundSprite { get; private set; }
        public bool IsFromPack { get; private set; }

        /// <summary>Иконка занимает 70–75 % лицевой стороны (роадмап, «Стандарт арта плиток»).</summary>
        public const float PackIconFill = 0.72f;
        private const float StubIconFill = 0.62f;

        public static LevelSkin FromStubs(StubSprites stubs, ViewSettings settings, int kindCount)
        {
            var skin = new LevelSkin
            {
                KindIcons = new Sprite[kindCount],
                KindColors = new Color[kindCount],
                KindIconScale = new float[kindCount],
                KindIconIds = new string[kindCount],
                TileFace = settings.TileFace,
                TileBack = settings.TileBack,
                TrayPanel = settings.TrayPanel,
                TraySlot = settings.TraySlot,
                Background = settings.Background,
                IsFromPack = false
            };
            for (int k = 0; k < kindCount; k++)
            {
                skin.KindIcons[k] = stubs.GetIcon(k);
                skin.KindColors[k] = stubs.GetIconColor(k);
                skin.KindIconScale[k] = StubIconFill; // спрайт заглушки — ровно 1×1
            }
            return skin;
        }

        /// <summary>
        /// Иконки пака для уровня. pins уровня применяются, только если уровень привязан к этому паку (§4.1).
        /// Если иконки не нашлось (пак собран с ошибкой) — вид получает заглушку и предупреждение.
        /// </summary>
        public static LevelSkin FromPack(PackDefinition pack, LevelDefinition level, StubSprites stubs, ViewSettings settings,
            List<string> warnings)
        {
            int count = level.Kinds.Count;
            IReadOnlyList<KindPin> pins = level.Pack == pack.Id ? level.Kinds.Pins : null;
            string[] ids = IconAssignment.Assign(count, level.Kinds.Seed, pins, pack.ToPackIcons(), warnings);

            var skin = new LevelSkin
            {
                KindIcons = new Sprite[count],
                KindColors = new Color[count],
                KindIconScale = new float[count],
                KindIconIds = ids,
                TileFace = pack.TileFace,
                TileBack = Color.Lerp(pack.Dark, pack.Light, 0.35f),
                TrayPanel = pack.TrayColor,
                TraySlot = pack.TraySlotColor,
                Background = pack.Dark,
                BackgroundSprite = pack.Background,
                IsFromPack = true
            };
            for (int k = 0; k < count; k++)
            {
                Sprite sprite = ids[k] != null ? pack.FindIcon(ids[k]) : null;
                if (sprite == null)
                {
                    warnings?.Add($"вид {k}: нет спрайта иконки {ids[k]} в паке {pack.Id} — заглушка");
                    skin.KindIcons[k] = stubs.GetIcon(k);
                    skin.KindColors[k] = stubs.GetIconColor(k);
                    skin.KindIconScale[k] = StubIconFill;
                    continue;
                }
                skin.KindIcons[k] = sprite;
                skin.KindColors[k] = Color.white; // иконка пака уже цветная
                Vector3 size = sprite.bounds.size;
                float extent = Mathf.Max(size.x, size.y);
                skin.KindIconScale[k] = extent > 0f ? PackIconFill / extent : 1f;
            }
            return skin;
        }
    }
}
