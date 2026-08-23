using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Bootstrap.Tests
{
    [TestFixture]
    public sealed class UnityApplicationBootstrapEditorTests
    {
        private GameObject _rootObject;
        private UnityEditor.Editor _bootstrapEditor;

        [TearDown]
        public void TearDown()
        {
            if (_bootstrapEditor != null)
            {
                UnityEngine.Object.DestroyImmediate(
                    _bootstrapEditor);
                _bootstrapEditor = null;
            }

            if (_rootObject != null)
            {
                UnityEngine.Object.DestroyImmediate(
                    _rootObject);
                _rootObject = null;
            }
        }

        [Test]
        public void CustomInspector_WhenCreated_TargetsBootstrapAndOverridesInspector()
        {
            _rootObject =
                new GameObject(
                    nameof(UnityApplicationBootstrapEditorTests));
            UnityApplicationBootstrap bootstrap =
                _rootObject.AddComponent<UnityApplicationBootstrap>();

            _bootstrapEditor =
                UnityEditor.Editor.CreateEditor(bootstrap);

            Assert.That(
                _bootstrapEditor,
                Is.TypeOf<UnityArchitect.Platforms.Unity.Bootstrap.Editor
                    .UnityApplicationBootstrapEditor>());

            MethodInfo inspectorMethod =
                _bootstrapEditor.GetType().GetMethod(
                    nameof(UnityEditor.Editor.OnInspectorGUI),
                    BindingFlags.Instance | BindingFlags.Public);

            Assert.That(inspectorMethod, Is.Not.Null);
            Assert.That(
                inspectorMethod.DeclaringType,
                Is.EqualTo(_bootstrapEditor.GetType()));
        }

        [Test]
        public void ValidationPolicy_WhenEditorIsBusy_FailsClosed()
        {
            MethodInfo method =
                typeof(UnityArchitect.Platforms.Unity.Bootstrap.Editor
                        .UnityApplicationBootstrapEditor)
                    .GetMethod(
                        "IsCompositionValidationAllowed",
                        BindingFlags.Static | BindingFlags.NonPublic);

            Assert.That(method, Is.Not.Null);
            Assert.That(
                method.Invoke(
                    null,
                    new object[] { false, false, false }),
                Is.EqualTo(true));
            Assert.That(
                method.Invoke(
                    null,
                    new object[] { true, false, false }),
                Is.EqualTo(false));
            Assert.That(
                method.Invoke(
                    null,
                    new object[] { false, true, false }),
                Is.EqualTo(false));
            Assert.That(
                method.Invoke(
                    null,
                    new object[] { false, false, true }),
                Is.EqualTo(false));
        }
    }
}
