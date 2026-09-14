using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;
using ObjectsPreview.Models;
using UnityEngine;

namespace ObjectsPreview.Integrations
{
    internal static class CombatPortraitProvider
    {
        private const string DataDirectoryName = "data";
        private const string ManifestFileName = "combat_portraits.jsonc";

        private static readonly Dictionary<string, PortraitEntry> EntriesByRole =
            new Dictionary<string, PortraitEntry>(StringComparer.OrdinalIgnoreCase);

        private static readonly Dictionary<string, PortraitEntry> EntriesByTarget =
            new Dictionary<string, PortraitEntry>(StringComparer.OrdinalIgnoreCase);

        private static readonly Dictionary<string, Sprite> SpritesByPath =
            new Dictionary<string, Sprite>(StringComparer.OrdinalIgnoreCase);

        private static readonly List<PortraitEntry> AllEntries = new List<PortraitEntry>();

        private static readonly HashSet<string> ReportedMissingFiles =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        private static string _portraitDirectory;
        private static bool _loaded;

        internal static bool TryGetPortrait(
            CombatObjectivePreview combat,
            string variantSeed,
            out Sprite sprite,
            out string displayName)
        {
            sprite = null;
            displayName = string.Empty;
            if (combat == null)
            {
                return false;
            }

            EnsureLoaded();
            PortraitEntry entry = null;
            for (int i = 0; i < combat.SavageRoles.Count; i++)
            {
                if (EntriesByRole.TryGetValue(combat.SavageRoles[i], out entry))
                {
                    break;
                }
            }

            if (entry == null && !string.IsNullOrEmpty(combat.Target))
            {
                EntriesByTarget.TryGetValue(combat.Target, out entry);
            }

            List<string> imageCandidates = ResolveImageCandidates(entry, combat);
            if (imageCandidates.Count == 0)
            {
                return false;
            }

            displayName = entry.Name ?? string.Empty;
            int imageIndex = imageCandidates.Count == 1
                ? 0
                : (int)(StableHash(variantSeed) % (uint)imageCandidates.Count);
            return TryLoadPortrait(entry, imageCandidates[imageIndex], out sprite);
        }

        internal static bool TryGetRandomPortrait(
            Sprite previous,
            out Sprite sprite,
            out string displayName)
        {
            sprite = null;
            displayName = string.Empty;
            EnsureLoaded();
            if (AllEntries.Count == 0)
            {
                return false;
            }

            int entryStart = UnityEngine.Random.Range(0, AllEntries.Count);
            for (int entryOffset = 0; entryOffset < AllEntries.Count; entryOffset++)
            {
                PortraitEntry entry = AllEntries[(entryStart + entryOffset) % AllEntries.Count];
                List<string> candidates = ResolveImageCandidates(entry, null);
                if (candidates.Count == 0)
                {
                    continue;
                }

                int imageStart = UnityEngine.Random.Range(0, candidates.Count);
                for (int imageOffset = 0; imageOffset < candidates.Count; imageOffset++)
                {
                    if (TryLoadPortrait(
                        entry,
                        candidates[(imageStart + imageOffset) % candidates.Count],
                        out Sprite candidate) &&
                        candidate != null && candidate != previous)
                    {
                        sprite = candidate;
                        displayName = entry.Name ?? string.Empty;
                        return true;
                    }
                }
            }
            return false;
        }

