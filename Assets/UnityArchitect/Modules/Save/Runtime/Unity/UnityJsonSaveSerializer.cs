using System;
using System.Text;
using UnityEngine;
using UnityArchitect.Systems.Save;

namespace UnityArchitect.Platforms.Unity.Save
{
    internal sealed class UnityJsonSaveSerializer :
        ISaveSerializer
    {
        public byte[] Serialize<TValue>(
            TValue value)
        {
            if (ReferenceEquals(value, null))
            {
                throw new ArgumentNullException(nameof(value));
            }

            string json;

            try
            {
                json = JsonUtility.ToJson(
                    value,
                    false);
            }
            catch (Exception exception)
            {
                throw new InvalidOperationException(
                    $"Failed to serialize value of type " +
                    $"'{typeof(TValue).FullName}'.",
                    exception);
            }

            if (string.IsNullOrEmpty(json))
            {
                throw new InvalidOperationException(
                    $"Serializer produced empty JSON for type " +
                    $"'{typeof(TValue).FullName}'.");
            }

            return Encoding.UTF8.GetBytes(json);
        }

        public TValue Deserialize<TValue>(
            byte[] data)
        {
            if (data == null)
            {
                throw new ArgumentNullException(nameof(data));
            }

            if (data.Length == 0)
            {
                throw new ArgumentException(
                    "Save data cannot be empty.",
                    nameof(data));
            }

            string json =
                Encoding.UTF8.GetString(data);

            try
            {
                TValue value =
                    JsonUtility.FromJson<TValue>(json);

                if (ReferenceEquals(value, null))
                {
                    throw new InvalidOperationException(
                        $"Deserializer returned null for type " +
                        $"'{typeof(TValue).FullName}'.");
                }

                return value;
            }
            catch (Exception exception)
            {
                throw new InvalidOperationException(
                    $"Failed to deserialize save data as " +
                    $"'{typeof(TValue).FullName}'.",
                    exception);
            }
        }
    }
}