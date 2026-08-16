using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;

namespace UnityArchitect.Platforms.Unity.Events.Editor.Tests
{
    [TestFixture]
    public sealed class ScriptableAssetCreationUtilityTests
    {
        [Test]
        public void ConcreteRuntimeTypesCanBeCreatedDirectly()
        {
            Type[] types =
                ScriptableAssetCreationUtility.GetCreatableTypes(
                    typeof(IntVariable));

            CollectionAssert.AreEqual(
                new[] { typeof(IntVariable) },
                types);
        }

        [Test]
        public void BaseTypeDiscoveryIncludesRuntimeTypesOnly()
        {
            Type[] variableTypes =
                ScriptableAssetCreationUtility.GetCreatableTypes(
                    typeof(ScriptableVariableBase));
            Type[] eventTypes =
                ScriptableAssetCreationUtility.GetCreatableTypes(
                    typeof(ScriptableEventChannelBase));

            CollectionAssert.Contains(
                variableTypes,
                typeof(IntVariable));
            CollectionAssert.Contains(
                eventTypes,
                typeof(VoidEventChannel));
            CollectionAssert.DoesNotContain(
                variableTypes,
                typeof(CustomVariableForCreationTests));
            CollectionAssert.DoesNotContain(
                eventTypes,
                typeof(CustomEventForCreationTests));
        }

        [Test]
        public void FieldTypeResolutionSupportsDirectListsAndArrays()
        {
            Type host = typeof(CreationFieldHost);

            Assert.That(
                Resolve(host, "direct"),
                Is.EqualTo(typeof(IntVariable)));
            Assert.That(
                Resolve(host, "list"),
                Is.EqualTo(typeof(FloatVariable)));
            Assert.That(
                Resolve(host, "array"),
                Is.EqualTo(typeof(StringEventChannel)));
        }

        [Test]
        public void ReferenceResolvesItsConcreteVariableType()
        {
            Type type =
                ScriptableAssetCreationUtility.
                    ResolveReferenceVariableType(typeof(IntReference));

            Assert.That(type, Is.EqualTo(typeof(IntVariable)));
        }

        [Test]
        public void ContentFolderPolicyRejectsPackageAndCoreSource()
        {
            Assert.That(
                ScriptableAssetCreationUtility.IsUserContentPath(
                    "Assets/Game/Features/Player"),
                Is.True);
            Assert.That(
                ScriptableAssetCreationUtility.IsUserContentPath(
                    "Assets/UnityArchitect/Modules/Events"),
                Is.False);
            Assert.That(
                ScriptableAssetCreationUtility.IsUserContentPath(
                    "Packages/com.unityarchitect.events"),
                Is.False);
        }

        [Test]
        public void SuggestedNameUsesFieldThenFallsBackToType()
        {
            Assert.That(
                ScriptableAssetCreationUtility.GetSuggestedAssetName(
                    "Player Health",
                    typeof(IntVariable)),
                Is.EqualTo("Player Health"));
            Assert.That(
                ScriptableAssetCreationUtility.GetSuggestedAssetName(
                    "Element 0",
                    typeof(IntVariable)),
                Is.EqualTo("Int Variable"));
        }

        private static Type Resolve(Type host, string fieldName)
        {
            FieldInfo field = host.GetField(
                fieldName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            return ScriptableAssetCreationUtility.ResolveFieldAssetType(
                field);
        }

        private sealed class CreationFieldHost
        {
#pragma warning disable 0169
            private IntVariable direct;
            private List<FloatVariable> list;
            private StringEventChannel[] array;
#pragma warning restore 0169
        }
    }

    public sealed class CustomVariableForCreationTests :
        ScriptableVariable<int>
    {
    }

    public sealed class CustomEventForCreationTests :
        ScriptableEventChannel<int>
    {
    }
}
