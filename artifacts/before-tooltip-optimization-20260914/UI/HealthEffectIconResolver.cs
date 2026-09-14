using System;
using System.Collections.Generic;
using ObjectsPreview.Models;
using UnityEngine;

namespace ObjectsPreview.UI
{
    /// <summary>
    /// Resolves the exact sprites used by EFT.UI.EffectIcon in the raid HUD.
    /// The game indexes these sprites by health-effect interface type (for
    /// example IDehydration), so no copied or approximate art is required.
    /// </summary>
    internal static class HealthEffectIconResolver
    {
        internal static bool TryGetSprite(string effectId, out Sprite sprite)
        {
            sprite = null;
            if (string.IsNullOrEmpty(effectId))
            {
                return false;
            }

            try
            {
                EFTHardSettings settings = EFTHardSettings.Instance;
                if (settings == null ||
                    settings.StaticIcons == null ||
                    settings.StaticIcons.EffectIcons == null ||
                    settings.StaticIcons.EffectIcons.EffectIcons == null)
                {
                    return false;
                }

                Dictionary<Type, Sprite> icons =
                    settings.StaticIcons.EffectIcons.EffectIcons;
                string interfaceName = "I" + effectId;
                foreach (KeyValuePair<Type, Sprite> entry in icons)
                {
                    Type effectType = entry.Key;
                    if (effectType == null || entry.Value == null)
                    {
                        continue;
                    }

                    if (string.Equals(effectType.Name, effectId, StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(effectType.Name, interfaceName, StringComparison.OrdinalIgnoreCase))
                    {
                        sprite = entry.Value;
                        return true;
                    }
                }
            }
            catch (Exception ex)
            {
                ObjectsPreviewPlugin.LogDebug(
                    "Unable to resolve native health-effect icon " + effectId + ": " + ex.Message);
            }

            return false;
        }

        internal static bool TryGetBuffSprite(string buffId, out Sprite sprite)
        {
            string effectId;
            switch (buffId)
            {
                case "Buffs_Frostbite":
                    effectId = "Frostbite";
                    break;
                case "Buffs_Obdolbos":
                case "Buffs_Obdolbos2":
                    effectId = "StimulatorBuff";
                    break;
                default:
                    sprite = null;
                    return false;
            }

            return TryGetSprite(effectId, out sprite);
        }

        internal static bool TryGetPrimaryStatusSprite(
            StatusObjectivePreview status,
            Sprite timeFallback,
            out Sprite sprite)
        {
            sprite = null;
            if (status == null)
            {
                return false;
            }

            for (int requirementIndex = 0;
                requirementIndex < status.Effects.Count;
                requirementIndex++)
            {
                StatusEffectRequirement requirement = status.Effects[requirementIndex];
                if (requirement == null)
                {
                    continue;
                }
                for (int effectIndex = 0;
                    effectIndex < requirement.Effects.Count;
                    effectIndex++)
                {
                    if (TryGetSprite(requirement.Effects[effectIndex], out sprite))
                    {
                        return true;
                    }
                }
            }

            for (int buffIndex = 0; buffIndex < status.BuffIds.Count; buffIndex++)
            {
                if (TryGetBuffSprite(status.BuffIds[buffIndex], out sprite))
                {
                    return true;
                }
            }

            if (status.Times.Count > 0 && timeFallback != null)
            {
                sprite = timeFallback;
                return true;
            }
            return false;
        }
    }
}
