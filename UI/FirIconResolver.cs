using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace ObjectsPreview.UI
{
    internal static class FirIconResolver
    {
        private static readonly string[] FoundInRaidViewTypes =
        {
            "EFT.UI.ItemWideView, Assembly-CSharp",
            "EFT.UI.SelectingItemView, Assembly-CSharp"
        };

        private static Sprite _cachedSprite;

        internal static bool TryGetSprite(out Sprite sprite)
        {
            if (_cachedSprite != null)
            {
                sprite = _cachedSprite;
                return true;
            }

            if (TryGetSerializedSprite(
                    "EFT.UI.DragAndDrop.QuestItemViewPanel, Assembly-CSharp",
                    "_foundInRaidSprite",
                    out sprite))
            {
                _cachedSprite = sprite;
                return true;
            }

            for (int i = 0; i < FoundInRaidViewTypes.Length; i++)
            {
                if (TryGetSpriteFromGameObject(FoundInRaidViewTypes[i], "_foundInRaid", out sprite))
                {
                    _cachedSprite = sprite;
                    return true;
                }
            }

            sprite = null;
            return false;
        }

        internal static void Shutdown()
        {
            _cachedSprite = null;
        }

        private static bool TryGetSerializedSprite(string typeName, string fieldName, out Sprite sprite)
        {
            Type type = Type.GetType(typeName, false);
            var field = type != null ? RuntimeApi.Member(type, fieldName) : null;
            if (type != null && field != null)
            {
#if IL2CPP
                var instances = Resources.FindObjectsOfTypeAll(Il2CppInterop.Runtime.Il2CppType.From(type));
#else
                UnityEngine.Object[] instances = Resources.FindObjectsOfTypeAll(type);
#endif
                for (int i = 0; i < instances.Length; i++)
                {
                    sprite = field.GetValue(instances[i]) as Sprite;
                    if (sprite != null)
                    {
                        return true;
                    }
                }
            }

            sprite = null;
            return false;
        }

        private static bool TryGetSpriteFromGameObject(string typeName, string fieldName, out Sprite sprite)
        {
            Type type = Type.GetType(typeName, false);
            var field = type != null ? RuntimeApi.Member(type, fieldName) : null;
            if (type != null && field != null)
            {
#if IL2CPP
                var instances = Resources.FindObjectsOfTypeAll(Il2CppInterop.Runtime.Il2CppType.From(type));
#else
                UnityEngine.Object[] instances = Resources.FindObjectsOfTypeAll(type);
#endif
                for (int i = 0; i < instances.Length; i++)
                {
                    GameObject iconObject = field.GetValue(instances[i]) as GameObject;
                    if (iconObject == null)
                    {
                        continue;
                    }

                    Image[] images = iconObject.GetComponentsInChildren<Image>(true);
                    for (int imageIndex = 0; imageIndex < images.Length; imageIndex++)
                    {
                        if (images[imageIndex] != null && images[imageIndex].sprite != null)
                        {
                            sprite = images[imageIndex].sprite;
                            return true;
                        }
                    }
                }
            }

            sprite = null;
            return false;
        }
    }
}
