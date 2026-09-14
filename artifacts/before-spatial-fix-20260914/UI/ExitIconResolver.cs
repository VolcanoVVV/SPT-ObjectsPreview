using EFT.UI.Map;
using EFT.UI.SessionEnd;
using UnityEngine;
using UnityEngine.UI;

namespace ObjectsPreview.UI
{
    internal static class ExitIconResolver
    {
        private const float RetryIntervalSeconds = 2f;

        private static Sprite _sprite;
        private static float _nextSearchTime;

        internal static bool TryGetSprite(out Sprite sprite)
        {
            if (_sprite != null)
            {
                sprite = _sprite;
                return true;
            }

            if (Time.unscaledTime < _nextSearchTime)
            {
                sprite = null;
                return false;
            }

            _nextSearchTime = Time.unscaledTime + RetryIntervalSeconds;
            _sprite = FindSurvivedSprite() ?? FindExtractionPointSprite();
            sprite = _sprite;
            return sprite != null;
        }

        internal static void Reset()
        {
            _sprite = null;
            _nextSearchTime = 0f;
        }

        private static Sprite FindSurvivedSprite()
        {
            try
            {
                SessionResultExitStatus[] screens =
                    Resources.FindObjectsOfTypeAll<SessionResultExitStatus>();
                for (int i = 0; i < screens.Length; i++)
                {
                    GameObject survived = screens[i] != null ? screens[i]._survivedPanel : null;
                    if (survived == null)
                    {
                        continue;
                    }

                    SessionResultPanel panel = survived.GetComponentInChildren<SessionResultPanel>(true);
                    if (panel != null && panel._icon != null)
                    {
                        return panel._icon;
                    }

                    Image image = survived.GetComponentInChildren<Image>(true);
                    if (image != null && image.sprite != null)
                    {
                        return image.sprite;
                    }
                }
            }
            catch (System.Exception ex)
            {
                ObjectsPreviewPlugin.LogDebug("Unable to resolve native survived icon: " + ex.Message);
            }

            return null;
        }

        private static Sprite FindExtractionPointSprite()
        {
            try
            {
                ExtractionPointView[] views = Resources.FindObjectsOfTypeAll<ExtractionPointView>();
                for (int i = 0; i < views.Length; i++)
                {
                    ExtractionPointView view = views[i];
                    if (view == null)
                    {
                        continue;
                    }

                    if (view._whiteIcon != null && view._whiteIcon.sprite != null)
                    {
                        return view._whiteIcon.sprite;
                    }

                    Image image = view._icon != null
                        ? view._icon.GetComponentInChildren<Image>(true)
                        : null;
                    if (image != null && image.sprite != null)
                    {
                        return image.sprite;
                    }
                }
            }
            catch (System.Exception ex)
            {
                ObjectsPreviewPlugin.LogDebug("Unable to resolve native extraction icon: " + ex.Message);
            }

            return null;
        }
    }
}
