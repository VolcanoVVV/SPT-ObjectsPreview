using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Newtonsoft.Json;
#if IL2CPP
using SPTushonka.Common.Http;
#else
using SPT.Common.Http;
#endif

namespace ObjectsPreview.Integrations
{
    internal sealed class ServerZoneMetadata
    {
        [JsonProperty("id")]
        internal string Id { get; set; }

        [JsonProperty("map")]
        internal string Map { get; set; }

        [JsonProperty("position")]
        internal ServerTransformMetadata Position { get; set; }

        [JsonProperty("rotation")]
        internal ServerTransformMetadata Rotation { get; set; }

        [JsonProperty("scale")]
        internal ServerTransformMetadata Scale { get; set; }

        [JsonProperty("groups")]
        internal List<ServerZoneBoxMetadata> Groups { get; set; }

        [JsonProperty("objectiveIds")]
        internal List<string> ObjectiveIds { get; set; }
    }

    internal sealed class ServerZoneBoxMetadata
    {
        [JsonProperty("position")]
        internal ServerTransformMetadata Position { get; set; }

        [JsonProperty("rotation")]
        internal ServerTransformMetadata Rotation { get; set; }

        [JsonProperty("scale")]
        internal ServerTransformMetadata Scale { get; set; }
    }

    internal sealed class ServerTransformMetadata
    {
        [JsonProperty("x")]
        internal double X { get; set; }

        [JsonProperty("y")]
        internal double Y { get; set; }

        [JsonProperty("z")]
        internal double Z { get; set; }

        [JsonProperty("w")]
        internal double W { get; set; }
    }

    internal static class ServerMetadataProvider
    {
        private const string MetadataRoute = "/objects-preview/metadata";
        private const int SupportedSchemaVersion = 1;

        private static readonly object Gate = new object();
        private static Dictionary<string, List<string>> _mapsByQuest =
            new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        private static List<ServerZoneMetadata> _zones = new List<ServerZoneMetadata>();
        private static bool _started;
        private static bool _loading;
        private static bool _loaded;
        private static bool _refreshRequested;
        private static int _revision;
        private static int _generation;
        private static int _failedAttempts;
        private static DateTime _nextAttemptUtc;

        internal static int Revision
        {
            get
            {
                lock (Gate)
                {
                    return _revision;
                }
            }
        }

        internal static void BeginLoad()
        {
            lock (Gate)
            {
                if (_started)
                {
                    return;
                }
                _started = true;
                _loading = false;
                _loaded = false;
                _failedAttempts = 0;
                _nextAttemptUtc = DateTime.UtcNow.AddSeconds(5);
            }
        }

        internal static void Tick()
        {
            int generation;
            lock (Gate)
            {
                if (!_started || _loaded || _loading || DateTime.UtcNow < _nextAttemptUtc)
                {
                    return;
                }

                // BepInEx Awake runs before the SPT HTTP client is ready. The Host
                // compatibility field is not populated on every SPT 4.1 path, so
                // it must not be used as the readiness gate.
                if (RequestHandler.HttpClient == null)
                {
                    return;
                }

                _loading = true;
                generation = _generation;
            }

            LoadAsync(generation);
        }

        internal static void Shutdown()
        {
            lock (Gate)
            {
                _generation++;
                _started = false;
                _loading = false;
                _loaded = false;
                _refreshRequested = false;
                _failedAttempts = 0;
                _nextAttemptUtc = DateTime.MinValue;
                _mapsByQuest = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
                _zones = new List<ServerZoneMetadata>();
                _revision++;
            }
        }

        internal static bool ConsumeRefreshRequest()
        {
            lock (Gate)
            {
                bool requested = _refreshRequested;
                _refreshRequested = false;
                return requested;
            }
        }

        internal static void AddQuestMaps(string questId, List<string> output)
        {
            if (string.IsNullOrEmpty(questId) || output == null)
            {
                return;
            }

            lock (Gate)
            {
                if (!_mapsByQuest.TryGetValue(questId, out List<string> maps))
                {
                    return;
                }
                for (int i = 0; i < maps.Count; i++)
                {
                    if (!ContainsIgnoreCase(output, maps[i]))
                    {
                        output.Add(maps[i]);
                    }
                }
            }
        }

        internal static bool TryGetZonesAfter(
            int knownRevision,
            out int revision,
            out List<ServerZoneMetadata> zones)
        {
            lock (Gate)
            {
                revision = _revision;
                if (knownRevision == _revision)
                {
                    zones = null;
                    return false;
                }

                zones = new List<ServerZoneMetadata>(_zones);
                return true;
            }
        }

