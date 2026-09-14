using System;
using System.Collections.Generic;
using System.Linq;
using Comfort.Common;
using EFT;
using EFT.Hideout;
using EFT.UI;
using ObjectsPreview.Models;
using UnityEngine;

namespace ObjectsPreview.UI
{
    internal static class ProgressObjectiveResolver
    {
        private static readonly Dictionary<string, Sprite> TraderIconCache =
            new Dictionary<string, Sprite>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, List<Action<Sprite>>> TraderIconRequests =
            new Dictionary<string, List<Action<Sprite>>>(StringComparer.OrdinalIgnoreCase);
        private static int _generation;

        internal static bool TryGetCurrent(
            ProgressObjectivePreview preview,
            out double current,
            out string displayName)
        {
            current = 0d;
            displayName = preview != null ? preview.TargetId : string.Empty;
            Profile profile = GetProfile();
            if (preview == null || profile == null)
            {
                return false;
            }

            try
            {
                switch (preview.Kind)
                {
                    case ProgressObjectiveKind.Skill:
                        if (!Enum.TryParse(preview.TargetId, true, out ESkillId skillId))
                        {
                            return false;
                        }
                        Skill skill = profile.Skills.GetSkill(skillId);
                        if (skill == null)
                        {
                            return false;
                        }
                        current = skill.Level;
                        displayName = SafeLocalize(skill.Id.ToString());
                        return true;

                    case ProgressObjectiveKind.TraderLoyalty:
                        current = profile.GetTraderLoyalty(preview.TargetId);
                        displayName = GetTraderName(profile, preview.TargetId);
                        return true;

                    case ProgressObjectiveKind.TraderStanding:
                        current = profile.GetTraderStanding(preview.TargetId);
                        displayName = GetTraderName(profile, preview.TargetId);
                        return true;

                    case ProgressObjectiveKind.HideoutArea:
                        EAreaType areaType = (EAreaType)preview.HideoutAreaType;
                        AreaInfo area = profile.Hideout.Areas.FirstOrDefault(value => value.AreaType == areaType);
                        if (area == null)
                        {
                            return false;
                        }
                        current = area.Level;
                        displayName = areaType.LocalizeAreaName();
                        return true;
                }
            }
            catch (Exception ex)
            {
                ObjectsPreviewPlugin.LogDebug("Unable to resolve progress objective value: " + ex.Message);
            }
            return false;
        }

        internal static bool TryGetIcon(ProgressObjectivePreview preview, out Sprite sprite)
        {
            sprite = null;
            if (preview == null)
            {
                return false;
            }

            if ((preview.Kind == ProgressObjectiveKind.TraderLoyalty ||
                 preview.Kind == ProgressObjectiveKind.TraderStanding) &&
                TraderIconCache.TryGetValue(preview.TargetId, out sprite) && sprite != null)
            {
                return true;
            }

            Profile profile = GetProfile();
            if (profile == null)
            {
                return false;
            }

            try
            {
                if (preview.Kind == ProgressObjectiveKind.Skill &&
                    Enum.TryParse(preview.TargetId, true, out ESkillId skillId))
                {
                    Skill skill = profile.Skills.GetSkill(skillId);
                    sprite = skill != null ? SkillIcon.LoadSkillIcon(skill) : null;
                    return sprite != null;
                }

                if (preview.Kind == ProgressObjectiveKind.HideoutArea &&
                    TryGetHideoutAreaIcon((EAreaType)preview.HideoutAreaType, out sprite))
                {
                    return true;
                }

                if ((preview.Kind == ProgressObjectiveKind.TraderLoyalty ||
                     preview.Kind == ProgressObjectiveKind.TraderStanding) &&
                    profile.TryGetTraderInfo(preview.TargetId, out Profile.TraderInfo trader) &&
                    trader.Settings != null && trader.Settings._avatar != null)
                {
                    sprite = trader.Settings._avatar;
                    TraderIconCache[preview.TargetId] = sprite;
                    return true;
                }
            }
            catch (Exception ex)
            {
                ObjectsPreviewPlugin.LogDebug("Unable to resolve progress objective icon: " + ex.Message);
            }
            return false;
        }

