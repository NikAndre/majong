using System.Collections.Generic;

namespace TileMatch.Core.Json
{
    /// <summary>Тип узла JSON.</summary>
    public enum JsonKind
    {
        Null,
        Bool,
        Number,
        String,
        Array,
        Object
    }

    /// <summary>
    /// Узел разобранного JSON. Нужен только при загрузке уровня (не горячий путь),
    /// поэтому дерево — обычные объекты и списки.
    /// </summary>
    public sealed class JsonNode
    {
        private readonly List<JsonNode> _items;
        private readonly List<KeyValuePair<string, JsonNode>> _members;

        public JsonKind Kind { get; }
        public bool BoolValue { get; }
        public double NumberValue { get; }
        public string StringValue { get; }

        private JsonNode(JsonKind kind, bool boolValue, double numberValue, string stringValue)
        {
            Kind = kind;
            BoolValue = boolValue;
            NumberValue = numberValue;
            StringValue = stringValue;
            if (kind == JsonKind.Array) _items = new List<JsonNode>();
            if (kind == JsonKind.Object) _members = new List<KeyValuePair<string, JsonNode>>();
        }

        internal static JsonNode CreateNull() => new JsonNode(JsonKind.Null, false, 0, null);
        internal static JsonNode CreateBool(bool value) => new JsonNode(JsonKind.Bool, value, 0, null);
        internal static JsonNode CreateNumber(double value) => new JsonNode(JsonKind.Number, false, value, null);
        internal static JsonNode CreateString(string value) => new JsonNode(JsonKind.String, false, 0, value);
        internal static JsonNode CreateArray() => new JsonNode(JsonKind.Array, false, 0, null);
        internal static JsonNode CreateObject() => new JsonNode(JsonKind.Object, false, 0, null);

        /// <summary>Элементы массива (пусто для не-массива).</summary>
        public IReadOnlyList<JsonNode> Items => (IReadOnlyList<JsonNode>)_items ?? System.Array.Empty<JsonNode>();

        /// <summary>Поля объекта в порядке файла (пусто для не-объекта).</summary>
        public IReadOnlyList<KeyValuePair<string, JsonNode>> Members =>
            (IReadOnlyList<KeyValuePair<string, JsonNode>>)_members ?? System.Array.Empty<KeyValuePair<string, JsonNode>>();

        public int Count => _items != null ? _items.Count : (_members != null ? _members.Count : 0);

        /// <summary>Поле объекта по имени или null.</summary>
        public JsonNode Get(string key)
        {
            if (_members == null) return null;
            for (int i = 0; i < _members.Count; i++)
            {
                if (_members[i].Key == key) return _members[i].Value;
            }
            return null;
        }

        public bool IsInteger => Kind == JsonKind.Number && NumberValue == System.Math.Floor(NumberValue)
                                 && !double.IsInfinity(NumberValue);

        internal void AddItem(JsonNode node) => _items.Add(node);

        internal bool TryAddMember(string key, JsonNode value)
        {
            for (int i = 0; i < _members.Count; i++)
            {
                if (_members[i].Key == key) return false;
            }
            _members.Add(new KeyValuePair<string, JsonNode>(key, value));
            return true;
        }
    }
}
