using System;
using System.Collections.Generic;
using System.Linq;
using Comfort.Common;
using EFT;
using EFT.InventoryLogic;
using EFT.UI;
using EFT.UI.Screens;
using HarmonyLib;
using ObjectsPreview.Models;
using UnityEngine;

namespace ObjectsPreview.Integrations
{
    internal static class WeaponBuildLauncher
    {
        internal static bool TryOpen(
            WeaponBuildRecommendation recommendation,
            ItemController itemController,
            out string message)
        {
            message = string.Empty;
            InventoryController inventoryController = itemController as InventoryController;
            if (recommendation == null || string.IsNullOrEmpty(recommendation.WeaponTemplateId))
            {
                message = "该目标没有可用的推荐配装。";
                return false;
            }
            if (inventoryController == null || ItemUiContext.Instance == null || ItemUiContext.Instance.Session == null)
            {
                message = "当前页面尚未准备好仓库或会话数据。";
                return false;
            }
            if (TryGetWorkbenchUnlocked(out bool unlocked) && !unlocked)
            {
                message = "需要先在藏身处建造工作台，才能打开武器构建界面。";
                return false;
            }

            try
            {
                Item build = CreateRecommendedBuild(recommendation, out WeaponBuildReport report);
                if (build == null)
                {
                    message = "无法创建推荐武器，详细原因已写入日志。";
                    return false;
                }

                Item ownedBody = FindOwnedWeaponBody(inventoryController, recommendation.WeaponTemplateId);
                var controller = new EditBuildScreen.EditBuildScreenController(
                    ownedBody,
                    inventoryController,
                    ItemUiContext.Instance.Session)
                {
                    BuildItem = build
                };
                controller.ShowScreen(EScreenState.Queued);
                if (report.Issues.Count > 0)
                {
                    ObjectsPreviewPlugin.LogDebug(string.Format(
                        "Opened partial recommendation quest={0}: installed={1}, unresolved={2}",
                        recommendation.QuestId,
                        report.InstalledCount,
                        report.Issues.Count));
                }
                return true;
            }
            catch (Exception ex)
            {
                ObjectsPreviewPlugin.LogError("Unable to open recommended weapon build: " + ex);
                message = "打开武器构建界面失败，详细原因已写入日志。";
                return false;
            }
        }

        internal static Item CreateRecommendedBuild(
            WeaponBuildRecommendation recommendation,
            out WeaponBuildReport report)
        {
            report = new WeaponBuildReport();
            if (recommendation == null)
            {
                return null;
            }
            var requiredIds = NormalizeRequiredParts(recommendation.RequiredParts);
            report.RequiredCount = requiredIds.Count;
            ItemFactory factory = Singleton<ItemFactory>.Instance;
            Item build = factory.GetPresetItem(recommendation.WeaponTemplateId);
            if (!(build is CompoundItem))
            {
                report.Failure = "枪体预设不可用于组装";
                return null;
            }

            var required = new HashSet<string>(requiredIds, StringComparer.OrdinalIgnoreCase);
            var parts = new Dictionary<string, Item>(StringComparer.OrdinalIgnoreCase);
            var failures = new Dictionary<string, WeaponBuildIssueKind>(StringComparer.OrdinalIgnoreCase);
            int pass = 0;
            bool progressed;
            do
            {
                progressed = false;
                pass++;
                for (int i = 0; i < requiredIds.Count; i++)
                {
                    string templateId = requiredIds[i];
                    if (ContainsTemplate(build, templateId))
                    {
                        continue;
                    }

                    if (!parts.TryGetValue(templateId, out Item part))
                    {
                        try
                        {
                            part = factory.GetPresetItem(templateId);
                        }
                        catch (Exception ex)
                        {
                            ObjectsPreviewPlugin.LogDebug("Unable to create recommended part " + templateId + ": " + ex.Message);
                        }
                        parts[templateId] = part;
                    }
                    if (part == null)
                    {
                        failures[templateId] = WeaponBuildIssueKind.CreationFailed;
                        continue;
                    }

                    Slot slot = FindCompatibleSlot((CompoundItem)build, part, required, false) ??
                        FindCompatibleSlot((CompoundItem)build, part, required, true);
                    if (slot == null)
                    {
                        continue;
                    }

                    Item previous = slot.ContainedItem;
                    if (previous != null)
                    {
                        slot.RemoveItemWithoutRestrictions();
                    }
                    if (slot.AddWithoutRestrictions(part).Succeeded)
                    {
                        progressed = true;
                        failures.Remove(templateId);
                    }
                    else
                    {
                        failures[templateId] = WeaponBuildIssueKind.InstallationRejected;
                        // This is a virtual preset, but failed attempts must not leave
                        // its original attachments missing either.
                        if (previous != null && !slot.AddWithoutRestrictions(previous).Succeeded)
                        {
                            throw new InvalidOperationException("Unable to restore preset attachment " + previous.TemplateId);
                        }
                    }
                }
            }
            while (progressed && pass <= requiredIds.Count);

            foreach (string templateId in requiredIds)
            {
                if (ContainsTemplate(build, templateId))
                {
                    report.InstalledCount++;
                    continue;
                }
                if (!failures.TryGetValue(templateId, out WeaponBuildIssueKind kind))
                {
                    kind = WeaponBuildIssueKind.NoCompatibleSlot;
                    if (parts.TryGetValue(templateId, out Item part) && part != null)
                    {
                        foreach (Slot candidate in ((CompoundItem)build).AllSlots)
                        {
                            if (candidate != null && candidate.CheckCompatibility(part) &&
                                candidate.ContainedItem != null && SubtreeContainsRequired(candidate.ContainedItem, required))
                            {
                                kind = WeaponBuildIssueKind.RequiredPartConflict;
                                break;
                            }
                        }
                    }
                }
                report.Issues.Add(new WeaponBuildIssue { TemplateId = templateId, Kind = kind });
            }
            return build;
        }

