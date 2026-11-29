using System;
using System.Collections.Generic;
using TileMatch.Core.Icons;

namespace TileMatch.Core.Packs
{
    /// <summary>Цвет #RRGGBB (sRGB, 0..255 по каналу). Core не знает UnityEngine.Color.</summary>
    public readonly struct RgbColor
    {
        public readonly byte R;
        public readonly byte G;
        public readonly byte B;

        public RgbColor(byte r, byte g, byte b)
        {
            R = r;
            G = g;
            B = b;
        }

        /// <summary>Относительная яркость по WCAG 2.x.</summary>
        public double RelativeLuminance => 0.2126 * Lin(R) + 0.7152 * Lin(G) + 0.0722 * Lin(B);

        private static double Lin(byte c)
        {
            double s = c / 255.0;
            return s <= 0.03928 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4);
        }

        /// <summary>Контраст по WCAG: (L1 + 0,05) / (L2 + 0,05), L1 — светлее.</summary>
        public static double Contrast(RgbColor a, RgbColor b)
        {
            double la = a.RelativeLuminance, lb = b.RelativeLuminance;
            if (la < lb) (la, lb) = (lb, la);
            return (la + 0.05) / (lb + 0.05);
        }

        public override string ToString() => $"#{R:X2}{G:X2}{B:X2}";
    }

    /// <summary>Палитра пака по ролям (pack-manifest.md §3).</summary>
    public sealed class PackPalette
    {
        public RgbColor Primary { get; }
        public RgbColor Secondary { get; }
        public RgbColor Accent { get; }
        public RgbColor Light { get; }
        public RgbColor Dark { get; }

        public PackPalette(RgbColor primary, RgbColor secondary, RgbColor accent, RgbColor light, RgbColor dark)
        {
            Primary = primary;
            Secondary = secondary;
            Accent = accent;
            Light = light;
            Dark = dark;
        }
    }

    public sealed class PackIconEntry
    {
        public string Id { get; }
        public string Hue { get; }
        /// <summary>Путь от папки пака (по умолчанию Icons/&lt;id&gt;.png).</summary>
        public string File { get; }

        public PackIconEntry(string id, string hue, string file)
        {
            Id = id;
            Hue = hue;
            File = file;
        }
    }

    public sealed class PackParticles
    {
        public string Preset { get; }
        public RgbColor Color { get; }
        public double Density { get; }
        public string Texture { get; }

        public PackParticles(string preset, RgbColor color, double density, string texture)
        {
            Preset = preset;
            Color = color;
            Density = density;
            Texture = texture;
        }
    }

    /// <summary>
    /// Разобранный pack.json (docs/specs/pack-manifest.md v1). Получается через <see cref="PackManifestParser"/>.
    /// Сам манифест живёт только в редакторе: в игру уходит PackDefinition, собранный импортёром.
    /// </summary>
    public sealed class PackManifest
    {
        public const int MaxSupportedSchemaVersion = 1;
        public const int RequiredIconCount = 24;
        /// <summary>Сколько видов пак обязан раздать уровню без нарушения «≤ 2 на оттенок» (§5.2).</summary>
        public const int RequiredHueCapacity = 15;
        public const int MaxPerHue = 2;

        public int SchemaVersion { get; }
        public string Id { get; }
        public int Revision { get; }
        public string TitleRu { get; }
        public PackPalette Palette { get; }
        public RgbColor TileFace { get; }
        /// <summary>Кант плитки или null.</summary>
        public RgbColor? TileEdge { get; }
        public bool TileGlow { get; }
        public RgbColor TrayColor { get; }
        public RgbColor TraySlotColor { get; }
        public string TrayDecoration { get; }
        public bool TrayGlow { get; }
        public IReadOnlyList<PackIconEntry> Icons { get; }
        public string BackgroundImage { get; }
        /// <summary>Частицы или null.</summary>
        public PackParticles Particles { get; }
        public string MusicFile { get; }
        public double MusicVolume { get; }
        /// <summary>Свои звуки: ключ — tap/burn/win/lose/combo, значение — путь.</summary>
        public IReadOnlyDictionary<string, string> Sfx { get; }
        public IReadOnlyList<string> Illustrations { get; }

        public PackManifest(int schemaVersion, string id, int revision, string titleRu, PackPalette palette,
            RgbColor tileFace, RgbColor? tileEdge, bool tileGlow,
            RgbColor trayColor, RgbColor traySlotColor, string trayDecoration, bool trayGlow,
            IReadOnlyList<PackIconEntry> icons, string backgroundImage, PackParticles particles,
            string musicFile, double musicVolume, IReadOnlyDictionary<string, string> sfx, IReadOnlyList<string> illustrations)
        {
            SchemaVersion = schemaVersion;
            Id = id;
            Revision = revision;
            TitleRu = titleRu;
            Palette = palette;
            TileFace = tileFace;
            TileEdge = tileEdge;
            TileGlow = tileGlow;
            TrayColor = trayColor;
            TraySlotColor = traySlotColor;
            TrayDecoration = trayDecoration;
            TrayGlow = trayGlow;
            Icons = icons;
            BackgroundImage = backgroundImage;
            Particles = particles;
            MusicFile = musicFile;
            MusicVolume = musicVolume;
            Sfx = sfx;
            Illustrations = illustrations;
        }

        /// <summary>Ёмкость оттенков: Σ min(2, размер группы) (§5.1).</summary>
        public int HueCapacity => ComputeHueCapacity(Icons);

        public static int ComputeHueCapacity(IReadOnlyList<PackIconEntry> icons)
        {
            var groups = new Dictionary<string, int>();
            for (int i = 0; i < icons.Count; i++)
            {
                groups.TryGetValue(icons[i].Hue ?? "", out int c);
                groups[icons[i].Hue ?? ""] = c + 1;
            }
            int capacity = 0;
            foreach (var pair in groups) capacity += Math.Min(MaxPerHue, pair.Value);
            return capacity;
        }

        /// <summary>Иконки для сопоставления видов в Core (§4.2), в порядке манифеста.</summary>
        public PackIcon[] ToPackIcons()
        {
            var result = new PackIcon[Icons.Count];
            for (int i = 0; i < result.Length; i++) result[i] = new PackIcon(Icons[i].Id, Icons[i].Hue);
            return result;
        }
    }
}
