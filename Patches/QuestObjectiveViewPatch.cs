using System;
using EFT.InventoryLogic;
using EFT.Quests;
using EFT.UI;
using HarmonyLib;
using ObjectsPreview.UI;

namespace ObjectsPreview.Patches
{
    [HarmonyPatch(typeof(QuestObjectiveView), "Show")]
    internal static class QuestObjectiveViewShowPatch
    {
        private static void Postfix(
            QuestObjectiveView __instance,
            Quest quest,
            Condition condition,
            QuestController questController,
            ItemController itemController)
        {
            try
            {
                ObjectivePreviewController.AttachOrRefresh(
                    __instance,
                    quest,
                    condition,
                    questController,
                    itemController);
            }
            catch (Exception ex)
            {
                ObjectsPreviewPlugin.LogError("Failed to attach objective preview: " + ex);
            }
        }
    }

    [HarmonyPatch(typeof(QuestObjectiveView), "Close")]
    internal static class QuestObjectiveViewClosePatch
    {
        private static void Prefix(QuestObjectiveView __instance)
        {
            try
            {
                ObjectivePreviewController.Release(__instance);
            }
            catch (Exception ex)
            {
                ObjectsPreviewPlugin.LogError("Failed to release objective preview: " + ex);
            }
        }
    }
}
