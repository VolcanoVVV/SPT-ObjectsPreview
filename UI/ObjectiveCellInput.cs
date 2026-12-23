using System;
using System.Collections.Generic;
using EFT.UI;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace ObjectsPreview.UI
{
    internal sealed class ObjectiveCellInput : MonoBehaviour, IPointerClickHandler, IPointerEnterHandler, IPointerExitHandler
    {
#if IL2CPP
        public ObjectiveCellInput(System.IntPtr pointer) : base(pointer) { }
#endif
        private Action _singleClick;
        private Action _doubleClick;
        private Action _pointerEnter;
        private Action _pointerExit;
        private Func<string> _tooltipText;
        private Func<IList<ObjectiveTooltipVisualPage>> _tooltipVisualPages;
        private float _lastClickTime = -10f;
        private static ObjectiveCellInput _tooltipOwner;

        internal void Configure(
            Action singleClick,
            Action doubleClick,
            Func<string> tooltipText,
            Action pointerEnter = null,
            Action pointerExit = null,
            Func<IList<ObjectiveTooltipVisualPage>> tooltipVisualPages = null)
        {
            HideTooltip();
            _singleClick = singleClick;
            _doubleClick = doubleClick;
            _tooltipText = tooltipText;
            _tooltipVisualPages = tooltipVisualPages;
            _pointerEnter = pointerEnter;
            _pointerExit = pointerExit;
            _lastClickTime = -10f;
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData == null || eventData.button != PointerEventData.InputButton.Left)
            {
                return;
            }

            float now = Time.unscaledTime;
            bool doubleClick = eventData.clickCount >= 2 || now - _lastClickTime <= Settings.DoubleClickWindow;
            _lastClickTime = now;

            if (doubleClick && _doubleClick != null)
            {
                _lastClickTime = -10f;
                _doubleClick();
                return;
            }

            _singleClick?.Invoke();
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            // Ignore an ancestor handler when the actual hit is a nested control.
            GameObject hit = eventData != null ? eventData.pointerCurrentRaycast.gameObject : null;
            if (hit != null && hit.GetComponentInParent<ObjectiveCellInput>() != this) return;
            ClaimTooltip();
            if (_pointerEnter != null)
            {
                _pointerEnter();
            }
            else
            {
                ShowTooltip();
            }
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            HideTooltip();
        }

        internal void ShowTooltip()
        {
            ClaimTooltip();
            string text = _tooltipText != null ? _tooltipText() : string.Empty;
            if (string.IsNullOrEmpty(text))
            {
                return;
            }

            if (ItemUiContext.Instance != null && ItemUiContext.Instance.Tooltip != null)
            {
                ItemUiContext.Instance.Tooltip.Close();
            }
            QuestObjectiveView view = GetComponentInParent<QuestObjectiveView>();
            TMP_Text styleSource = view != null ? view._description : null;
            UnifiedObjectiveTooltip.Show(text, transform as RectTransform, styleSource,
                _tooltipVisualPages != null ? _tooltipVisualPages() : null);
        }

        internal void HideTooltip()
        {
            if (!ReleaseTooltipOwner(this)) return;
            _pointerExit?.Invoke();
            CloseTooltips();
        }

        private void ClaimTooltip()
        {
            if (ReferenceEquals(_tooltipOwner, this)) return;
            ObjectiveCellInput previous = _tooltipOwner;
            _tooltipOwner = null;
            if (previous != null) previous._pointerExit?.Invoke();
            CloseTooltips();
            _tooltipOwner = this;
        }

        private static bool ReleaseTooltipOwner(ObjectiveCellInput owner)
        {
            if (ReferenceEquals(owner, null) || !ReferenceEquals(_tooltipOwner, owner)) return false;
            _tooltipOwner = null;
            return true;
        }

        private static void CloseTooltips()
        {
            UnifiedObjectiveTooltip.Hide();
            CombatObjectiveTooltip.Hide();
            if (ItemUiContext.Instance != null && ItemUiContext.Instance.Tooltip != null)
            {
                ItemUiContext.Instance.Tooltip.Close();
            }
        }

        private void OnDisable()
        {
            HideTooltip();
        }

        private void OnDestroy() { HideTooltip(); }
    }
}
