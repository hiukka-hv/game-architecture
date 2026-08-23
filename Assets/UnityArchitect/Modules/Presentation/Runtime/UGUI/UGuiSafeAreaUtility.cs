using System;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.UGUI.Presentation
{
    public static class UGuiSafeAreaUtility
    {
        public static Rect CalculateNormalizedAnchors(
            Rect safeArea,
            Vector2 screenSize)
        {
            ValidateFinitePositive(screenSize.x, nameof(screenSize));
            ValidateFinitePositive(screenSize.y, nameof(screenSize));
            ValidateFinite(safeArea.xMin, nameof(safeArea));
            ValidateFinite(safeArea.yMin, nameof(safeArea));
            ValidateFinite(safeArea.xMax, nameof(safeArea));
            ValidateFinite(safeArea.yMax, nameof(safeArea));

            float left = Mathf.Clamp(
                Mathf.Min(safeArea.xMin, safeArea.xMax),
                0f,
                screenSize.x);
            float right = Mathf.Clamp(
                Mathf.Max(safeArea.xMin, safeArea.xMax),
                0f,
                screenSize.x);
            float bottom = Mathf.Clamp(
                Mathf.Min(safeArea.yMin, safeArea.yMax),
                0f,
                screenSize.y);
            float top = Mathf.Clamp(
                Mathf.Max(safeArea.yMin, safeArea.yMax),
                0f,
                screenSize.y);

            return Rect.MinMaxRect(
                left / screenSize.x,
                bottom / screenSize.y,
                right / screenSize.x,
                top / screenSize.y);
        }

        private static void ValidateFinite(
            float value,
            string parameterName)
        {
            if (float.IsNaN(value) || float.IsInfinity(value))
            {
                throw new ArgumentOutOfRangeException(
                    parameterName,
                    "Safe-area values must be finite.");
            }
        }

        private static void ValidateFinitePositive(
            float value,
            string parameterName)
        {
            ValidateFinite(value, parameterName);
            if (value <= 0f)
            {
                throw new ArgumentOutOfRangeException(
                    parameterName,
                    "Screen dimensions must be positive.");
            }
        }
    }
}
