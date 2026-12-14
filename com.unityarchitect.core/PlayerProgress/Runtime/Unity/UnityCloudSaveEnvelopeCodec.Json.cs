using System;
using System.IO;
using System.Security.Cryptography;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityArchitect.Systems.PlayerProgress;

namespace UnityArchitect.Platforms.Unity.PlayerProgress
{
    internal sealed partial class UnityCloudSaveEnvelopeCodec
    {
        private static JObject Object(JToken token)
        {
            Require(token is JObject);
            return (JObject)token;
        }

        private static JArray Array(JObject value, string name)
        {
            Require(value[name] is JArray);
            return (JArray)value[name];
        }

        private static string Text(JObject value, string name)
        {
            Require(value[name]?.Type == JTokenType.String);
            string text = (string)value[name];
            StrictUtf8.GetByteCount(text);
            return text;
        }

        private static int Integer(JObject value, string name)
        {
            Require(value[name]?.Type == JTokenType.Integer);
            long number = (long)value[name];
            Require(number >= int.MinValue && number <= int.MaxValue);
            return (int)number;
        }

        private static void Fields(JObject value, params string[] names)
        {
            Require(value.Count == names.Length);
            foreach (string name in names)
            {
                Require(value.Property(name, StringComparison.Ordinal) != null);
            }
        }

        private static Result Capture(Func<Envelope> action)
        {
            try
            {
                return new Result(Status.Succeeded, action());
            }
            catch (Rejection exception)
            {
                return new Result(exception.State, null);
            }
            catch (Exception exception) when (exception is JsonException || exception is ArgumentException ||
                exception is FormatException || exception is OverflowException)
            {
                return new Result(Status.InvalidData, null);
            }
        }

        private static void Require(bool condition)
        {
            if (!condition)
            {
                throw new Rejection(Status.InvalidData);
            }
        }

        private static void RequireLimit(bool condition)
        {
            if (!condition)
            {
                throw new Rejection(Status.LimitExceeded);
            }
        }

        private static void RequireId(string value)
        {
            Require(value != null && value.Length == 32 && value == value.ToLowerInvariant() &&
                Guid.TryParseExact(value, "N", out Guid id) && id != Guid.Empty);
        }

        private static void RequirePlayer(PlayerProgressProfile profile)
        {
            if (profile == null || profile.Kind != PlayerProgressProfileKind.Player)
            {
                throw new Rejection(Status.IdentityMismatch);
            }
        }
    }
}
