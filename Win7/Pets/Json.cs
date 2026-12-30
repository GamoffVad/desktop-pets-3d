using System.IO;
using System.Globalization;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Newtonsoft.Json.Converters;
using System.Text.Json.Serialization;

namespace System.Text.Json.Serialization
{
    internal enum JsonIgnoreCondition { Never, WhenWritingNull, WhenWritingDefault }
    internal sealed class JsonStringEnumConverter : StringEnumConverter { }
}

namespace System.Text.Json
{
    internal sealed class JsonSerializerOptions
    {
        public bool WriteIndented { get; set; }
        public JsonIgnoreCondition DefaultIgnoreCondition { get; set; }
        public List<JsonConverter> Converters { get; } = new();
    }

    internal static class JsonSerializer
    {
        private static JsonSerializerSettings Settings(JsonSerializerOptions? options) => new()
        {
            Formatting = options?.WriteIndented == true ? Formatting.Indented : Formatting.None,
            NullValueHandling = options?.DefaultIgnoreCondition == JsonIgnoreCondition.WhenWritingNull ? NullValueHandling.Ignore : NullValueHandling.Include,
            DefaultValueHandling = options?.DefaultIgnoreCondition == JsonIgnoreCondition.WhenWritingDefault ? DefaultValueHandling.Ignore : DefaultValueHandling.Include,
            DateTimeZoneHandling = DateTimeZoneHandling.RoundtripKind,
            ObjectCreationHandling = ObjectCreationHandling.Replace,
            MaxDepth = 64,
            TypeNameHandling = TypeNameHandling.None,
            MetadataPropertyHandling = MetadataPropertyHandling.Ignore,
            Converters = options?.Converters ?? new List<JsonConverter>()
        };
        public static string Serialize<T>(T value, JsonSerializerOptions? options = null) =>
            JsonConvert.SerializeObject(value, Settings(options));
        public static void Serialize<T>(Stream stream, T value, JsonSerializerOptions? options = null)
        {
            var bytes = Encoding.UTF8.GetBytes(Serialize(value, options));
            stream.Write(bytes, 0, bytes.Length);
        }
        public static T? Deserialize<T>(string text, JsonSerializerOptions? options = null) =>
            JsonConvert.DeserializeObject<T>(text, Settings(options));
    }

    internal enum JsonValueKind { Undefined, Object, Array, String, Number, True, False, Null }
    internal enum JsonCommentHandling { Disallow, Skip }
    internal sealed class JsonDocumentOptions
    {
        public int MaxDepth { get; set; } = 64;
        public bool AllowTrailingCommas { get; set; }
        public JsonCommentHandling CommentHandling { get; set; }
    }

    internal sealed class JsonDocument : IDisposable
    {
        public JsonElement RootElement { get; }
        private JsonDocument(JToken root) { RootElement = new JsonElement(root); }
        public static JsonDocument Parse(byte[] bytes, JsonDocumentOptions? options = null) =>
            Parse(new UTF8Encoding(false, true).GetString(bytes), options);
        public static JsonDocument Parse(string text, JsonDocumentOptions? options = null)
        {
            using var reader = new JsonTextReader(new StringReader(text.TrimStart('\uFEFF')))
                { MaxDepth = options?.MaxDepth ?? 64, DateParseHandling = DateParseHandling.None };
            var node = JToken.ReadFrom(reader);
            while (reader.Read()) if (reader.TokenType != JsonToken.Comment)
                throw new JsonException("Лишние данные в JSON.");
            return new JsonDocument(node);
        }
        public void Dispose() { }
    }

    internal readonly struct JsonElement
    {
        private readonly JToken? token;
        public JsonElement(JToken? value) { token = value; }
        public JsonElement Clone() => this;
        public JsonValueKind ValueKind => token?.Type switch
        {
            JTokenType.Object => JsonValueKind.Object,
            JTokenType.Array => JsonValueKind.Array,
            JTokenType.String => JsonValueKind.String,
            JTokenType.Integer or JTokenType.Float => JsonValueKind.Number,
            JTokenType.Boolean => (bool)token ? JsonValueKind.True : JsonValueKind.False,
            JTokenType.Null => JsonValueKind.Null,
            _ => JsonValueKind.Undefined
        };
        public JsonElement this[int index] => new(token![index]);
        public bool TryGetProperty(string name, out JsonElement value)
        {
            var child = (token as JObject)?[name]; value = new(child);
            return child != null;
        }
        public JsonElement GetProperty(string name) => TryGetProperty(name, out var item) ? item : throw new JsonException(name);
        public IEnumerable<JsonElement> EnumerateArray() =>
            token is JArray list ? list.Select(p => new JsonElement(p)) : throw new JsonException("Ожидался массив.");
        public IEnumerable<(string Name, JsonElement Value)> EnumerateObject() =>
            token is JObject obj ? obj.Properties().Select(p => (p.Name, new JsonElement(p.Value))) : throw new JsonException("Ожидался объект.");
        public int GetArrayLength() => ((JArray)token!).Count;
        public int GetInt32() => (int)token!;
        public uint GetUInt32() => (uint)token!;
        public float GetSingle() => (float)token!;
        public string? GetString() => (string?)token;
        public bool GetBoolean() => (bool)token!;
        public bool TryGetDouble(out double n)
        {
            n = 0;
            return ValueKind == JsonValueKind.Number && double.TryParse(token!.ToString(Formatting.None),
                NumberStyles.Float, CultureInfo.InvariantCulture, out n);
        }
        public bool TryGetSingle(out float f) { bool ok = TryGetDouble(out var d); f = (float)d; return ok; }
        public bool TryGetInt32(out int n)
        {
            n = 0;
            return token?.Type == JTokenType.Integer && int.TryParse(token.ToString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out n);
        }
    }
}
