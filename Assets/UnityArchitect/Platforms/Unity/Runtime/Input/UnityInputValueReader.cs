using System;
using System.Numerics;
using UnityEngine.InputSystem;
using UnityVector2 = UnityEngine.Vector2;
using UnityVector3 = UnityEngine.Vector3;
using NumericsVector2 = System.Numerics.Vector2;
using NumericsVector3 = System.Numerics.Vector3;

namespace UnityArchitect.Platforms.Unity.Input
{
    internal static class UnityInputValueReader
    {
        public static TValue ReadValue<TValue>(
            InputAction action)
        {
            if (action == null)
            {
                throw new ArgumentNullException(nameof(action));
            }

            Type valueType = typeof(TValue);

            if (valueType == typeof(float))
            {
                object value =
                    action.ReadValue<float>();

                return (TValue)value;
            }

            if (valueType == typeof(bool))
            {
                object value =
                    action.IsPressed();

                return (TValue)value;
            }

            if (valueType == typeof(NumericsVector2))
            {
                UnityVector2 unityValue =
                    action.ReadValue<UnityVector2>();

                object value =
                    new NumericsVector2(
                        unityValue.x,
                        unityValue.y);

                return (TValue)value;
            }

            if (valueType == typeof(NumericsVector3))
            {
                UnityVector3 unityValue =
                    action.ReadValue<UnityVector3>();

                object value =
                    new NumericsVector3(
                        unityValue.x,
                        unityValue.y,
                        unityValue.z);

                return (TValue)value;
            }

            throw new NotSupportedException(
                $"Input value type '{valueType.FullName}' is not supported.");
        }
    }
}