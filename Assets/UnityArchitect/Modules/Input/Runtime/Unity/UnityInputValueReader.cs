using System;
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

            ValueReader<TValue> reader =
                CachedReader<TValue>.Instance;

            if (reader != null)
            {
                return reader(action);
            }

            throw new NotSupportedException(
                $"Input value type '{typeof(TValue).FullName}' is not " +
                "supported.");
        }

        private static float ReadFloat(
            InputAction action)
        {
            return action.ReadValue<float>();
        }

        private static bool ReadBoolean(
            InputAction action)
        {
            return action.IsPressed();
        }

        private static NumericsVector2 ReadVector2(
            InputAction action)
        {
            UnityVector2 value =
                action.ReadValue<UnityVector2>();

            return new NumericsVector2(
                value.x,
                value.y);
        }

        private static NumericsVector3 ReadVector3(
            InputAction action)
        {
            UnityVector3 value =
                action.ReadValue<UnityVector3>();

            return new NumericsVector3(
                value.x,
                value.y,
                value.z);
        }

        private static ValueReader<TValue> CreateReader<TValue>()
        {
            Type valueType = typeof(TValue);

            if (valueType == typeof(float))
            {
                return (ValueReader<TValue>)(object)
                    (ValueReader<float>)ReadFloat;
            }

            if (valueType == typeof(bool))
            {
                return (ValueReader<TValue>)(object)
                    (ValueReader<bool>)ReadBoolean;
            }

            if (valueType == typeof(NumericsVector2))
            {
                return (ValueReader<TValue>)(object)
                    (ValueReader<NumericsVector2>)ReadVector2;
            }

            if (valueType == typeof(NumericsVector3))
            {
                return (ValueReader<TValue>)(object)
                    (ValueReader<NumericsVector3>)ReadVector3;
            }

            return null;
        }

        private delegate TValue ValueReader<out TValue>(
            InputAction action);

        private static class CachedReader<TValue>
        {
            public static readonly ValueReader<TValue> Instance =
                CreateReader<TValue>();
        }
    }
}
