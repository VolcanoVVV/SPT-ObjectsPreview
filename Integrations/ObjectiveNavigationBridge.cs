using System;
using System.Collections;
using System.Linq;
using System.Reflection;
#if IL2CPP
using Il2CppSystem.Threading.Tasks;
using QuestListItem = EFT.UI.QuestListItemView;
#else
using System.Threading.Tasks;
#endif
using Comfort.Common;
using EFT;
using EFT.Hideout;
using EFT.Quests;
using EFT.Trading;
using EFT.UI;
using EFT.UI.Screens;
using HarmonyLib;
using UnityEngine;

namespace ObjectsPreview.Integrations
{
    internal static class ObjectiveNavigationBridge
    {
        internal static bool TryOpenTrader(Quest sourceQuest, string traderId, out string message)
        {
            message = string.Empty;
            if (string.IsNullOrEmpty(traderId) || ObjectsPreviewPlugin.Instance == null)
            {
                message = "没有可跳转的商人信息。";
                return false;
            }
            DynamicMapsBridge.CaptureReturnDestination(sourceQuest);
            ObjectsPreviewPlugin.Instance.StartCoroutine(OpenTraderCoroutine(traderId));
            message = "正在打开商人交易界面……";
            return true;
        }

        internal static bool TryOpenHideoutArea(
            Quest sourceQuest,
            int areaType,
            out string message)
        {
            message = string.Empty;
            if (ObjectsPreviewPlugin.Instance == null)
            {
                message = "插件协程宿主不可用。";
                return false;
            }
            DynamicMapsBridge.CaptureReturnDestination(sourceQuest);
            ObjectsPreviewPlugin.Instance.StartCoroutine(OpenHideoutCoroutine(areaType));
            message = "正在打开藏身处设施……";
            return true;
        }

        private static IEnumerator OpenTraderCoroutine(string traderId)
        {
            TraderScreensGroup screen = DynamicMapsBridge.FindActiveTraderScreen();
            if (screen == null)
            {
                Task<bool> close = DynamicMapsBridge.TryCloseScreenToRoot(
                    EEftScreenType.Inventory,
                    EEftScreenType.Hideout);
                if (close != null)
                {
                    for (int frame = 0; frame < 90 && !close.IsCompleted; frame++)
                    {
                        yield return null;
                    }
                }
                if (!DynamicMapsBridge.TryRequestMenuScreen(EMenuType.Trade))
                {
                    ObjectsPreviewPlugin.LogWarning("Unable to request the trader screen.");
                    yield break;
                }
                for (int frame = 0; frame < 150; frame++)
                {
                    screen = DynamicMapsBridge.FindActiveTraderScreen();
                    if (screen != null)
                    {
                        break;
                    }
                    yield return null;
                }
            }
            if (screen == null)
            {
                ObjectsPreviewPlugin.LogWarning("The trader screen did not open.");
                yield break;
            }

            Trader trader = null;
            try
            {
                trader = screen.TradersList.FirstOrDefault(value =>
                    value != null && string.Equals(
                        ReadTraderId(value),
                        traderId,
                        StringComparison.OrdinalIgnoreCase));
            }
            catch (Exception ex)
            {
                ObjectsPreviewPlugin.LogWarning("Unable to resolve the target trader: " + ex.Message);
            }
            if (trader == null)
            {
                ObjectsPreviewPlugin.LogWarning("Target trader was not found: " + traderId);
                yield break;
            }

            if (!ReferenceEquals(screen.Trader, trader))
            {
                screen.SelectTrader(trader);
            }
            object tabs = RuntimeApi.Member(typeof(TraderScreensGroup), "_tabsHeader")
                ?.GetValue(screen);
            object tradingTab = RuntimeApi.Member(typeof(TraderScreensGroup), "_tradingTab")
                ?.GetValue(screen);
            for (int frame = 0; frame < 120; frame++)
            {
                if (DynamicMapsBridge.TrySelectInitializedTab(tabs, tradingTab))
                {
                    break;
                }
                yield return null;
            }

            DefaultUIButton closeButton = RuntimeApi.Member(
                typeof(TraderScreensGroup),
                "_closeButton")?.GetValue(screen) as DefaultUIButton;
            DynamicMapsBridge.EnsureExternalReturnButton(closeButton, screen.gameObject);
        }