        private static async void LoadAsync(int generation)
        {
            try
            {
                // SPT responses may be Zlib-compressed. GetJsonAsync applies SPT's
                // decompression and status handling before decoding UTF-8 JSON;
                // reading HttpResponseMessage.Content directly does not.
                string json = await RequestHandler.GetJsonAsync(MetadataRoute);
                if (!ApplyJsonGeneration(json, generation))
                {
                    ScheduleRetry(generation);
                }
            }
            catch (Exception ex)
            {
                // The server component is optional. A missing endpoint, an older
                // server, or a transient startup race must never disable the client.
                bool firstFailure;
                lock (Gate)
                {
                    firstFailure = generation == _generation && _failedAttempts == 0;
                }
                if (firstFailure)
                {
                    ObjectsPreviewPlugin.LogWarning(
                        "ObjectsPreview.Server metadata could not be read; client fallbacks remain active: " +
                        ex.Message);
                }
                else
                {
                    ObjectsPreviewPlugin.LogDebug(
                        "ObjectsPreview.Server metadata retry failed: " + ex.Message);
                }
                ScheduleRetry(generation);
            }
            finally
            {
                lock (Gate)
                {
                    if (generation == _generation)
                    {
                        _loading = false;
                    }
                }
            }
        }

        private static void ScheduleRetry(int generation)
        {
            lock (Gate)
            {
                if (generation != _generation || !_started)
                {
                    return;
                }

                _failedAttempts++;
                int delaySeconds = Math.Min(60, 3 * (1 << Math.Min(_failedAttempts - 1, 4)));
                _nextAttemptUtc = DateTime.UtcNow.AddSeconds(delaySeconds);
            }
        }

        internal static bool ApplyJson(string json)
        {
            return ApplyJsonGeneration(json, _generation);
        }

        private static bool ApplyJsonGeneration(string json, int generation)
        {
            ServerMetadataEnvelope envelope = JsonConvert.DeserializeObject<ServerMetadataEnvelope>(json);
            if (envelope == null || envelope.SchemaVersion != SupportedSchemaVersion)
            {
                ObjectsPreviewPlugin.LogWarning(
                    "ObjectsPreview.Server returned an unsupported metadata schema.");
                return false;
            }

            var mapsByQuest = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
            if (envelope.Quests != null)
            {
                for (int i = 0; i < envelope.Quests.Count; i++)
                {
                    ServerQuestMetadata quest = envelope.Quests[i];
                    if (quest == null || string.IsNullOrEmpty(quest.Id) || string.IsNullOrEmpty(quest.Map))
                    {
                        continue;
                    }
                    mapsByQuest[quest.Id] = new List<string> { quest.Map };
                }
            }

            List<ServerZoneMetadata> zones = envelope.Zones ?? new List<ServerZoneMetadata>();
            lock (Gate)
            {
                if (generation != _generation)
                {
                    return false;
                }
                _mapsByQuest = mapsByQuest;
                _zones = zones;
                _loaded = true;
                _failedAttempts = 0;
                _revision++;
                _refreshRequested = true;
                AreaGeometryProvider.RegisterZones(envelope.LocationZoneIds);
            }

            ObjectsPreviewPlugin.LogInfo(string.Format(
                "Loaded server metadata: quests={0}, zones={1}, component={2}, sources={3}",
                mapsByQuest.Count,
                zones.Count,
                envelope.ComponentVersion,
                FormatSources(envelope.Sources)));
            return true;
        }

        private static string FormatSources(List<ServerMetadataSource> sources)
        {
            if (sources == null || sources.Count == 0)
            {
                return "none";
            }

            var values = new List<string>();
            for (int i = 0; i < sources.Count; i++)
            {
                ServerMetadataSource source = sources[i];
                if (source != null && !string.IsNullOrEmpty(source.Name))
                {
                    values.Add(source.Name + ":" + source.Count);
                }
            }
            return values.Count == 0 ? "none" : string.Join(", ", values.ToArray());
        }

        private static bool ContainsIgnoreCase(List<string> values, string candidate)
        {
            for (int i = 0; i < values.Count; i++)
            {
                if (string.Equals(values[i], candidate, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            return false;
        }

        private sealed class ServerMetadataEnvelope
        {
            [JsonProperty("schemaVersion")]
            internal int SchemaVersion { get; set; }

            [JsonProperty("componentVersion")]
            internal string ComponentVersion { get; set; }

            [JsonProperty("quests")]
            internal List<ServerQuestMetadata> Quests { get; set; }

            [JsonProperty("locationZoneIds")]
            internal List<string> LocationZoneIds { get; set; }

            [JsonProperty("zones")]
            internal List<ServerZoneMetadata> Zones { get; set; }

            [JsonProperty("sources")]
            internal List<ServerMetadataSource> Sources { get; set; }
        }

        private sealed class ServerMetadataSource
        {
            [JsonProperty("name")]
            internal string Name { get; set; }

            [JsonProperty("count")]
            internal int Count { get; set; }
        }

        private sealed class ServerQuestMetadata
        {
            [JsonProperty("id")]
            internal string Id { get; set; }

            [JsonProperty("map")]
            internal string Map { get; set; }
        }
    }
}
