using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Events.Tests
{
    [TestFixture]
    public sealed class ScriptableVariableTests
    {
        [Test]
        public void SetValue_WhenNotificationFails_CommitsValueAndAttemptsRemainingSubscribers()
        {
            IntVariable variable = CreateIntVariable(3);
            int observed = 0;

            try
            {
                variable.SubscribeChanged(value =>
                    throw new System.InvalidOperationException("controlled notification"));
                variable.SubscribeChanged(value => observed = value);
                System.AggregateException failure = Assert.Throws<System.AggregateException>(
                    () => variable.SetValue(8));
                Assert.That(failure.InnerExceptions.Count, Is.EqualTo(1));
                Assert.That(variable.Value, Is.EqualTo(8));
                Assert.That(observed, Is.EqualTo(8));
                Assert.That(variable.SetValue(8), Is.False);
            }
            finally
            {
                Object.DestroyImmediate(variable);
            }
        }

        [Test]
        public void SetValue_WhenSubscriberChangesValue_LaterSubscriberEndsWithNewestValue()
        {
            IntVariable variable = CreateIntVariable(0);
            var observed = new System.Collections.Generic.List<int>();

            try
            {
                variable.SubscribeChanged(value =>
                {
                    if (value == 1)
                    {
                        variable.SetValue(2);
                    }
                });
                variable.SubscribeChanged(value => observed.Add(value));

                variable.SetValue(1);

                Assert.That(observed, Is.EqualTo(new[] { 2 }));
                Assert.That(variable.Value, Is.EqualTo(2));
            }
            finally
            {
                Object.DestroyImmediate(variable);
            }
        }

        [Test]
        public void ChangedRaisesOnlyWhenRuntimeValueChanges()
        {
            IntVariable variable = CreateIntVariable(3);
            int calls = 0;
            int observed = 0;

            try
            {
                variable.SubscribeChanged(
                    value =>
                    {
                        calls++;
                        observed = value;
                    });

                Assert.That(variable.SetValue(3), Is.False);
                Assert.That(variable.SetValue(8), Is.True);
                Assert.That(variable.SetValue(8), Is.False);

                Assert.That(calls, Is.EqualTo(1));
                Assert.That(observed, Is.EqualTo(8));
            }
            finally
            {
                Object.DestroyImmediate(variable);
            }
        }

        [Test]
        public void UntypedAccessSupportsGenericRuntimeBinding()
        {
            IntVariable variable = CreateIntVariable(3);
            object observed = null;

            try
            {
                using IScriptableSubscription subscription =
                    variable.SubscribeChangedUntyped(value => observed = value);

                Assert.That(variable.ValueType, Is.EqualTo(typeof(int)));
                Assert.That(variable.RuntimeValue, Is.EqualTo(3));

                variable.Value = 9;

                Assert.That(observed, Is.EqualTo(9));
                Assert.That(subscription.IsActive, Is.True);
            }
            finally
            {
                Object.DestroyImmediate(variable);
            }
        }

        [Test]
        public void NewRuntimeSessionRestoresSerializedInitialValue()
        {
            IntVariable variable = CreateIntVariable(5);

            try
            {
                variable.Value = 12;
                Assert.That(variable.Value, Is.EqualTo(12));

                ScriptableRuntimeSession.BeginNewSessionForTests();

                Assert.That(variable.Value, Is.EqualTo(5));
                Assert.That(variable.SubscriberCount, Is.Zero);
            }
            finally
            {
                Object.DestroyImmediate(variable);
            }
        }

        [Test]
        public void ConstantReferenceOwnsItsLocalRuntimeValue()
        {
            var reference = new IntReference(7);

            Assert.That(reference.Mode, Is.EqualTo(ScriptableReferenceMode.Constant));
            Assert.That(reference.Value, Is.EqualTo(7));

            reference.Value = 9;

            Assert.That(reference.Value, Is.EqualTo(9));
        }

        [Test]
        public void VariableReferenceReadsAndWritesSharedVariable()
        {
            IntVariable variable = CreateIntVariable(2);

            try
            {
                var reference = new IntReference(variable);

                Assert.That(reference.Mode, Is.EqualTo(ScriptableReferenceMode.Variable));
                Assert.That(reference.Value, Is.EqualTo(2));

                reference.Value = 6;

                Assert.That(variable.Value, Is.EqualTo(6));
                Assert.That(reference.Value, Is.EqualTo(6));
            }
            finally
            {
                Object.DestroyImmediate(variable);
            }
        }

        [Test]
        public void ResetPublishesInitialValueOnlyWhenNeeded()
        {
            IntVariable variable = CreateIntVariable(4);
            int calls = 0;

            try
            {
                variable.SubscribeChanged(_ => calls++);

                variable.ResetRuntimeValue();
                Assert.That(calls, Is.Zero);

                variable.Value = 10;
                variable.ResetRuntimeValue();

                Assert.That(variable.Value, Is.EqualTo(4));
                Assert.That(calls, Is.EqualTo(2));
            }
            finally
            {
                Object.DestroyImmediate(variable);
            }
        }

        [Test]
        public void ReferenceSerializationExposesDrawerFields()
        {
            var host = ScriptableObject.CreateInstance<
                ReferenceSerializationHost>();

            try
            {
                var serialized = new SerializedObject(host);
                SerializedProperty reference =
                    serialized.FindProperty("reference");

                Assert.That(reference, Is.Not.Null);
                Assert.That(reference.FindPropertyRelative("mode"), Is.Not.Null);
                Assert.That(reference.FindPropertyRelative("constantValue"), Is.Not.Null);
                Assert.That(reference.FindPropertyRelative("variable"), Is.Not.Null);
            }
            finally
            {
                Object.DestroyImmediate(host);
            }
        }

        private static IntVariable CreateIntVariable(int initialValue)
        {
            IntVariable variable =
                ScriptableObject.CreateInstance<IntVariable>();
            var serialized = new SerializedObject(variable);
            SerializedProperty initial =
                serialized.FindProperty("initialValue");
            Assert.That(initial, Is.Not.Null);
            initial.intValue = initialValue;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            ScriptableRuntimeSession.BeginNewSessionForTests();
            return variable;
        }

        private sealed class ReferenceSerializationHost :
            ScriptableObject
        {
            [SerializeField]
            private IntReference reference = new IntReference(3);
        }
    }
}
