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
        private GameObject EnsureAuxiliaryButton(string name)
        {
            Transform parent = _hostIcon.transform.parent;
            Transform slot = parent.Find(name + ".Slot");
            if (slot == null)
            {
                slot = RuntimeApi.Create(name + ".Slot", typeof(RectTransform)).transform;
                slot.SetParent(parent, false);
            }
            Transform existing = slot.Find(name) ?? parent.Find(name) ?? _hostIcon.transform.Find(name);
            GameObject button = existing != null ? existing.gameObject :
                RuntimeApi.Create(name, typeof(RectTransform), typeof(Image));
            button.transform.SetParent(slot, false);
            slot.gameObject.SetActive(true);
            return button;
        }

        private void ReflowAuxiliaryButtons()
        {
            int column = 0;
            if (_buildButton != null && _buildButton.gameObject.activeSelf)
                PositionAuxiliaryButton(_buildButton.rectTransform, column++);
            if (_mapPin != null && _mapPin.gameObject.activeSelf)
                PositionAuxiliaryButton(_mapPin.rectTransform, column);
        }

        private void PositionAuxiliaryButton(RectTransform button, int column)
        {
            RectTransform host = _hostIcon.rectTransform;
            RectTransform slot = (RectTransform)button.parent;
            float size = ObjectiveButtonLayout.ButtonSize(host.sizeDelta.x);
            slot.localScale = host.localScale;
            slot.localRotation = host.localRotation;
            slot.anchorMin = host.anchorMin;
            slot.anchorMax = host.anchorMax;
            slot.pivot = new Vector2(0.5f, 0.5f);
            slot.sizeDelta = new Vector2(size, size);
            button.anchorMin = button.anchorMax = new Vector2(0f, 0.5f);
            button.pivot = new Vector2(0f, 0.5f);
            button.anchoredPosition = Vector2.zero;
            button.sizeDelta = new Vector2(size, size);
            int reference = Mathf.Max(0, host.GetSiblingIndex() - column);
            slot.SetSiblingIndex(slot.GetSiblingIndex() < reference ? Mathf.Max(0, reference - 1) : reference);
            if (host.parent.GetComponent<LayoutGroup>() != null)
            {
                LayoutElement layout = slot.GetComponent<LayoutElement>() ?? slot.gameObject.AddComponent<LayoutElement>();
                layout.minWidth = layout.preferredWidth = size + ObjectiveButtonLayout.Gap;
                layout.minHeight = layout.preferredHeight = size;
                layout.flexibleWidth = layout.flexibleHeight = 0f;
            }
            else
            {
                slot.anchoredPosition = ObjectiveButtonLayout.SideButtonCenter(
                    host.anchoredPosition, host.sizeDelta, host.pivot, size, column);
            }
        }

        private void BindInfoPreview()
        {
            PrepareTypeButton("i", new Color(0.20f, 0.20f, 0.20f, 0.94f));
            _input.Configure(ShowCurrentTooltip, null, () => BuildComposedTooltip(
                _model != null ? _model.Description : string.Empty));
        }

        private Sprite TryGetNativeQuestIcon()
        {
            try
            {
                return EFTHardSettings.Instance != null &&
                    EFTHardSettings.Instance.StaticIcons != null
                    ? EFTHardSettings.Instance.StaticIcons.GetQuestIcon(_condition)
                    : null;
            }
            catch
            {
                return null;
            }
        }

        private void PrepareRewardStyleCell()
        {
            float size = Settings.CellSize;
            _hostIcon.gameObject.SetActive(true);
            ConfigurePreviewHost(size);

            _hostIcon.sprite = null;
            _hostIcon.color = new Color(0.13f, 0.13f, 0.13f, 0.96f);
            _hostIcon.type = Image.Type.Simple;
            _hostIcon.preserveAspect = false;
            _hostIcon.raycastTarget = true;

            ConfigureOutline(new Color(0.48f, 0.46f, 0.39f, 0.9f));

            _itemImage = EnsureImage(ItemImageName, 0f);
            // A newly created Unity UI Image renders its default white texture when
            // no sprite has been assigned yet. Keep it disabled until the async item
            // icon render has produced a valid sprite.
            _itemImage.sprite = null;
            _itemImage.color = Color.white;
            _itemImage.enabled = false;
            _itemImage.preserveAspect = true;
            _itemImage.raycastTarget = false;
            ConfigureItemImageScale();

            TMP_Text styleSource = _view._description;
            _countText = EnsureText(CountTextName, styleSource, TextAlignmentOptions.BottomRight, 13f, Color.white);
            _moreText = EnsureText(MoreTextName, styleSource, TextAlignmentOptions.TopRight, 13f, new Color(0.95f, 0.82f, 0.35f));
            _firIcon = EnsureImage(FirIconName, 0f);
            RectTransform firRect = _firIcon.rectTransform;
            float firSize = Mathf.Clamp(size * 0.28f, 11f, 18f);
            firRect.anchorMin = Vector2.zero;
            firRect.anchorMax = Vector2.zero;
            firRect.pivot = Vector2.zero;
            firRect.sizeDelta = new Vector2(firSize, firSize);
            firRect.anchoredPosition = new Vector2(2f, 2f);
            _firIcon.color = Color.white;
            _firIcon.preserveAspect = true;
            _firIcon.raycastTarget = false;
            _firIcon.enabled = false;
            _doneText = EnsureText(DoneTextName, styleSource, TextAlignmentOptions.Center, size * 0.78f, new Color(0.55f, 0.95f, 0.35f, 0.95f));
            _doneText.text = "✓";
            _doneText.fontStyle = FontStyles.Bold;
            _doneText.outlineWidth = 0.18f;
            _doneText.outlineColor = new Color32(20, 20, 20, 230);
            _doneText.transform.SetAsLastSibling();
            EnsureInput();
        }

        private void ApplyFirIcon()
        {
            if (_firIcon == null)
            {
                return;
            }

            if (_model == null || !_model.FoundInRaid)
            {
                _firIcon.enabled = false;
                return;
            }

            if (FirIconResolver.TryGetSprite(out Sprite sprite))
            {
                _firIcon.sprite = sprite;
                _firIcon.enabled = true;
            }
            else
            {
                _firIcon.enabled = false;
                ObjectsPreviewPlugin.LogDebug("Native found-in-raid icon is not loaded yet; will retry after item icon rendering.");
            }
        }

        private void ConfigureItemImageScale()
        {
            float inset = (1f - Settings.ImageScale) * 0.5f;
            RectTransform rect = _itemImage.rectTransform;
            rect.anchorMin = new Vector2(inset, inset);
            rect.anchorMax = new Vector2(1f - inset, 1f - inset);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        private void PrepareTypeButton(string symbol, Color background, float size = 30f)
        {
            RestoreVisualChildren();
            _hostIcon.gameObject.SetActive(true);
            ConfigurePreviewHost(size);
            _hostIcon.sprite = null;
            _hostIcon.color = background;
            _hostIcon.type = Image.Type.Simple;
            _hostIcon.preserveAspect = false;
            _hostIcon.raycastTarget = true;

            ConfigureOutline(new Color(0.58f, 0.56f, 0.47f, 0.8f));

            _typeText = EnsureText(
                TypeTextName,
                _view._description,
                TextAlignmentOptions.Center,
                Mathf.Clamp(size * 0.6f, 18f, 32f),
                Color.white);
            _typeText.text = symbol;
            EnsureInput();
        }

        private Image EnsurePreviewHost(Image sourceIcon)
        {
            if (sourceIcon == null || sourceIcon.transform.parent == null)
            {
                return null;
            }

            Transform parent = sourceIcon.transform.parent;
            Transform existing = parent.Find(PreviewHostName);
            GameObject hostObject;
            if (existing != null)
            {
                hostObject = existing.gameObject;
            }
            else
            {
                hostObject = RuntimeApi.Create(PreviewHostName, typeof(RectTransform), typeof(Image));
                hostObject.transform.SetParent(parent, false);
                hostObject.SetActive(false);
            }

            int hostIndex = hostObject.transform.GetSiblingIndex();
            int sourceIndex = sourceIcon.transform.GetSiblingIndex();
            int targetIndex = hostIndex < sourceIndex ? sourceIndex - 1 : sourceIndex;
            hostObject.transform.SetSiblingIndex(Mathf.Max(0, targetIndex));

            Image image = hostObject.GetComponent<Image>();
            image.sprite = null;
            image.raycastTarget = true;
            return image;
        }

        private void ConfigurePreviewHost(float size)
        {
            RectTransform rect = _hostIcon.rectTransform;
            rect.sizeDelta = new Vector2(size, size);

            LayoutGroup layout = rect.parent != null ? rect.parent.GetComponent<LayoutGroup>() : null;
            if (layout != null)
            {
                _layoutElement = _hostIcon.GetComponent<LayoutElement>();
                if (_layoutElement == null)
                {
                    _layoutElement = _hostIcon.gameObject.AddComponent<LayoutElement>();
                    _ownsLayoutElement = true;
                }
                else if (!_ownsLayoutElement)
                {
                    _originalLayoutMinWidth = _layoutElement.minWidth;
                    _originalLayoutPreferredWidth = _layoutElement.preferredWidth;
                    _originalLayoutMinHeight = _layoutElement.minHeight;
                    _originalLayoutPreferredHeight = _layoutElement.preferredHeight;
                }

                // The slot is 2px wider than the visible cell so the 1px outline on the
                // right edge is not overlapped by the native icon that follows the cell.
                _layoutElement.minWidth = size + 2f;
                _layoutElement.preferredWidth = size + 2f;
                _layoutElement.minHeight = size;
                _layoutElement.preferredHeight = size;
                return;
            }

            // Some quest objective rows position their children manually instead of
            // using a LayoutGroup. Mirror the native icon's anchors and place the
            // independent preview immediately to its left without moving that icon.
            RectTransform sourceRect = _view._icon.rectTransform;
            rect.anchorMin = sourceRect.anchorMin;
            rect.anchorMax = sourceRect.anchorMax;
            rect.pivot = sourceRect.pivot;
            rect.localScale = sourceRect.localScale;
            rect.localRotation = sourceRect.localRotation;

            float sourceWidth = sourceRect.rect.width;
            if (sourceWidth <= 0f)
            {
                sourceWidth = Mathf.Max(1f, Mathf.Abs(sourceRect.sizeDelta.x));
            }

            float sourceHeight = sourceRect.rect.height;
            if (sourceHeight <= 0f)
            {
                sourceHeight = Mathf.Max(1f, Mathf.Abs(sourceRect.sizeDelta.y));
            }

            float x = sourceRect.anchoredPosition.x
                - sourceWidth * sourceRect.pivot.x
                - PreviewSpacing
                - size * (1f - rect.pivot.x);
            float sourceCenterY = sourceRect.anchoredPosition.y + (0.5f - sourceRect.pivot.y) * sourceHeight;
            float y = sourceCenterY - (0.5f - rect.pivot.y) * size;
            rect.anchoredPosition = new Vector2(x, y);
        }

        private void ConfigureOutline(Color color)
        {
            _outline = _hostIcon.GetComponent<Outline>();
            if (_outline == null)
            {
                _outline = _hostIcon.gameObject.AddComponent<Outline>();
                _ownsOutline = true;
            }
            else if (!_ownsOutline)
            {
                _originalOutlineEnabled = _outline.enabled;
                _originalOutlineColor = _outline.effectColor;
                _originalOutlineDistance = _outline.effectDistance;
            }

            _outline.enabled = true;
            _outline.effectColor = color;
            // Slightly thicker than 1px: at fractional row offsets a 1px outline edge can
            // be rounded away entirely, which removed the right border on some rows.
            _outline.effectDistance = new Vector2(1.5f, -1.5f);
        }

        private Image EnsureImage(string name, float padding)
        {
            Transform existing = _hostIcon.transform.Find(name);
            GameObject gameObject = existing != null ? existing.gameObject : RuntimeApi.Create(name, typeof(RectTransform), typeof(Image));
            gameObject.transform.SetParent(_hostIcon.transform, false);
            gameObject.SetActive(true);
            RectTransform rect = gameObject.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(padding, padding);
            rect.offsetMax = new Vector2(-padding, -padding);
            return gameObject.GetComponent<Image>();
        }

        private TMP_Text EnsureText(string name, TMP_Text source, TextAlignmentOptions alignment, float fontSize, Color color)
        {
            Transform existing = _hostIcon.transform.Find(name);
            GameObject gameObject = existing != null ? existing.gameObject : RuntimeApi.Create(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            gameObject.transform.SetParent(_hostIcon.transform, false);
            gameObject.SetActive(true);
            RectTransform rect = gameObject.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(2f, 1f);
            rect.offsetMax = new Vector2(-2f, -1f);
            TMP_Text text = gameObject.GetComponent<TMP_Text>();
            if (source != null)
            {
                text.font = source.font;
            }
            text.fontSize = fontSize;
            text.alignment = alignment;
            text.color = color;
            text.raycastTarget = false;
            text.enableWordWrapping = false;
            return text;
        }

        private void EnsureInput()
        {
            _input = _hostIcon.GetComponent<ObjectiveCellInput>();
            if (_input == null)
            {
                _input = _hostIcon.gameObject.AddComponent<ObjectiveCellInput>();
            }
        }

        private void CaptureOriginalState()
        {
            _originalSprite = _hostIcon.sprite;
            _originalColor = _hostIcon.color;
            _originalImageType = _hostIcon.type;
            _originalPreserveAspect = _hostIcon.preserveAspect;
            _originalRaycastTarget = _hostIcon.raycastTarget;
            _originalActiveSelf = _hostIcon.gameObject.activeSelf;
            _originalSizeDelta = _hostIcon.rectTransform.sizeDelta;
        }

        private void RestoreVisualChildren()
        {
            SetChildActive(ItemImageName, false);
            SetChildActive(CountTextName, false);
            SetChildActive(LegacyFirTextName, false);
            SetChildActive(FirIconName, false);
            SetChildActive(MoreTextName, false);
            SetChildActive(TypeTextName, false);
            SetChildActive(DoneTextName, false);
            SetChildActive(BodyDiagramName, false);
            SetChildActive(KillIconName, false);
            SetChildActive(ActionIconName, false);
            SetChildActive(ProgressIconName, false);
            SetChildActive(QuestBadgeIconName, false);
            SetChildActive(SellBadgeIconName, false);
            SetChildActive(MapPinName, false);
            SetChildActive(BuildButtonName, false);
            _itemImage = null;
            _firIcon = null;
            _countText = null;
            _moreText = null;
            _typeText = null;
            _doneText = null;
            _killIcon = null;
            _actionIcon = null;
            _progressIcon = null;
            _questBadgeIcon = null;
            _sellBadgeIcon = null;
            _mapPin = null;
            _mapPinInput = null;
            _buildButton = null;
            _buildButtonInput = null;
        }

        private void SetChildActive(string name, bool active)
        {
            if (_hostIcon == null)
            {
                return;
            }
            if (name == MapPinName || name == BuildButtonName)
            {
                Transform slot = _hostIcon.transform.parent.Find(name + ".Slot");
                if (slot != null)
                {
                    slot.gameObject.SetActive(active);
                    return;
                }
            }
            Transform child = _hostIcon.transform.Find(name);
            if (child == null && (name == MapPinName || name == BuildButtonName))
                child = _hostIcon.transform.parent.Find(name);
            if (child != null)
            {
                child.gameObject.SetActive(active);
            }
        }
    }
}
