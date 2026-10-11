using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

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
            Assert.That(
                ResolveReference(typeof(CreationFieldHost), "referenceArray"),
                Is.EqualTo(typeof(IntVariable)));
            Assert.That(
                ResolveReference(typeof(CreationFieldHost), "referenceList"),
                Is.EqualTo(typeof(IntVariable)));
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

        [Test]
        public void CreatableTypeDiscovery_ReusesCachedSnapshot()
        {
            Type[] first =
                ScriptableAssetCreationUtility.GetCreatableTypes(
                    typeof(ScriptableVariableBase));
            int discoveryCount =
                ScriptableAssetCreationUtility.TypeDiscoveryCount;

            for (int index = 0; index < 20; index++)
            {
                Assert.That(
                    ScriptableAssetCreationUtility.GetCreatableTypes(
                        typeof(ScriptableVariableBase)),
                    Is.SameAs(first));
            }

            Assert.That(
                ScriptableAssetCreationUtility.TypeDiscoveryCount,
                Is.EqualTo(discoveryCount));
            Assert.That(
                ScriptableAssetCreationUtility.TryHasCreatableType(
                    typeof(ScriptableVariableBase),
                    out bool hasCreatableType),
                Is.True);
            Assert.That(hasCreatableType, Is.True);
        }

        [Test]
        public void Assignment_WhenCurrent_AssignsWithUndoAndRejectsIncompatibleType()
        {
            CreationOwner owner = ScriptableObject.CreateInstance<CreationOwner>();
            IntVariable asset = ScriptableObject.CreateInstance<IntVariable>();
            try
            {
                ScriptableAssetCreationUtility.CreationTarget destination =
                    new ScriptableAssetCreationUtility.CreationTarget(owner, "variable", typeof(IntVariable));
                Assert.That(destination.CanAssign(typeof(FloatVariable)), Is.False);
                Assert.That(destination.TryAssign(asset), Is.True);
                Assert.That(owner.Variable, Is.SameAs(asset));
                Undo.FlushUndoRecordObjects();
                Undo.PerformUndo();
                Assert.That(owner.Variable, Is.Null);
            }
            finally
            {
                Undo.ClearUndo(owner);
                UnityEngine.Object.DestroyImmediate(owner);
                UnityEngine.Object.DestroyImmediate(asset);
            }
        }

        [TestCase("replace")]
        [TestCase("reorder")]
        [TestCase("destroy")]
        public void Assignment_WhenOwnerChanges_PreservesExistingDataAndNewAsset(string change)
        {
            CreationOwner owner = ScriptableObject.CreateInstance<CreationOwner>();
            IntVariable asset = ScriptableObject.CreateInstance<IntVariable>();
            IntVariable replacement = ScriptableObject.CreateInstance<IntVariable>();
            try
            {
                ScriptableAssetCreationUtility.CreationTarget destination =
                    new ScriptableAssetCreationUtility.CreationTarget(owner, "variable", typeof(IntVariable));
                if (change == "destroy")
                {
                    UnityEngine.Object.DestroyImmediate(owner);
                }
                else
                {
                    using (SerializedObject serialized = new SerializedObject(owner))
                    {
                        if (change == "replace")
                        {
                            serialized.FindProperty("variable").objectReferenceValue = replacement;
                        }
                        else
                        {
                            serialized.FindProperty("order").MoveArrayElement(0, 1);
                        }
                        serialized.ApplyModifiedPropertiesWithoutUndo();
                    }
                }
                Assert.That(destination.TryAssign(asset), Is.False);
                Assert.That(asset != null, Is.True);
                if (change == "replace")
                {
                    Assert.That(owner.Variable, Is.SameAs(replacement));
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(owner);
                UnityEngine.Object.DestroyImmediate(asset);
                UnityEngine.Object.DestroyImmediate(replacement);
            }
        }

        private sealed class CreationOwner : ScriptableObject
        {
            [SerializeField] private IntVariable variable = null;
            [SerializeField] private int[] order = { 1, 2 };

            public IntVariable Variable => variable;
            public int[] Order => order;
        }

        private static Type Resolve(Type host, string fieldName)
        {
            FieldInfo field = host.GetField(
                fieldName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            return ScriptableAssetCreationUtility.ResolveFieldAssetType(
                field);
        }

        private static Type ResolveReference(Type host, string fieldName)
        {
            FieldInfo field = host.GetField(
                fieldName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Type referenceType =
                ScriptableAssetCreationUtility.ResolveFieldAssetType(field);
            return ScriptableAssetCreationUtility.ResolveReferenceVariableType(
                referenceType);
        }

        private sealed class CreationFieldHost
        {
#pragma warning disable 0169
            private IntVariable direct;
            private List<FloatVariable> list;
            private StringEventChannel[] array;
            private IntReference[] referenceArray;
            private List<IntReference> referenceList;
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
