using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.TestTools;

namespace UnityArchitect.Platforms.Unity.Events.PlayModeTests
{
    [TestFixture]
    public sealed class ScriptableListenerPlayModeTests
    {
        [UnityTest]
        public IEnumerator EventListenerOwnsSubscriptionWhileEnabled()
        {
            VoidEventChannel channel =
                ScriptableObject.CreateInstance<VoidEventChannel>();
            var owner = new GameObject("Event Listener Owner");
            owner.SetActive(false);
            VoidEventChannelListener listener =
                owner.AddComponent<VoidEventChannelListener>();
            SetField(listener, "channel", channel);
            UnityEvent response = GetField<UnityEvent>(
                listener,
                "response");
            int calls = 0;
            response.AddListener(() => calls++);

            try
            {
                owner.SetActive(true);
                yield return null;

                Assert.That(channel.SubscriberCount, Is.EqualTo(1));
                ScriptableSubscriberInfo[] subscribers =
                    channel.GetSubscriberSnapshot();
                Assert.That(subscribers, Has.Length.EqualTo(1));
                Assert.That(subscribers[0].Owner, Is.SameAs(listener));

                channel.Raise();
                Assert.That(calls, Is.EqualTo(1));

                owner.SetActive(false);
                yield return null;

                Assert.That(channel.SubscriberCount, Is.Zero);
            }
            finally
            {
                Object.Destroy(owner);
                Object.Destroy(channel);
            }
        }

        [UnityTest]
        public IEnumerator VariableListenerReceivesCurrentAndChangedValues()
        {
            IntVariable variable =
                ScriptableObject.CreateInstance<IntVariable>();
            SetInitialValue(variable, 5);
            var owner = new GameObject("Variable Listener Owner");
            owner.SetActive(false);
            IntVariableListener listener =
                owner.AddComponent<IntVariableListener>();
            SetField(listener, "variable", variable);
            UnityEvent<int> response = GetField<UnityEvent<int>>(
                listener,
                "response");
            int calls = 0;
            int observed = 0;
            response.AddListener(
                value =>
                {
                    calls++;
                    observed = value;
                });

            try
            {
                owner.SetActive(true);
                yield return null;

                Assert.That(variable.SubscriberCount, Is.EqualTo(1));
                Assert.That(calls, Is.EqualTo(1));
                Assert.That(observed, Is.EqualTo(5));

                variable.Value = 9;

                Assert.That(calls, Is.EqualTo(2));
                Assert.That(observed, Is.EqualTo(9));

                owner.SetActive(false);
                yield return null;

                Assert.That(variable.SubscriberCount, Is.Zero);
            }
            finally
            {
                Object.Destroy(owner);
                Object.Destroy(variable);
            }
        }

        private static void SetInitialValue(
            IntVariable variable,
            int value)
        {
            FieldInfo field = typeof(ScriptableVariable<int>).GetField(
                "initialValue",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null);
            field.SetValue(variable, value);
        }

        private static void SetField(
            object target,
            string fieldName,
            object value)
        {
            FieldInfo field = target.GetType().GetField(
                fieldName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null);
            field.SetValue(target, value);
        }

        private static T GetField<T>(
            object target,
            string fieldName)
        {
            FieldInfo field = target.GetType().GetField(
                fieldName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null);
            return (T)field.GetValue(target);
        }
    }
}
