using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using TileMatch.Core.Json;

namespace TileMatch.LevelTools.Validation
{
    /// <summary>
    /// Компактный вид уровня для сборки и удалённого конфига (§1, §11): без пробелов, без $schema и editor.
    /// Нужен для лимита размера (§12.2, п. 16) и хеша содержимого в levels.csv (§14).
    /// </summary>
    public static class CompactJson
    {
        public static string Write(JsonNode root)
        {
            var sb = new StringBuilder(4096);
            WriteNode(sb, root, true);
            return sb.ToString();
        }

        public static int Utf8Size(string compact) => Encoding.UTF8.GetByteCount(compact);

        /// <summary>Первые 16 hex-символов SHA-256 компактного вида.</summary>
        public static string ContentHash(string compact)
        {
            using (var sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(compact));
                var sb = new StringBuilder(16);
                for (int i = 0; i < 8; i++) sb.Append(hash[i].ToString("x2", CultureInfo.InvariantCulture));
                return sb.ToString();
            }
        }

        private static void WriteNode(StringBuilder sb, JsonNode node, bool isRoot)
        {
            switch (node.Kind)
            {
                case JsonKind.Null: sb.Append("null"); break;
                case JsonKind.Bool: sb.Append(node.BoolValue ? "true" : "false"); break;
                case JsonKind.Number:
                    if (node.IsInteger && System.Math.Abs(node.NumberValue) < 9e15)
                        sb.Append(((long)node.NumberValue).ToString(CultureInfo.InvariantCulture));
                    else
                        sb.Append(node.NumberValue.ToString("R", CultureInfo.InvariantCulture));
                    break;
                case JsonKind.String: WriteString(sb, node.StringValue); break;
                case JsonKind.Array:
                    sb.Append('[');
                    for (int i = 0; i < node.Items.Count; i++)
                    {
                        if (i > 0) sb.Append(',');
                        WriteNode(sb, node.Items[i], false);
                    }
                    sb.Append(']');
                    break;
                case JsonKind.Object:
                    sb.Append('{');
                    bool first = true;
                    for (int i = 0; i < node.Members.Count; i++)
                    {
                        string key = node.Members[i].Key;
                        if (isRoot && (key == "$schema" || key == "editor")) continue;
                        if (!first) sb.Append(',');
                        first = false;
                        WriteString(sb, key);
                        sb.Append(':');
                        WriteNode(sb, node.Members[i].Value, false);
                    }
                    sb.Append('}');
                    break;
            }
        }

        private static void WriteString(StringBuilder sb, string s)
        {
            sb.Append('"');
            foreach (char c in s)
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                        else sb.Append(c);
                        break;
                }
            }
            sb.Append('"');
        }
    }
}
