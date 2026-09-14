using System;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using ObjectsPreview.Integrations;
using ObjectsPreview.Patches;
using ObjectsPreview.UI;

namespace ObjectsPreview
{
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    public sealed class ObjectsPreviewPlugin : BaseUnityPlugin
    {
        internal const string PluginGuid = "com.volcano.objects-preview";
        internal const string PluginName = "Volcano-ObjectsPreview 火山家的任务目标预览";
        internal const string PluginVersion = "0.26.4";

        internal static ObjectsPreviewPlugin Instance { get; private set; }

        private Harmony _harmony;

        private void Awake()
        {
            Instance = this;
            try
            {
                Settings.Bind(Config);
                Config.SettingChanged += OnSettingChanged;
                DynamicMapsBridge.RefreshAvailability();
                ServerMetadataProvider.BeginLoad();

                _harmony = new Harmony(PluginGuid);
                ApplyPatchesIndividually();

                Logger.LogInfo(string.Format(
                    "{0} {1} loaded. Dynamic Maps: {2}; hidden objective preview default: off.",
                    PluginName,
                    PluginVersion,
                    DynamicMapsBridge.IsAvailable ? "detected" : "not detected"));
            }
            catch (Exception ex)
            {
                Logger.LogError("ObjectsPreview initialization failed: " + ex);
            }
        }

        private void ApplyPatchesIndividually()
        {
            Type[] patchTypes =
            {
                typeof(HiddenObjectiveVisibilityPatch),
                typeof(QuestObjectiveViewShowPatch),
                typeof(QuestObjectiveViewClosePatch)
            };

            for (int i = 0; i < patchTypes.Length; i++)
            {
                try
                {
                    _harmony.CreateClassProcessor(patchTypes[i]).Patch();
                    LogDebug("Applied patch: " + patchTypes[i].Name);
                }
                catch (Exception ex)
                {
                    Logger.LogError("Failed to apply patch " + patchTypes[i].Name + ": " + ex);
                }
            }
        }

        private void OnSettingChanged(object sender, SettingChangedEventArgs args)
        {
            try
            {
                DynamicMapsBridge.RefreshAvailability();
                HiddenObjectiveVisibilityPatch.RefreshActiveViews();
                ObjectivePreviewController.RefreshAll();
            }
            catch (Exception ex)
            {
                Logger.LogError("ObjectsPreview settings refresh failed: " + ex);
            }
        }

        private void Update()
        {
            ServerMetadataProvider.Tick();
            AreaGeometryProvider.Tick();
            if (ServerMetadataProvider.ConsumeRefreshRequest())
            {
                ObjectivePreviewController.RefreshAll();
            }
        }

        private void OnDestroy()
        {
            try
            {
                Config.SettingChanged -= OnSettingChanged;
                ObjectivePreviewController.Shutdown();
                CombatObjectiveTooltip.Shutdown();
                AreaObjectiveTooltip.Shutdown();
                UnifiedObjectiveTooltip.Shutdown();
                FirIconResolver.Shutdown();
                DynamicMapsBridge.Shutdown();
                ObjectsPreview.UI.ItemIconCache.ShutdownCache();
                ProgressObjectiveResolver.Shutdown();
                ExitIconResolver.Reset();
                KillIconResolver.Reset();
                ServerMetadataProvider.Shutdown();
                _harmony?.UnpatchSelf();
            }
            catch (Exception ex)
            {
                Logger.LogError("ObjectsPreview shutdown failed: " + ex);
            }
            finally
            {
                Instance = null;
            }
        }

        internal static void LogDebug(string message)
        {
            if (Settings.IsDebugLoggingEnabled)
            {
                Instance?.Logger.LogInfo("[debug] " + message);
            }
        }

        internal static void LogWarning(string message)
        {
            Instance?.Logger.LogWarning(message);
        }

        internal static void LogInfo(string message)
        {
            Instance?.Logger.LogInfo(message);
        }

        internal static void LogError(string message)
        {
            Instance?.Logger.LogError(message);
        }
    }
}
