using System;
using System.Collections.Generic;
using TileMatch.Core.Json;

namespace TileMatch.Core.Packs
{
    /// <summary>
    /// Разбор и проверка pack.json по docs/specs/pack-manifest.md v1, §2–§5 и §6.1 пп. 1–5, 9; предупреждения §6.2 пп. 12–13.
    /// Проверки файлов (существуют ли, размеры, альфа) делает импортёр в редакторе. Незнакомое поле — ошибка (§2).
    /// Не горячий путь.
    /// </summary>
    public static class PackManifestParser
    {
        public static readonly string[] ParticlePresets = { "snowfall", "petals", "rain", "sparkles", "dust" };
        public static readonly string[] SfxKeys = { "tap", "burn", "win", "lose", "combo" };
        public const int MaxIllustrations = 16;
        public const int LargeHueGroup = 4;
        public const double MinPaletteContrast = 4.5;

        /// <summary>Разобрать манифест. Возвращает null, если есть хоть одна ошибка; предупреждения не мешают.</summary>
        public static PackManifest Parse(string json, List<PackIssue> issues)
        {
            int errorsBefore = CountErrors(issues);
            if (!JsonParser.TryParse(json, out JsonNode root, out string error))
            {
                issues.Add(new PackIssue(PackIssueCode.MalformedJson, true, "", error));
                return null;
            }
            var c = new Ctx(issues);
            if (root.Kind != JsonKind.Object)
            {
                c.Error(PackIssueCode.WrongType, "", "корень манифеста должен быть объектом");
                return null;
            }
            c.Known(root, "", "$schema", "schemaVersion", "id", "revision", "title", "palette", "tile", "tray", "icons",
                "background", "music", "sfx", "illustrations");

            int schemaVersion = c.Int(root, "schemaVersion", "schemaVersion", true, 1, int.MaxValue, 0);
            if (schemaVersion > PackManifest.MaxSupportedSchemaVersion)
            {
                c.Error(PackIssueCode.UnsupportedSchemaVersion, "schemaVersion",
                    $"schemaVersion {schemaVersion} новее поддерживаемой {PackManifest.MaxSupportedSchemaVersion}");
                return null;
            }

            string id = c.String(root, "id", "id", true);
            if (id != null && !IsPackId(id)) c.Error(PackIssueCode.BadPattern, "id", "id не соответствует ^[A-Z][A-Za-z0-9]{1,31}$");
            int revision = c.Int(root, "revision", "revision", true, 1, int.MaxValue, 1);

            string title = null;
            JsonNode titleNode = c.Object(root, "title", "title", true);
            if (titleNode != null)
            {
                // Другие языки — новые ключи без новой schemaVersion (§2), поэтому незнакомые ключи здесь допустимы,
                // если это код языка из двух букв.
                foreach (var m in titleNode.Members)
                {
                    if (m.Key.Length != 2 || !IsLower(m.Key[0]) || !IsLower(m.Key[1]))
                        c.Error(PackIssueCode.UnknownField, "title." + m.Key, "ключ title — код языка из двух латинских букв");
                }
                title = c.String(titleNode, "ru", "title.ru", true);
                if (title != null && (title.Length < 1 || title.Length > 24))
                    c.Error(PackIssueCode.OutOfRange, "title.ru", "название — от 1 до 24 символов");
            }

            PackPalette palette = null;
            JsonNode pal = c.Object(root, "palette", "palette", true);
            if (pal != null)
            {
                c.Known(pal, "palette", "primary", "secondary", "accent", "light", "dark");
                palette = new PackPalette(c.Color(pal, "primary", "palette.primary", true), c.Color(pal, "secondary", "palette.secondary", true),
                    c.Color(pal, "accent", "palette.accent", true), c.Color(pal, "light", "palette.light", true),
                    c.Color(pal, "dark", "palette.dark", true));
                double contrast = RgbColor.Contrast(palette.Light, palette.Dark);
                if (contrast < MinPaletteContrast)
                    c.Warn(PackIssueCode.LowContrast, "palette", $"контраст light/dark {contrast:F1}:1 меньше 4,5:1");
            }

            var tileFace = new RgbColor(0xFF, 0xF8, 0xE8);
            RgbColor? tileEdge = null;
            bool tileGlow = false;
            JsonNode tile = c.Object(root, "tile", "tile", false);
            if (tile != null)
            {
                c.Known(tile, "tile", "face", "edge", "glow");
                if (tile.Get("face") != null) tileFace = c.Color(tile, "face", "tile.face", true);
                if (tile.Get("edge") != null) tileEdge = c.Color(tile, "edge", "tile.edge", true);
                tileGlow = c.Bool(tile, "glow", "tile.glow", false);
            }

            RgbColor trayColor = default, traySlot = default;
            string trayDecoration = null;
            bool trayGlow = false;
            JsonNode tray = c.Object(root, "tray", "tray", true);
            if (tray != null)
            {
                c.Known(tray, "tray", "color", "slotColor", "decoration", "glow");
                trayColor = c.Color(tray, "color", "tray.color", true);
                traySlot = tray.Get("slotColor") != null ? c.Color(tray, "slotColor", "tray.slotColor", true) : Lighten(trayColor, 0.15);
                trayDecoration = c.PathField(tray, "decoration", "tray.decoration", false);
                trayGlow = c.Bool(tray, "glow", "tray.glow", false);
            }

            List<PackIconEntry> icons = ParseIcons(c, root.Get("icons"));

            string backgroundImage = null;
            PackParticles particles = null;
            JsonNode bg = c.Object(root, "background", "background", true);
            if (bg != null)
            {
                c.Known(bg, "background", "image", "particles");
                backgroundImage = c.PathField(bg, "image", "background.image", true);
                JsonNode p = c.Object(bg, "particles", "background.particles", false);
                if (p != null)
                {
                    c.Known(p, "background.particles", "preset", "color", "density", "texture");
                    string preset = c.String(p, "preset", "background.particles.preset", true);
                    if (preset != null && Array.IndexOf(ParticlePresets, preset) < 0)
                        c.Error(PackIssueCode.UnknownParticlePreset, "background.particles.preset",
                            $"пресет {preset} не известен движку; есть: {string.Join(", ", ParticlePresets)}");
                    RgbColor color = p.Get("color") != null ? c.Color(p, "color", "background.particles.color", true)
                        : palette?.Light ?? new RgbColor(255, 255, 255);
                    double density = c.Number(p, "density", "background.particles.density", false, 0.1, 2.0, 1.0);
                    string texture = c.PathField(p, "texture", "background.particles.texture", false);
                    particles = new PackParticles(preset, color, density, texture);
                }
            }

            string musicFile = null;
            double musicVolume = 0.7;
            JsonNode music = c.Object(root, "music", "music", false);
            if (music != null)
            {
                c.Known(music, "music", "file", "volume");
                musicFile = c.PathField(music, "file", "music.file", true);
                musicVolume = c.Number(music, "volume", "music.volume", false, 0.0, 1.0, 0.7);
            }

            var sfx = new Dictionary<string, string>();
            JsonNode sfxNode = c.Object(root, "sfx", "sfx", false);
            if (sfxNode != null)
            {
                c.Known(sfxNode, "sfx", SfxKeys);
                foreach (string key in SfxKeys)
                {
                    string path = c.PathField(sfxNode, key, "sfx." + key, false);
                    if (path != null) sfx[key] = path;
                }
            }

            var illustrations = new List<string>();
            JsonNode ill = root.Get("illustrations");
            if (ill != null)
            {
                if (ill.Kind != JsonKind.Array || ill.Count > MaxIllustrations)
                {
                    c.Error(PackIssueCode.WrongType, "illustrations", $"illustrations — массив из 0..{MaxIllustrations}");
                }
                else
                {
                    for (int i = 0; i < ill.Items.Count; i++)
                    {
                        string path = $"illustrations[{i}]";
                        JsonNode item = ill.Items[i];
                        if (item.Kind != JsonKind.Object)
                        {
                            c.Error(PackIssueCode.WrongType, path, "элемент — объект { \"file\": ... }");
                            continue;
                        }
                        c.Known(item, path, "file");
                        string file = c.PathField(item, "file", path + ".file", true);
                        if (file != null) illustrations.Add(file);
                    }
                }
            }

            if (CountErrors(issues) > errorsBefore) return null;
            return new PackManifest(schemaVersion, id, revision, title, palette, tileFace, tileEdge, tileGlow,
                trayColor, traySlot, trayDecoration, trayGlow, icons, backgroundImage, particles,
                musicFile, musicVolume, sfx, illustrations);
        }

