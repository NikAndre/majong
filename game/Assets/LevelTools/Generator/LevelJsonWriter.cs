using System.Globalization;
using System.Text;

namespace TileMatch.LevelTools.Generator
{
    /// <summary>
    /// Запись уровня в файл по §1: отступ 2 пробела, одна плитка на строку, канонический порядок (§3.3),
    /// $schema для уровней в game/Assets/Levels/&lt;папка&gt;/.
    /// </summary>
    public static class LevelJsonWriter
    {
        public const string SchemaPath = "../../../../docs/specs/level.schema.json";

        public static string Write(GenLevel level, int revision)
        {
            level.Normalize();
            var sb = new StringBuilder(8192);
            sb.Append("{\n");
            Line(sb, "$schema", Str(SchemaPath));
            Line(sb, "schemaVersion", "1");
            Line(sb, "id", Str(level.Id));
            Line(sb, "revision", I(revision));
            Line(sb, "number", I(level.Number));
            Line(sb, "difficulty", Str(level.Difficulty));
            if (level.CannotLose) Line(sb, "cannotLose", "true");
            if (level.TutorialTopic != null)
            {
                var t = new StringBuilder();
                t.Append("{ \"topic\": ").Append(Str(level.TutorialTopic));
                if (level.TutorialSteps.Count > 0)
                {
                    t.Append(", \"steps\": [");
                    for (int i = 0; i < level.TutorialSteps.Count; i++)
                    {
                        if (i > 0) t.Append(", ");
                        int index = level.Tiles.IndexOf(level.TutorialSteps[i]);
                        t.Append("{ \"tile\": ").Append(I(index)).Append(" }");
                    }
                    t.Append(']');
                }
                t.Append(" }");
                Line(sb, "tutorial", t.ToString());
            }
            Line(sb, "goal", "{ \"type\": \"clearBoard\" }");
            Line(sb, "kinds", "{ \"count\": " + I(level.KindCount) + ", \"seed\": " +
                              level.KindSeed.ToString(CultureInfo.InvariantCulture) + " }");
            if (!level.ComboEnabled) Line(sb, "combo", "{ \"enabled\": false }");
            sb.Append("  \"tiles\": [\n");
            for (int i = 0; i < level.Tiles.Count; i++)
            {
                GenTile t = level.Tiles[i];
                sb.Append("    { \"x\": ").Append(I(t.X)).Append(", \"y\": ").Append(I(t.Y))
                    .Append(", \"z\": ").Append(I(t.Z)).Append(", \"kind\": ").Append(I(t.Kind)).Append(" }");
                sb.Append(i + 1 < level.Tiles.Count ? ",\n" : "\n");
            }
            sb.Append("  ],\n");
            sb.Append("  \"editor\": {\n");
            sb.Append("    \"generator\": { \"name\": ").Append(Str(level.GeneratorName ?? "manual"))
                .Append(", \"seed\": ").Append(level.GeneratorSeed.ToString(CultureInfo.InvariantCulture));
            if (!string.IsNullOrEmpty(level.GeneratorParams)) sb.Append(", \"params\": ").Append(Str(level.GeneratorParams));
            sb.Append(" }");
            if (!string.IsNullOrEmpty(level.Silhouette)) sb.Append(",\n    \"silhouette\": ").Append(Str(level.Silhouette));
            if (!string.IsNullOrEmpty(level.Notes)) sb.Append(",\n    \"notes\": ").Append(Str(level.Notes));
            sb.Append("\n  }\n}\n");
            return sb.ToString();
        }

        private static void Line(StringBuilder sb, string key, string value) =>
            sb.Append("  ").Append(Str(key)).Append(": ").Append(value).Append(",\n");

        private static string I(int v) => v.ToString(CultureInfo.InvariantCulture);

        private static string Str(string s) => "\"" + s.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";
    }
}