        private static bool TryLoadPortrait(
            PortraitEntry entry,
            string imageName,
            out Sprite sprite)
        {
            sprite = null;
            if (entry == null || string.IsNullOrEmpty(imageName) || string.IsNullOrEmpty(_portraitDirectory))
            {
                return false;
            }

            string path = Path.Combine(_portraitDirectory, imageName);
            if (SpritesByPath.TryGetValue(path, out sprite) && sprite != null)
            {
                return true;
            }

            if (!File.Exists(path))
            {
                if (ReportedMissingFiles.Add(path))
                {
                    ObjectsPreviewPlugin.LogWarning("Combat portrait file was not found: " + path);
                }
                return false;
            }

            try
            {
                byte[] bytes = File.ReadAllBytes(path);
                var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                texture.name = "ObjectsPreview.PortraitTexture." + entry.Key;
                texture.wrapMode = TextureWrapMode.Clamp;
                texture.filterMode = FilterMode.Bilinear;
                if (!texture.LoadImage(bytes, false))
                {
                    UnityEngine.Object.Destroy(texture);
                    return false;
                }

                sprite = Sprite.Create(
                    texture,
                    new Rect(0f, 0f, texture.width, texture.height),
                    new Vector2(0.5f, 0.5f),
                    100f);
                sprite.name = "ObjectsPreview.Portrait." + entry.Key;
                SpritesByPath[path] = sprite;
                return true;
            }
            catch (Exception ex)
            {
                ObjectsPreviewPlugin.LogWarning("Unable to load combat portrait " + path + ": " + ex.Message);
                return false;
            }
        }

        internal static string GetDisplayName(string roleOrTarget)
        {
            if (string.Equals(roleOrTarget, "Any", StringComparison.OrdinalIgnoreCase))
            {
                return "任意";
            }

            EnsureLoaded();
            if (!string.IsNullOrEmpty(roleOrTarget) &&
                (EntriesByRole.TryGetValue(roleOrTarget, out PortraitEntry roleEntry) ||
                 EntriesByTarget.TryGetValue(roleOrTarget, out roleEntry)))
            {
                return string.IsNullOrEmpty(roleEntry.Name) ? roleOrTarget : roleEntry.Name;
            }

            return roleOrTarget ?? string.Empty;
        }

        internal static void Shutdown()
        {
            foreach (Sprite sprite in SpritesByPath.Values)
            {
                if (sprite == null)
                {
                    continue;
                }

                Texture texture = sprite.texture;
                UnityEngine.Object.Destroy(sprite);
                if (texture != null)
                {
                    UnityEngine.Object.Destroy(texture);
                }
            }

            SpritesByPath.Clear();
            EntriesByRole.Clear();
            EntriesByTarget.Clear();
            AllEntries.Clear();
            ReportedMissingFiles.Clear();
            _portraitDirectory = null;
            _loaded = false;
        }

        private static void EnsureLoaded()
        {
            if (_loaded)
            {
                return;
            }

            _loaded = true;
            try
            {
                string pluginDirectory = Path.GetDirectoryName(typeof(CombatPortraitProvider).Assembly.Location);
                string dataDirectory = Path.Combine(pluginDirectory, DataDirectoryName);
                string manifestPath = Path.Combine(dataDirectory, ManifestFileName);
                _portraitDirectory = Path.Combine(dataDirectory, "portraits");
                if (!File.Exists(manifestPath))
                {
                    ObjectsPreviewPlugin.LogWarning("Combat portrait manifest was not found: " + manifestPath);
                    return;
                }

                PortraitManifest manifest = JsonConvert.DeserializeObject<PortraitManifest>(
                    File.ReadAllText(manifestPath));
                if (manifest == null || manifest.Characters == null)
                {
                    return;
                }

                for (int i = 0; i < manifest.Characters.Count; i++)
                {
                    PortraitEntry entry = manifest.Characters[i];
                    if (entry == null || !HasImages(entry))
                    {
                        continue;
                    }

                    AllEntries.Add(entry);
                    AddAliases(EntriesByRole, entry.Roles, entry);
                    AddAliases(EntriesByTarget, entry.Targets, entry);
                }

                ObjectsPreviewPlugin.LogDebug(string.Format(
                    "Loaded combat portrait manifest: roles={0}, targets={1}",
                    EntriesByRole.Count,
                    EntriesByTarget.Count));
            }
            catch (Exception ex)
            {
                ObjectsPreviewPlugin.LogWarning("Unable to load combat portrait manifest: " + ex);
            }
        }

