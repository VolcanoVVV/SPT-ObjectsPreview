using System;
using System.Collections.Generic;
using System.IO;
using Comfort.Common;
using EFT.HandBook;
using EFT.UI;
using EFT.UI.Ragfair;
using ObjectsPreview.Models;
using UnityEngine;

namespace ObjectsPreview.UI
{
    internal static class KillIconResolver
    {
        // Root "Weapons" category used by the flea-market/handbook category tree.
        private const string WeaponCategoryIconPath = "/files/handbook/icon_weapons.png";

        // Weapon subcategory icons follow this prefix (e.g. icon_weapons_throw.png for
        // grenades/throwables). Used for handbook lookups and the local file fallback.
        private const string WeaponSubcategoryIconPrefix = "/files/handbook/icon_weapons_";

        private static readonly Dictionary<string, Sprite> SpritesByPath =
            new Dictionary<string, Sprite>(StringComparer.OrdinalIgnoreCase);

        private static readonly Dictionary<string, List<Action<Sprite>>> CallbacksByPath =
            new Dictionary<string, List<Action<Sprite>>>(StringComparer.OrdinalIgnoreCase);

        private static readonly Dictionary<string, Texture2D> OwnedTexturesByPath =
            new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);

        private static readonly HashSet<string> RequestsInFlight =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private static int _generation;

        internal static void RequestSprite(CombatObjectivePreview combat, Action<Sprite> callback)
        {
            if (callback == null)
            {
                return;
            }

            string path = ResolveCategoryIconPath(combat) ?? WeaponCategoryIconPath;
            RequestByPath(path, callback);
        }

        private static void RequestByPath(string path, Action<Sprite> callback)
        {
            Sprite cached;
            if (SpritesByPath.TryGetValue(path, out cached) && cached != null)
            {
                callback(cached);
                return;
            }

            RagfairIconsLoader loader = RagFair.IconsLoader;
            if (loader == null)
            {
                Sprite localSprite;
                if (TryLoadLocalSprite(path, out localSprite))
                {
                    SpritesByPath[path] = localSprite;
                    callback(localSprite);
                }
                return;
            }

            List<Action<Sprite>> callbacks;
            if (!CallbacksByPath.TryGetValue(path, out callbacks))
            {
                callbacks = new List<Action<Sprite>>();
                CallbacksByPath[path] = callbacks;
            }

            if (!callbacks.Contains(callback))
            {
                callbacks.Add(callback);
            }

            if (!RequestsInFlight.Add(path))
            {
                return;
            }

            try
            {
                int generation = _generation;
                loader.GetIcon(path, sprite => OnIconLoaded(path, sprite, generation));
            }
            catch (Exception ex)
            {
                RequestsInFlight.Remove(path);
                CallbacksByPath.Remove(path);
                ObjectsPreviewPlugin.LogDebug("Unable to request native flea-market weapon icon: " + ex.Message);
            }
        }

        internal static void Reset()
        {
            _generation++;
            CallbacksByPath.Clear();
            RequestsInFlight.Clear();
            foreach (KeyValuePair<string, Sprite> pair in SpritesByPath)
            {
                // Only destroy sprites created from local textures; loader sprites are shared.
                if (OwnedTexturesByPath.ContainsKey(pair.Key) && pair.Value != null)
                {
                    UnityEngine.Object.Destroy(pair.Value);
                }
            }

            foreach (Texture2D texture in OwnedTexturesByPath.Values)
            {
                if (texture != null)
                {
                    UnityEngine.Object.Destroy(texture);
                }
            }

            SpritesByPath.Clear();
            OwnedTexturesByPath.Clear();
        }

        private static void OnIconLoaded(string path, Sprite sprite, int generation)
        {
            if (generation != _generation)
            {
                return;
            }
            RequestsInFlight.Remove(path);
            if (sprite != null)
            {
                SpritesByPath[path] = sprite;
            }
            else
            {
                Sprite localSprite;
                if (TryLoadLocalSprite(path, out localSprite))
                {
                    sprite = localSprite;
                    SpritesByPath[path] = localSprite;
                }
            }

            List<Action<Sprite>> callbacks;
            if (!CallbacksByPath.TryGetValue(path, out callbacks))
            {
                return;
            }

            CallbacksByPath.Remove(path);
            for (int i = 0; i < callbacks.Count; i++)
            {
                try
                {
                    callbacks[i](sprite);
                }
                catch (Exception ex)
                {
                    ObjectsPreviewPlugin.LogDebug("Unable to apply native kill icon: " + ex.Message);
                }
            }
        }

