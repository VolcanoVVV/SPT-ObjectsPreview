using UnityEngine;

namespace ObjectsPreview.UI
{
    internal static class ObjectiveButtonLayout
    {
        internal const float Gap = 4f;

        internal static float ButtonSize(float cellSize)
        {
            return Mathf.Clamp(cellSize * 0.5f, 22f, 28f);
        }

        // Sibling buttons stay centered within the row, to the left of the item.
        internal static Vector2 SideButtonCenter(Vector2 hostPosition, Vector2 hostSize,
            Vector2 hostPivot, float buttonSize, int column)
        {
            return new Vector2(
                hostPosition.x - hostSize.x * hostPivot.x - Gap - buttonSize * 0.5f -
                    column * (buttonSize + Gap),
                hostPosition.y + (0.5f - hostPivot.y) * hostSize.y);
        }
    }
}