        private static List<PackIconEntry> ParseIcons(Ctx c, JsonNode node)
        {
            var icons = new List<PackIconEntry>();
            if (node == null)
            {
                c.Error(PackIssueCode.MissingField, "icons", "нет icons");
                return icons;
            }
            if (node.Kind != JsonKind.Array)
            {
                c.Error(PackIssueCode.WrongType, "icons", "icons должен быть массивом");
                return icons;
            }
            if (node.Count != PackManifest.RequiredIconCount)
                c.Error(PackIssueCode.IconCount, "icons", $"иконок {node.Count}, нужно ровно {PackManifest.RequiredIconCount}");

            var ids = new HashSet<string>();
            var files = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < node.Items.Count; i++)
            {
                string path = $"icons[{i}]";
                JsonNode it = node.Items[i];
                if (it.Kind != JsonKind.Object)
                {
                    c.Error(PackIssueCode.WrongType, path, "иконка — объект { id, hue, file? }");
                    continue;
                }
                c.Known(it, path, "id", "hue", "file");
                string id = c.String(it, "id", path + ".id", true);
                string hue = c.String(it, "hue", path + ".hue", true);
                if (id != null && !IsSnake(id, 48)) c.Error(PackIssueCode.BadPattern, path + ".id", "id не соответствует ^[a-z][a-z0-9_]{0,47}$");
                if (hue != null && !IsSnake(hue, 24)) c.Error(PackIssueCode.BadPattern, path + ".hue", "hue не соответствует ^[a-z][a-z0-9_]{0,23}$");
                string file = it.Get("file") != null ? c.PathField(it, "file", path + ".file", true) : (id != null ? "Icons/" + id + ".png" : null);
                if (id != null && !ids.Add(id)) c.Error(PackIssueCode.DuplicateIconId, path + ".id", $"id {id} уже есть");
                if (file != null && !files.Add(file)) c.Error(PackIssueCode.DuplicateIconFile, path + ".file", $"файл {file} уже занят другой иконкой");
                icons.Add(new PackIconEntry(id, hue, file));
            }

