#if IL2CPP
global using JsonProperty = System.Text.Json.Serialization.JsonPropertyNameAttribute;
global using JsonIgnore = System.Text.Json.Serialization.JsonIgnoreAttribute;
global using JObject = System.Text.Json.Nodes.JsonObject;
global using JArray = System.Text.Json.Nodes.JsonArray;
using System.Text.Json;
using System.Text.Json.Serialization;
#else
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
#endif

namespace ObjectsPreview.Integrations
{
    // Never bind a managed DTO to the game's IL2CPP Newtonsoft.Json wrappers.
    internal static class PreviewJson
    {
#if IL2CPP
        private static readonly JsonSerializerOptions Options = new JsonSerializerOptions
        {
            ReadCommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true,
            PropertyNameCaseInsensitive = true,
            NumberHandling = JsonNumberHandling.AllowReadingFromString,
            WriteIndented = true
        };

        internal static T Read<T>(string json) => JsonSerializer.Deserialize<T>(json, Options);
        internal static string Write<T>(T value) => JsonSerializer.Serialize(value, Options);
#else
        internal static T Read<T>(string json) => JsonConvert.DeserializeObject<T>(json);
        internal static string Write<T>(T value) => JsonConvert.SerializeObject(value, Formatting.Indented);
#endif

        internal static string Value(JObject source, params string[] names)
        {
            foreach (string name in names)
            {
                var token = source[name];
#if !IL2CPP
                if (token?.Type == JTokenType.Null) continue;
#endif
                if (token != null) return token.ToString();
            }
            return null;
        }
    }
}
