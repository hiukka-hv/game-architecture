using System;
using UnityEditor;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Optimization.Editor
{
    public static partial class OptimizationModels
    {
        internal sealed class OptimizationChangeProposal
        {
            public OptimizationChangeProposal(
                ImporterProperty property,
                ImporterSettingScope scope,
                OptimizationPropertyValue expectedValue,
                OptimizationPropertyValue desiredValue,
                string platformName = "")
            {
                Property = property;
                PlatformName = platformName ?? string.Empty;
                Scope = scope;
                ExpectedValue = expectedValue ??
                    throw new ArgumentNullException(nameof(expectedValue));
                DesiredValue = desiredValue ??
                    throw new ArgumentNullException(nameof(desiredValue));
            }

            public ImporterProperty Property { get; }
            public ImporterSettingScope Scope { get; }

            /// <summary>Importer platform name for NamedPlatformOverride; empty for other scopes.</summary>
            public string PlatformName { get; }
            public OptimizationPropertyValue ExpectedValue { get; }
            public OptimizationPropertyValue DesiredValue { get; }
        }
    }
}