            // §5: ёмкость оттенков и крупные группы.
            int capacity = PackManifest.ComputeHueCapacity(icons);
            if (capacity < PackManifest.RequiredHueCapacity)
                c.Error(PackIssueCode.HueCapacity, "icons",
                    $"ёмкость оттенков {capacity} < {PackManifest.RequiredHueCapacity}: уровень из 15 видов нарушит «≤ 2 на оттенок» (нужно ≥ 8 групп по 2+)");
            var groups = new Dictionary<string, int>();
            foreach (PackIconEntry icon in icons)
            {
                if (icon.Hue == null) continue;
                groups.TryGetValue(icon.Hue, out int n);
                groups[icon.Hue] = n + 1;
            }
            foreach (var g in groups)
            {
                if (g.Value > LargeHueGroup)
                    c.Warn(PackIssueCode.LargeHueGroup, "icons", $"в группе {g.Key} {g.Value} иконок (> {LargeHueGroup}): в уровнях они будут выпадать реже");
            }
            return icons;
        }

        private static RgbColor Lighten(RgbColor c, double amount)
        {
            byte L(byte v) => (byte)Math.Min(255, Math.Round(v + (255 - v) * amount));
            return new RgbColor(L(c.R), L(c.G), L(c.B));
        }

        private static int CountErrors(List<PackIssue> issues)
        {
            int n = 0;
            foreach (PackIssue i in issues) if (i.IsError) n++;
            return n;
        }

        private static bool IsLower(char ch) => ch >= 'a' && ch <= 'z';
        private static bool IsUpper(char ch) => ch >= 'A' && ch <= 'Z';
        private static bool IsDigit(char ch) => ch >= '0' && ch <= '9';

        /// <summary>^[A-Z][A-Za-z0-9]{1,31}$ — без Regex (P2-12 QA).</summary>
        public static bool IsPackId(string s)
        {
            if (s.Length < 2 || s.Length > 32 || !IsUpper(s[0])) return false;
            for (int i = 1; i < s.Length; i++)
                if (!IsLower(s[i]) && !IsUpper(s[i]) && !IsDigit(s[i])) return false;
            return true;
        }

        /// <summary>^[a-z][a-z0-9_]{0,max-1}$.</summary>
        public static bool IsSnake(string s, int max)
        {
            if (s.Length < 1 || s.Length > max || !IsLower(s[0])) return false;
            for (int i = 1; i < s.Length; i++)
                if (!IsLower(s[i]) && !IsDigit(s[i]) && s[i] != '_') return false;
            return true;
        }

        /// <summary>Относительный путь внутри папки пака: через «/», без «..», без корня и диска.</summary>
        public static bool IsSafeRelativePath(string p)
        {
            if (string.IsNullOrEmpty(p) || p.StartsWith("/") || p.Contains("\\") || p.Contains(":")) return false;
            foreach (string part in p.Split('/'))
                if (part.Length == 0 || part == "." || part == "..") return false;
            return true;
        }

        private sealed class Ctx
        {
            private readonly List<PackIssue> _issues;
            public Ctx(List<PackIssue> issues) => _issues = issues;

