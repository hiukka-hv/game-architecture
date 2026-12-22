using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;

namespace UnityArchitect.Platforms.Unity.Automation.Editor
{
    internal static class UnityAutomationCommandRegistry
    {
        public static IReadOnlyList<string> Names() =>
            Discover().Keys.OrderBy(name => name, StringComparer.Ordinal).ToArray();

        public static bool TryFind(string name, out IUnityAutomationCommand command, out string reason)
        {
            IReadOnlyDictionary<string, Type> commands;
            try
            {
                commands = Discover();
            }
            catch (InvalidOperationException exception)
            {
                command = null;
                reason = exception.Message;
                return false;
            }

            if (!commands.TryGetValue(name ?? string.Empty, out Type type))
            {
                command = null;
                reason = $"Unknown command '{name}'. Known commands: " +
                         string.Join(", ", commands.Keys.OrderBy(key => key, StringComparer.Ordinal)) + ".";
                return false;
            }

            command = (IUnityAutomationCommand)Activator.CreateInstance(type);
            reason = null;
            return true;
        }

        internal static IReadOnlyDictionary<string, Type> Collect(IEnumerable<Type> types)
        {
            var commands = new Dictionary<string, Type>(StringComparer.Ordinal);
            foreach (Type type in types)
            {
                if (type.IsAbstract || type.IsInterface || type.IsGenericTypeDefinition)
                {
                    continue;
                }

                if (type.GetConstructor(Type.EmptyTypes) == null)
                {
                    throw new InvalidOperationException(
                        $"Command '{type.FullName}' needs a public parameterless constructor.");
                }

                string name = ((IUnityAutomationCommand)Activator.CreateInstance(type)).Name;
                if (!UnityAutomationProtocol.IsCommandName(name))
                {
                    throw new InvalidOperationException(
                        $"Command '{type.FullName}' has the invalid name '{name}'; use lowercase dotted words.");
                }

                if (commands.TryGetValue(name, out Type other))
                {
                    throw new InvalidOperationException(
                        $"Commands '{other.FullName}' and '{type.FullName}' share the name '{name}'.");
                }

                commands.Add(name, type);
            }

            return commands;
        }

        private static IReadOnlyDictionary<string, Type> Discover() =>
            Collect(TypeCache.GetTypesDerivedFrom<IUnityAutomationCommand>().Where(type => !type.IsNested));
    }
}
