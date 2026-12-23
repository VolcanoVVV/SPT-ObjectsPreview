using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ObjectsPreview.UI
{
    /// <summary>
    /// Places a regular Unity Image immediately after a substring rendered by
    /// TextMeshPro. This lets native game sprites participate in text rows
    /// without copying them into a TMP sprite asset.
    /// </summary>
    internal sealed class InlineTextIconLayout : MonoBehaviour
    {
#if IL2CPP
        public InlineTextIconLayout(System.IntPtr pointer) : base(pointer) { }
#endif
        private TMP_Text _text;
        private RectTransform _icon;
        private string _needle;
        private Vector2 _size;
        private Vector2 _offset;
        private int _remainingAttempts;

        internal static void Attach(
            TMP_Text text,
            Image icon,
            string needle,
            Vector2 size,
            Vector2 offset)
        {
            if (text == null || icon == null || string.IsNullOrEmpty(needle))
            {
                return;
            }

            InlineTextIconLayout layout = icon.gameObject.AddComponent<InlineTextIconLayout>();
            layout._text = text;
            layout._icon = icon.rectTransform;
            layout._needle = needle;
            layout._size = size;
            layout._offset = offset;
            layout._remainingAttempts = 12;

            RectTransform textRect = text.rectTransform;
            layout._icon.anchorMin = textRect.pivot;
            layout._icon.anchorMax = textRect.pivot;
            layout._icon.pivot = new Vector2(0f, 0.5f);
            layout._icon.sizeDelta = size;
            layout.TryPosition();
        }

        private void LateUpdate()
        {
            if (TryPosition() || --_remainingAttempts <= 0)
            {
                enabled = false;
            }
        }

        private bool TryPosition()
        {
            if (_text == null || _icon == null || string.IsNullOrEmpty(_text.text))
            {
                return false;
            }

            int start = _text.text.IndexOf(_needle, System.StringComparison.Ordinal);
            if (start < 0)
            {
                return false;
            }

            _text.ForceMeshUpdate();
            TMP_TextInfo textInfo = _text.textInfo;
            if (textInfo == null || textInfo.characterCount == 0)
            {
                return false;
            }

            int sourceIndex = start + _needle.Length - 1;
            int characterIndex = -1;
            for (int i = 0; i < textInfo.characterCount; i++)
            {
                TMP_CharacterInfo character = textInfo.characterInfo[i];
                if (character.index > sourceIndex)
                {
                    break;
                }
                characterIndex = i;
            }

            if (characterIndex < 0)
            {
                return false;
            }

            TMP_CharacterInfo end = textInfo.characterInfo[characterIndex];
            _icon.sizeDelta = _size;
            _icon.anchoredPosition = new Vector2(
                end.topRight.x + _offset.x,
                (end.ascender + end.descender) * 0.5f + _offset.y);
            _icon.SetAsLastSibling();
            return true;
        }
    }
}
