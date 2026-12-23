using TMPro;
using UnityEngine;

namespace ObjectsPreview.UI
{
    /// <summary>
    /// Moves an overflowing single-line title inside a RectMask2D viewport.
    /// Short titles remain completely static. Long titles pause briefly at
    /// either edge and scroll back, so no text is permanently hidden.
    /// </summary>
    internal sealed class ScrollingTitle : MonoBehaviour
    {
#if IL2CPP
        public ScrollingTitle(System.IntPtr pointer) : base(pointer) { }
#endif
        private const float PixelsPerSecond = 38f;
        private const float EdgePauseSeconds = 0.85f;
        private TMP_Text _text;
        private RectTransform _textRect;
        private RectTransform _viewport;
        private string _lastText;
        private float _lastViewportWidth = -1f;
        private float _overflow;
        private float _offset;
        private float _direction = 1f;
        private float _pauseUntil;

        internal static void Attach(TMP_Text text, RectTransform viewport)
        {
            if (text == null || viewport == null)
            {
                return;
            }

            ScrollingTitle scrolling = viewport.gameObject.AddComponent<ScrollingTitle>();
            scrolling._text = text;
            scrolling._textRect = text.rectTransform;
            scrolling._viewport = viewport;
            scrolling.ResetPosition();
        }

        private void LateUpdate()
        {
            if (_text == null || _textRect == null || _viewport == null)
            {
                return;
            }

            float viewportWidth = Mathf.Max(0f, _viewport.rect.width);
            if (!string.Equals(_lastText, _text.text, System.StringComparison.Ordinal) ||
                Mathf.Abs(_lastViewportWidth - viewportWidth) > 0.25f)
            {
                _lastText = _text.text;
                _lastViewportWidth = viewportWidth;
                float preferredWidth = Mathf.Ceil(_text.GetPreferredValues(_text.text).x) + 4f;
                _textRect.sizeDelta = new Vector2(
                    Mathf.Max(viewportWidth, preferredWidth),
                    _textRect.sizeDelta.y);
                _overflow = Mathf.Max(0f, preferredWidth - viewportWidth);
                ResetPosition();
            }

            if (_overflow <= 0.5f || Time.unscaledTime < _pauseUntil)
            {
                return;
            }

            _offset += _direction * PixelsPerSecond * Time.unscaledDeltaTime;
            if (_offset >= _overflow)
            {
                _offset = _overflow;
                _direction = -1f;
                _pauseUntil = Time.unscaledTime + EdgePauseSeconds;
            }
            else if (_offset <= 0f)
            {
                _offset = 0f;
                _direction = 1f;
                _pauseUntil = Time.unscaledTime + EdgePauseSeconds;
            }

            _textRect.anchoredPosition = new Vector2(-_offset, 0f);
        }

        private void ResetPosition()
        {
            _offset = 0f;
            _direction = 1f;
            _pauseUntil = Time.unscaledTime + EdgePauseSeconds;
            if (_textRect != null)
            {
                _textRect.anchoredPosition = Vector2.zero;
            }
        }
    }
}