            public void Error(PackIssueCode code, string path, string message) => _issues.Add(new PackIssue(code, true, path, message));
            public void Warn(PackIssueCode code, string path, string message) => _issues.Add(new PackIssue(code, false, path, message));

            public void Known(JsonNode obj, string path, params string[] known)
            {
                foreach (var m in obj.Members)
                {
                    if (Array.IndexOf(known, m.Key) < 0)
                        Error(PackIssueCode.UnknownField, path.Length == 0 ? m.Key : path + "." + m.Key, $"незнакомое поле {m.Key} (опечатка?)");
                }
            }

            public JsonNode Object(JsonNode obj, string key, string path, bool required)
            {
                JsonNode n = obj.Get(key);
                if (n == null)
                {
                    if (required) Error(PackIssueCode.MissingField, path, $"нет поля {key}");
                    return null;
                }
                if (n.Kind != JsonKind.Object)
                {
                    Error(PackIssueCode.WrongType, path, $"{key} должен быть объектом");
                    return null;
                }
                return n;
            }

            public string String(JsonNode obj, string key, string path, bool required)
            {
                JsonNode n = obj.Get(key);
                if (n == null)
                {
                    if (required) Error(PackIssueCode.MissingField, path, $"нет поля {key}");
                    return null;
                }
                if (n.Kind != JsonKind.String)
                {
                    Error(PackIssueCode.WrongType, path, $"{key} должен быть строкой");
                    return null;
                }
                return n.StringValue;
            }

            public int Int(JsonNode obj, string key, string path, bool required, int min, int max, int fallback)
            {
                JsonNode n = obj.Get(key);
                if (n == null)
                {
                    if (required) Error(PackIssueCode.MissingField, path, $"нет поля {key}");
                    return fallback;
                }
                if (!n.IsInteger)
                {
                    Error(PackIssueCode.WrongType, path, $"{key} должен быть целым");
                    return fallback;
                }
                if (n.NumberValue < min || n.NumberValue > max)
                {
                    Error(PackIssueCode.OutOfRange, path, $"{key} вне {min}..{max}");
                    return fallback;
                }
                return (int)n.NumberValue;
            }

            public double Number(JsonNode obj, string key, string path, bool required, double min, double max, double fallback)
            {
                JsonNode n = obj.Get(key);
                if (n == null)
                {
                    if (required) Error(PackIssueCode.MissingField, path, $"нет поля {key}");
                    return fallback;
                }
                if (n.Kind != JsonKind.Number)
                {
                    Error(PackIssueCode.WrongType, path, $"{key} должен быть числом");
                    return fallback;
                }
                if (n.NumberValue < min || n.NumberValue > max)
                {
                    Error(PackIssueCode.OutOfRange, path, $"{key} вне {min}..{max}");
                    return fallback;
                }
                return n.NumberValue;
            }

            public bool Bool(JsonNode obj, string key, string path, bool fallback)
            {
                JsonNode n = obj.Get(key);
                if (n == null) return fallback;
                if (n.Kind != JsonKind.Bool)
                {
                    Error(PackIssueCode.WrongType, path, $"{key} должен быть true или false");
                    return fallback;
                }
                return n.BoolValue;
            }

            public RgbColor Color(JsonNode obj, string key, string path, bool required)
            {
                string s = String(obj, key, path, required);
                if (s == null) return default;
                if (s.Length != 7 || s[0] != '#' || !TryHex(s, 1, out byte r) || !TryHex(s, 3, out byte g) || !TryHex(s, 5, out byte b))
                {
                    Error(PackIssueCode.BadColor, path, $"цвет {s} — нужен #RRGGBB");
                    return default;
                }
                return new RgbColor(r, g, b);
            }

            public string PathField(JsonNode obj, string key, string path, bool required)
            {
                string s = String(obj, key, path, required);
                if (s == null) return null;
                if (!IsSafeRelativePath(s))
                {
                    Error(PackIssueCode.BadPath, path, $"путь {s}: относительный от папки пака, через /, без ..");
                    return null;
                }
                return s;
            }

            private static bool TryHex(string s, int at, out byte value)
            {
                int hi = Hex(s[at]), lo = Hex(s[at + 1]);
                value = (byte)(hi * 16 + lo);
                return hi >= 0 && lo >= 0;
            }

            private static int Hex(char ch)
            {
                if (ch >= '0' && ch <= '9') return ch - '0';
                if (ch >= 'a' && ch <= 'f') return ch - 'a' + 10;
                if (ch >= 'A' && ch <= 'F') return ch - 'A' + 10;
                return -1;
            }
        }
    }
}