        private static bool TryGetHideoutAreaIcon(EAreaType areaType, out Sprite sprite)
        {
            sprite = null;
            if (Singleton<HideoutRepresentation>.Instantiated)
            {
                AreaData data = Singleton<HideoutRepresentation>.Instance.AreaDatas
                    .FirstOrDefault(value => value.Template != null && value.Template.Type == areaType);
                sprite = data != null && data.Template != null ? data.Template.AreaIcon : null;
                if (sprite != null)
                {
                    return true;
                }
            }

            // The task screen may be opened before HideoutRepresentation is created.
            // AreaTemplate is a ScriptableObject, so its native facility icon can still
            // be reused without entering the hideout first when the template is loaded.
            AreaTemplate[] templates = Resources.FindObjectsOfTypeAll<AreaTemplate>();
            AreaTemplate template = templates.FirstOrDefault(value =>
                value != null && value.Type == areaType && value.AreaIcon != null);
            sprite = template != null ? template.AreaIcon : null;
            return sprite != null;
        }

        internal static void RequestTraderIcon(
            ProgressObjectivePreview preview,
            Action<Sprite> callback)
        {
            string traderId = preview != null ? preview.TargetId : string.Empty;
            if (string.IsNullOrEmpty(traderId))
            {
                callback?.Invoke(null);
                return;
            }

            if (TraderIconCache.TryGetValue(traderId, out Sprite cached) && cached != null)
            {
                callback?.Invoke(cached);
                return;
            }

            if (TraderIconRequests.TryGetValue(traderId, out List<Action<Sprite>> waiting))
            {
                waiting.Add(callback);
                return;
            }

            TraderIconRequests[traderId] = new List<Action<Sprite>> { callback };
            LoadTraderIcon(traderId, _generation);
        }

        private static async void LoadTraderIcon(string traderId, int generation)
        {
            Sprite sprite = null;
            try
            {
                Profile profile = GetProfile();
                if (profile != null &&
                    profile.TryGetTraderInfo(traderId, out Profile.TraderInfo trader) &&
                    trader.Settings != null)
                {
                    sprite = await trader.Settings.GetAvatar();
                }
            }
            catch (Exception ex)
            {
                ObjectsPreviewPlugin.LogDebug("Unable to load trader avatar: " + ex.Message);
            }
            CompleteTraderIconRequest(traderId, sprite, generation);
        }

        private static void CompleteTraderIconRequest(string traderId, Sprite sprite, int generation)
        {
            if (generation != _generation ||
                !TraderIconRequests.TryGetValue(traderId, out List<Action<Sprite>> callbacks))
            {
                return;
            }

            TraderIconRequests.Remove(traderId);
            if (sprite != null)
            {
                TraderIconCache[traderId] = sprite;
            }
            for (int i = 0; i < callbacks.Count; i++)
            {
                try
                {
                    callbacks[i]?.Invoke(sprite);
                }
                catch (Exception ex)
                {
                    ObjectsPreviewPlugin.LogDebug("Trader avatar callback failed: " + ex.Message);
                }
            }
        }

        internal static void Shutdown()
        {
            _generation++;
            TraderIconCache.Clear();
            TraderIconRequests.Clear();
        }

        internal static bool IsSatisfied(ProgressObjectivePreview preview, double current)
        {
            if (preview == null)
            {
                return false;
            }

            switch (preview.CompareMethod)
            {
                case "Less":
                    return current < preview.RequiredValue;
                case "LessOrEqual":
                    return current <= preview.RequiredValue;
                case "Equal":
                    return Math.Abs(current - preview.RequiredValue) < 0.0001d;
                case "NotEqual":
                    return Math.Abs(current - preview.RequiredValue) >= 0.0001d;
                case "More":
                    return current > preview.RequiredValue;
                case "MoreOrEqual":
                default:
                    return current >= preview.RequiredValue;
            }
        }