        private static List<string> NormalizeRequiredParts(IList<string> parts)
        {
            var unique = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var result = new List<string>();
            if (parts != null)
            {
                foreach (string part in parts)
                {
                    string id = part != null ? part.Trim() : string.Empty;
                    if (id.Length > 0 && unique.Add(id))
                    {
                        result.Add(id);
                    }
                }
            }
            return result;
        }

        private static Slot FindCompatibleSlot(
            CompoundItem root,
            Item part,
            HashSet<string> required,
            bool allowReplacement)
        {
            foreach (Slot slot in root.AllSlots)
            {
                if (slot == null || !slot.CheckCompatibility(part))
                {
                    continue;
                }
                if (slot.ContainedItem == null)
                {
                    return slot;
                }
                if (allowReplacement && !SubtreeContainsRequired(slot.ContainedItem, required))
                {
                    return slot;
                }
            }
            return null;
        }

        private static bool SubtreeContainsRequired(Item item, HashSet<string> required)
        {
            if (item == null)
            {
                return false;
            }
            if (required.Contains(item.TemplateId))
            {
                return true;
            }
            var compound = item as CompoundItem;
            if (compound == null)
            {
                return false;
            }
            foreach (Slot slot in compound.AllSlots)
            {
                if (slot != null && slot.ContainedItem != null && required.Contains(slot.ContainedItem.TemplateId))
                {
                    return true;
                }
            }
            return false;
        }

        private static bool ContainsTemplate(Item root, string templateId)
        {
            if (root == null)
            {
                return false;
            }
            if (string.Equals(root.TemplateId, templateId, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
            var compound = root as CompoundItem;
            if (compound == null)
            {
                return false;
            }
            foreach (Slot slot in compound.AllSlots)
            {
                if (slot != null && slot.ContainedItem != null &&
                    string.Equals(slot.ContainedItem.TemplateId, templateId, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            return false;
        }

        private static Item FindOwnedWeaponBody(InventoryController controller, string templateId)
        {
            try
            {
                IEnumerable<Item> items = controller.Inventory.GetAllItemByTemplate(templateId);
                return items != null ? items.FirstOrDefault(item => item is Weapon) : null;
            }
            catch
            {
                return null;
            }
        }

        private static bool TryGetWorkbenchUnlocked(out bool unlocked)
        {
            unlocked = true;
            MenuTaskBar[] taskBars = Resources.FindObjectsOfTypeAll<MenuTaskBar>();
            var field = RuntimeApi.Member(typeof(MenuTaskBar), "_isEditBuildActive");
            if (field == null)
            {
                return false;
            }
            bool found = false;
            for (int i = 0; i < taskBars.Length; i++)
            {
                if (taskBars[i] != null && taskBars[i].gameObject.activeInHierarchy)
                {
                    unlocked = (bool)field.GetValue(taskBars[i]);
                    found = true;
                    if (unlocked)
                    {
                        return true;
                    }
                }
            }
            if (found)
            {
                return true;
            }

            // UI prefabs can exist as inactive Resources objects. Only use them when
            // no live taskbar was found, and prefer any instance that reports unlocked.
            for (int i = 0; i < taskBars.Length; i++)
            {
                if (taskBars[i] == null)
                {
                    continue;
                }
                found = true;
                unlocked = (bool)field.GetValue(taskBars[i]);
                if (unlocked)
                {
                    return true;
                }
            }
            return found;
        }
    }
}