        private static void AddAliases(
            Dictionary<string, PortraitEntry> index,
            IList<string> aliases,
            PortraitEntry entry)
        {
            if (aliases == null)
            {
                return;
            }

            for (int i = 0; i < aliases.Count; i++)
            {
                string alias = aliases[i];
                if (!string.IsNullOrEmpty(alias))
                {
                    index[alias] = entry;
                }
            }
        }

        private static bool HasImages(PortraitEntry entry)
        {
            if (entry.Images != null && entry.Images.Count > 0)
            {
                return true;
            }

            if (entry.Variants == null)
            {
                return false;
            }

            for (int i = 0; i < entry.Variants.Count; i++)
            {
                if (entry.Variants[i] != null && !string.IsNullOrEmpty(entry.Variants[i].Image))
                {
                    return true;
                }
            }
            return false;
        }

        private static List<string> ResolveImageCandidates(
            PortraitEntry entry,
            CombatObjectivePreview combat)
        {
            var matched = new List<string>();
            var generic = new List<string>();
            var allVariants = new List<string>();
            if (entry == null)
            {
                return matched;
            }

            if (entry.Variants != null)
            {
                for (int i = 0; i < entry.Variants.Count; i++)
                {
                    PortraitVariant variant = entry.Variants[i];
                    if (variant == null || string.IsNullOrEmpty(variant.Image))
                    {
                        continue;
                    }

                    AddCandidate(allVariants, variant.Image);
                    bool hasWeaponRule = HasValues(variant.WeaponTemplateIds) ||
                        HasValues(variant.WeaponCategoryIds);
                    if (!hasWeaponRule)
                    {
                        AddCandidate(generic, variant.Image);
                    }
                    else if (combat != null &&
                        (Intersects(variant.WeaponTemplateIds, combat.WeaponTemplateIds) ||
                         Intersects(variant.WeaponCategoryIds, combat.WeaponCategoryIds)))
                    {
                        AddCandidate(matched, variant.Image);
                    }
                }
            }

            if (matched.Count > 0)
            {
                return matched;
            }
            if (generic.Count > 0)
            {
                return generic;
            }
            if (entry.Images != null && entry.Images.Count > 0)
            {
                return new List<string>(entry.Images);
            }
            return allVariants;
        }

        private static bool HasValues(IList<string> values)
        {
            return values != null && values.Count > 0;
        }

        private static bool Intersects(IList<string> left, IList<string> right)
        {
            if (!HasValues(left) || !HasValues(right))
            {
                return false;
            }

            for (int i = 0; i < left.Count; i++)
            {
                for (int j = 0; j < right.Count; j++)
                {
                    if (string.Equals(left[i], right[j], StringComparison.OrdinalIgnoreCase))
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        private static void AddCandidate(List<string> values, string value)
        {
            if (!string.IsNullOrEmpty(value) && !values.Contains(value))
            {
                values.Add(value);
            }
        }

        private static uint StableHash(string value)
        {
            unchecked
            {
                uint hash = 2166136261u;
                string text = value ?? string.Empty;
                for (int i = 0; i < text.Length; i++)
                {
                    hash ^= text[i];
                    hash *= 16777619u;
                }
                return hash;
            }
        }

        private sealed class PortraitManifest
        {
            [JsonProperty("characters")]
            public List<PortraitEntry> Characters { get; set; }
        }

        private sealed class PortraitEntry
        {
            [JsonProperty("key")]
            public string Key { get; set; }

            [JsonProperty("name")]
            public string Name { get; set; }

            [JsonProperty("roles")]
            public List<string> Roles { get; set; }

            [JsonProperty("targets")]
            public List<string> Targets { get; set; }

            [JsonProperty("images")]
            public List<string> Images { get; set; }

            [JsonProperty("variants")]
            public List<PortraitVariant> Variants { get; set; }
        }

        private sealed class PortraitVariant
        {
            [JsonProperty("image")]
            public string Image { get; set; }

            [JsonProperty("weaponTemplateIds")]
            public List<string> WeaponTemplateIds { get; set; }

            [JsonProperty("weaponCategoryIds")]
            public List<string> WeaponCategoryIds { get; set; }
        }
    }
}