        internal static string CompareSymbol(string method)
        {
            return StatusObjectiveFormatter.CompareSymbol(method).TrimEnd();
        }

        internal static bool TryResolveTraderFromDescription(
            string description,
            out string traderId,
            out string traderName)
        {
            traderId = string.Empty;
            traderName = string.Empty;
            Profile profile = GetProfile();
            if (profile == null || profile.TradersInfo == null || string.IsNullOrEmpty(description))
            {
                return false;
            }

            int bestLength = 0;
            var bestTraderIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var displayNames = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (Profile.TraderInfo trader in profile.TradersInfo.Values)
            {
                if (trader == null || trader.Settings == null || string.IsNullOrEmpty(trader.Settings.Id))
                {
                    continue;
                }

                string[] candidates =
                {
                    trader.Settings.Nickname,
                    SafeLocalize(trader.Settings.Nickname),
                    trader.Settings.FullName,
                    SafeLocalize(trader.Settings.FullName),
                    trader.Settings.FirstName,
                    SafeLocalize(trader.Settings.FirstName)
                };
                for (int i = 0; i < candidates.Length; i++)
                {
                    string candidate = candidates[i];
                    if (!ContainsTraderName(description, candidate) || candidate.Length < bestLength)
                    {
                        continue;
                    }

                    if (candidate.Length > bestLength)
                    {
                        bestLength = candidate.Length;
                        bestTraderIds.Clear();
                    }
                    bestTraderIds.Add(trader.Settings.Id);
                    displayNames[trader.Settings.Id] = SafeLocalize(trader.Settings.Nickname);
                }
            }
            if (bestLength <= 0 || bestTraderIds.Count != 1)
            {
                return false;
            }
            traderId = bestTraderIds.First();
            traderName = displayNames[traderId];
            return true;
        }

        private static bool ContainsTraderName(string description, string candidate)
        {
            if (string.IsNullOrWhiteSpace(candidate) || candidate.Length < 2)
            {
                return false;
            }
            // CJK trader names naturally touch surrounding prose. For Latin names,
            // reject only adjacent ASCII letters/digits so short names such as Ref
            // do not match the middle of an English word.
            bool candidateHasNonAscii = candidate.Any(value => value > 127);
            int searchStart = 0;
            while (searchStart < description.Length)
            {
                int index = description.IndexOf(
                    candidate,
                    searchStart,
                    StringComparison.OrdinalIgnoreCase);
                if (index < 0)
                {
                    return false;
                }
                if (candidateHasNonAscii)
                {
                    return true;
                }
                int end = index + candidate.Length;
                if ((index == 0 || !IsAsciiAlphaNumeric(description[index - 1])) &&
                    (end >= description.Length || !IsAsciiAlphaNumeric(description[end])))
                {
                    return true;
                }
                searchStart = index + candidate.Length;
            }
            return false;
        }

        private static bool IsAsciiAlphaNumeric(char value)
        {
            return value <= 127 && char.IsLetterOrDigit(value);
        }

        private static Profile GetProfile()
        {
            try
            {
                return ItemUiContext.Instance != null && ItemUiContext.Instance.Session != null
                    ? ItemUiContext.Instance.Session.Profile
                    : null;
            }
            catch
            {
                return null;
            }
        }

        private static string GetTraderName(Profile profile, string traderId)
        {
            if (profile.TryGetTraderInfo(traderId, out Profile.TraderInfo trader) &&
                trader.Settings != null)
            {
                return SafeLocalize(trader.Settings.Nickname);
            }
            return traderId;
        }

        private static string SafeLocalize(string value)
        {
            try
            {
                string localized = value.Localized(null);
                return string.IsNullOrEmpty(localized) ? value : localized;
            }
            catch
            {
                return value;
            }
        }
    }
}