        private static IEnumerator OpenHideoutCoroutine(int requestedAreaType)
        {
            Task<bool> close = DynamicMapsBridge.TryCloseScreenToRoot(
                EEftScreenType.Inventory,
                EEftScreenType.Trader,
                EEftScreenType.Traders);
            if (close != null)
            {
                for (int frame = 0; frame < 120 && !close.IsCompleted; frame++)
                {
                    yield return null;
                }
            }
            if (!DynamicMapsBridge.TryRequestMenuScreen(EMenuType.Hideout))
            {
                ObjectsPreviewPlugin.LogWarning("Unable to request the hideout screen.");
                yield break;
            }

            HideoutScreenRear screen = null;
            for (int frame = 0; frame < 240; frame++)
            {
                screen = FindActiveHideoutScreen();
                if (screen != null && Singleton<HideoutRepresentation>.Instantiated)
                {
                    break;
                }
                yield return null;
            }
            if (screen == null || !Singleton<HideoutRepresentation>.Instantiated)
            {
                ObjectsPreviewPlugin.LogWarning("The hideout screen did not finish loading.");
                yield break;
            }

            AreaData area = Singleton<HideoutRepresentation>.Instance.AreaDatas
                .FirstOrDefault(value => value != null && value.Template != null &&
                    (int)value.Template.Type == requestedAreaType);
            object overlay = RuntimeApi.Member(
                typeof(HideoutScreenRear),
                "_hideoutScreenOverlay")?.GetValue(screen);
            if (area != null && overlay != null)
            {
                bool selected = false;
                HideoutScreenOverlay hideoutOverlay = overlay as HideoutScreenOverlay;
                if (hideoutOverlay != null)
                {
                    Task selection = hideoutOverlay.AreaSelected(area, true);
                    selected = true;
                    for (int frame = 0; frame < 90 && selection != null &&
                        !selection.IsCompleted; frame++)
                    {
                        yield return null;
                    }
                    if (selection != null && selection.IsFaulted)
                    {
                        ObjectsPreviewPlugin.LogWarning(
                            "Unable to open the requested hideout facility: " +
                            selection.Exception);
                        selected = false;
                    }
                }
                if (!selected)
                {
                    selected = TryInvokeAreaSelection(overlay, "SetSelectedArea", area) ||
                        TryInvokeAreaSelection(screen, "AreaSelectedByPlayer", area);
                }
                if (!selected)
                {
                    ObjectsPreviewPlugin.LogWarning(
                        "The hideout opened, but the requested facility could not be selected.");
                }
            }
            else
            {
                ObjectsPreviewPlugin.LogWarning(
                    "The requested hideout facility is not available: " + requestedAreaType);
            }

            DefaultUIButton returnToMenu = overlay != null
                ? RuntimeApi.Member(overlay.GetType(), "_returnToMenuButtonSpawner")
                    ?.GetValue(overlay) as DefaultUIButton
                : null;
            DynamicMapsBridge.EnsureExternalReturnButton(returnToMenu, screen.gameObject);
        }

        private static HideoutScreenRear FindActiveHideoutScreen()
        {
            HideoutScreenRear[] screens = Resources.FindObjectsOfTypeAll<HideoutScreenRear>();
            for (int i = 0; i < screens.Length; i++)
            {
                HideoutScreenRear screen = screens[i];
                if (screen != null && screen.gameObject != null &&
                    screen.gameObject.activeInHierarchy)
                {
                    return screen;
                }
            }
            return null;
        }

        private static bool TryInvokeAreaSelection(object target, string methodName, AreaData area)
        {
            if (target == null || area == null)
            {
                return false;
            }
            try
            {
                MethodInfo[] methods = target.GetType().GetMethods(
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                for (int i = 0; i < methods.Length; i++)
                {
                    MethodInfo method = methods[i];
                    ParameterInfo[] parameters = method.GetParameters();
                    if (method.Name == methodName && parameters.Length == 1 &&
                        parameters[0].ParameterType.IsInstanceOfType(area))
                    {
                        method.Invoke(target, new object[] { area });
                        return true;
                    }
                }
            }
            catch (Exception ex)
            {
                ObjectsPreviewPlugin.LogDebug(
                    "Unable to select the hideout facility through " + methodName + ": " + ex.Message);
            }
            return false;
        }

        private static string ReadTraderId(Trader trader)
        {
            if (trader == null)
            {
                return string.Empty;
            }
            PropertyInfo property = AccessTools.Property(trader.GetType(), "Id");
            object value = property != null ? property.GetValue(trader, null) : null;
            if (value == null)
            {
                FieldInfo field = AccessTools.Field(trader.GetType(), "Id") ??
                    AccessTools.Field(trader.GetType(), "_id");
                value = field != null ? field.GetValue(trader) : null;
            }
            return value != null ? value.ToString() : string.Empty;
        }
    }
}