        private static string ResolveCategoryIconPath(CombatObjectivePreview combat)
        {
            if (combat == null || !Singleton<Handbook>.Instantiated || Singleton<Handbook>.Instance == null)
            {
                return null;
            }

            Handbook handbook = Singleton<Handbook>.Instance;
            try
            {
                // The condition may name weapon categories directly.
                for (int i = 0; i < combat.WeaponCategoryIds.Count; i++)
                {
                    string icon = GetNodeIcon(handbook, combat.WeaponCategoryIds[i]);
                    if (!string.IsNullOrEmpty(icon))
                    {
                        return icon;
                    }
                }

                // Otherwise derive the category from the first resolvable weapon template:
                // walk up the handbook tree until the weapon subcategory node.
                for (int i = 0; i < combat.WeaponTemplateIds.Count; i++)
                {
                    string icon = GetWeaponCategoryIconForTemplate(handbook, combat.WeaponTemplateIds[i]);
                    if (!string.IsNullOrEmpty(icon))
                    {
                        return icon;
                    }
                }
            }
            catch (Exception ex)
            {
                ObjectsPreviewPlugin.LogDebug("Unable to resolve the weapon category icon: " + ex.Message);
            }

            return null;
        }

        private static string GetNodeIcon(Handbook handbook, string nodeId)
        {
            HandbookNode node;
            if (string.IsNullOrEmpty(nodeId) ||
                !handbook.AllNodes.TryGetValue(nodeId, out node) ||
                node == null || node.Data == null)
            {
                return null;
            }

            return string.IsNullOrEmpty(node.Data.Icon) ? null : node.Data.Icon;
        }

        private static string GetWeaponCategoryIconForTemplate(Handbook handbook, string templateId)
        {
            HandbookNode node;
            if (string.IsNullOrEmpty(templateId) ||
                !handbook.AllNodes.TryGetValue(templateId, out node))
            {
                return null;
            }

            for (int depth = 0; depth < 8 && node != null && node.Data != null; depth++)
            {
                string icon = node.Data.Icon;
                if (!string.IsNullOrEmpty(icon))
                {
                    if (icon.StartsWith(WeaponSubcategoryIconPrefix, StringComparison.OrdinalIgnoreCase))
                    {
                        return icon;
                    }

                    // Reached the weapons root without a more specific subcategory.
                    if (string.Equals(icon, WeaponCategoryIconPath, StringComparison.OrdinalIgnoreCase))
                    {
                        return null;
                    }
                }

                string parentId = node.Data.ParentId;
                if (string.IsNullOrEmpty(parentId) || !handbook.AllNodes.TryGetValue(parentId, out node))
                {
                    break;
                }
            }

            return null;
        }

        private static bool TryLoadLocalSprite(string iconPath, out Sprite sprite)
        {
            sprite = null;
            try
            {
                string fileName = Path.GetFileName(iconPath);
                if (string.IsNullOrEmpty(fileName))
                {
                    return false;
                }

                string pluginDirectory = Path.GetDirectoryName(typeof(KillIconResolver).Assembly.Location);
                DirectoryInfo gameRoot = pluginDirectory != null
                    ? Directory.GetParent(pluginDirectory)?.Parent?.Parent
                    : null;
                string path = gameRoot != null
                    ? Path.Combine(
                        gameRoot.FullName,
                        "SPT_Runtime",
                        "SPT_Data",
                        "images",
                        "handbook",
                        fileName)
                    : string.Empty;
                if (string.IsNullOrEmpty(path) || !File.Exists(path))
                {
                    return false;
                }

                var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                texture.name = "ObjectsPreview.WeaponCategoryTexture." + fileName;
                texture.wrapMode = TextureWrapMode.Clamp;
                texture.filterMode = FilterMode.Bilinear;
                if (!texture.LoadImage(File.ReadAllBytes(path), false))
                {
                    UnityEngine.Object.Destroy(texture);
                    return false;
                }

                OwnedTexturesByPath[iconPath] = texture;
                sprite = Sprite.Create(
                    texture,
                    new Rect(0f, 0f, texture.width, texture.height),
                    new Vector2(0.5f, 0.5f),
                    100f);
                sprite.name = "ObjectsPreview.WeaponCategoryIcon." + fileName;
                return true;
            }
            catch (Exception ex)
            {
                ObjectsPreviewPlugin.LogDebug("Unable to load local flea-market weapon icon: " + ex.Message);
                return false;
            }
        }
    }
}
