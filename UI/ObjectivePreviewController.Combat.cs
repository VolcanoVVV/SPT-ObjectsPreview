using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Comfort.Common;
using EFT;
using EFT.InventoryLogic;
using EFT.Quests;
using EFT.UI;
using EFT.UI.DragAndDrop;
using ObjectsPreview.Conditions;
using ObjectsPreview.Integrations;
using ObjectsPreview.Models;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ObjectsPreview.UI
{
    internal sealed partial class ObjectivePreviewController
    {
        private sealed class CombatRenderer : Renderer
        {
            private bool _killIconPending;
            private Action<Sprite> _killIconCallback;
            private float _nextKillIconRetry;
            private bool _bodyIconPending;
            private float _nextBodyIconRetry;
            private GameObject _bodyDiagram;
            private bool _combatThumbnailShowsBody;
            private float _combatThumbnailRotationElapsed;

            internal CombatRenderer(ObjectivePreviewController row) : base(row) { }

            internal override void Render(ObjectivePreviewKind kind)
            {
                BindCombatPreview(kind == ObjectivePreviewKind.Shot);
            }

            internal override void Reset()
            {
                HideCombatTooltip();
                _killIconPending = false;
                _bodyIconPending = false;
                _bodyDiagram = null;
                _combatThumbnailShowsBody = false;
                _combatThumbnailRotationElapsed = 0f;
                _killIconCallback = null;
            }

            internal override void Tick()
            {
                if (Row._model != null && Row._model.Kind == ObjectivePreviewKind.Kill &&
                    _killIconPending && Time.unscaledTime >= _nextKillIconRetry)
                {
                    RequestKillIcon();
                }
                if (Row._model != null &&
                    (Row._model.Kind == ObjectivePreviewKind.Shot ||
                     BodyPartDiagramFactory.HasKillBodyPartRequirement(Row._model)) &&
                    _bodyIconPending && Time.unscaledTime >= _nextBodyIconRetry)
                {
                    RequestBodyDiagram();
                }
                UpdateCombatThumbnailRotation();
            }

            private void BindCombatPreview(bool showBodyParts)
            {
                Row.PrepareTypeButton(showBodyParts ? string.Empty : "K", showBodyParts
                    ? new Color(0.12f, 0.20f, 0.14f, 0.96f)
                    : new Color(0.28f, 0.10f, 0.09f, 0.96f));

                if (showBodyParts)
                {
                    RequestBodyDiagram();
                }
                else
                {
                    Row._killIcon = Row.EnsureImage(KillIconName, 4f);
                    Row._killIcon.sprite = null;
                    Row._killIcon.color = Color.white;
                    Row._killIcon.preserveAspect = true;
                    Row._killIcon.raycastTarget = false;
                    Row._killIcon.enabled = false;
                    _killIconPending = true;
                    int version = Row._bindVersion;
                    _killIconCallback = sprite => OnKillIconLoaded(sprite, version);
                    RequestKillIcon();

                    if (BodyPartDiagramFactory.HasKillBodyPartRequirement(Row._model))
                    {
                        RequestBodyDiagram();
                    }
                }

                Row._input.Configure(
                    ShowCombatTooltip,
                    null,
                    () => Row.BuildComposedTooltip(
                        Row._model != null ? Row._model.Description : string.Empty),
                    ShowCombatTooltip,
                    HideCombatTooltip);

                if (Row._model.Combat != null && Row._model.Combat.ZoneIds.Count > 0 &&
                    DynamicMapsBridge.IsAvailable &&
                    AreaGeometryProvider.TryResolveAll(
                        Row._model.Combat.ZoneIds,
                        Row._model.MapInternalNames,
                        out Row._combatAreas))
                {
                    Row._areaPreview = Row._combatAreas[0];
                    Row.LocationView.PrepareMapPin(true);
                }
            }

            private void RequestBodyDiagram()
            {
                _nextBodyIconRetry = Time.unscaledTime + 0.5f;
                IList<string> bodyParts = null;
                float width = 24f;
                float height = 32f;
                if (Row._model != null && Row._model.Combat != null)
                {
                    bodyParts = Row._model.Combat.BodyParts;
                }
                _bodyDiagram = BodyPartDiagramFactory.Build(
                    Row._hostIcon.rectTransform,
                    bodyParts,
                    width,
                    height);
                _bodyIconPending = _bodyDiagram == null;
                RefreshCombatThumbnailVisibility();
                if (Row._typeText != null)
                {
                    if (BodyPartDiagramFactory.HasKillBodyPartRequirement(Row._model))
                    {
                        bool hasKillVisual = Row._killIcon != null && Row._killIcon.enabled && Row._killIcon.sprite != null;
                        Row._typeText.text = "K";
                        Row._typeText.gameObject.SetActive(!hasKillVisual && _bodyDiagram == null);
                    }
                    else
                    {
                        Row._typeText.text = _bodyIconPending ? "…" : string.Empty;
                        Row._typeText.gameObject.SetActive(_bodyIconPending);
                    }
                }
            }

            private void RequestKillIcon()
            {
                _nextKillIconRetry = Time.unscaledTime + 0.5f;
                // Reuse this binding's delegate so retries do not accumulate callbacks.
                KillIconResolver.RequestSprite(Row._model != null ? Row._model.Combat : null, _killIconCallback);
            }

            private void OnKillIconLoaded(Sprite sprite, int version)
            {
                if (version != Row._bindVersion || Row == null || Row._model == null || Row._model.Kind != ObjectivePreviewKind.Kill ||
                    Row._killIcon == null || sprite == null)
                {
                    return;
                }

                Row._killIcon.sprite = sprite;
                Row._killIcon.enabled = true;
                _killIconPending = false;
                RefreshCombatThumbnailVisibility();
                if (Row._typeText != null)
                {
                    Row._typeText.gameObject.SetActive(false);
                }
            }

            private void UpdateCombatThumbnailRotation()
            {
                if (!BodyPartDiagramFactory.HasKillBodyPartRequirement(Row._model) ||
                    Row._killIcon == null || !Row._killIcon.enabled || Row._killIcon.sprite == null ||
                    _bodyDiagram == null)
                {
                    return;
                }

                _combatThumbnailRotationElapsed += Time.unscaledDeltaTime;
                if (_combatThumbnailRotationElapsed < Settings.ItemRotationInterval)
                {
                    return;
                }

                _combatThumbnailRotationElapsed = 0f;
                _combatThumbnailShowsBody = !_combatThumbnailShowsBody;
                RefreshCombatThumbnailVisibility();
            }

            private void RefreshCombatThumbnailVisibility()
            {
                if (!BodyPartDiagramFactory.HasKillBodyPartRequirement(Row._model))
                {
                    return;
                }

                bool hasKillIcon = Row._killIcon != null && Row._killIcon.enabled && Row._killIcon.sprite != null;
                bool hasBodyDiagram = _bodyDiagram != null;
                if (!hasKillIcon && hasBodyDiagram)
                {
                    _combatThumbnailShowsBody = true;
                }
                else if (hasKillIcon && !hasBodyDiagram)
                {
                    _combatThumbnailShowsBody = false;
                }

                if (Row._killIcon != null)
                {
                    Row._killIcon.gameObject.SetActive(hasKillIcon && !_combatThumbnailShowsBody);
                }
                if (_bodyDiagram != null)
                {
                    _bodyDiagram.SetActive(hasBodyDiagram && _combatThumbnailShowsBody);
                }
            }

            private void ShowCombatTooltip()
            {
                if (Row._model == null || Row._view == null || Row._hostIcon == null)
                {
                    return;
                }

                Inventory inventory = Row._questController != null &&
                    Row._questController.InventoryController != null
                    ? Row._questController.InventoryController.Inventory
                    : null;
                CombatObjectiveTooltip.Show(
                    Row._model,
                    Row._view._description,
                    Row._hostIcon.rectTransform,
                    inventory,
                    Row.TryGetNativeQuestIcon());
            }

            private static void HideCombatTooltip()
            {
                CombatObjectiveTooltip.Hide();
            }
        }
    }
}
