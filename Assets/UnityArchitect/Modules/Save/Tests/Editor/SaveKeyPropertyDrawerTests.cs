using System;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.Save.Editor;
using UnityArchitect.Systems.Save;

namespace UnityArchitect.Platforms.Unity.Save.Tests
{
    [TestFixture]
    public sealed class SaveKeyPropertyDrawerTests
    {
        private SaveKeyHolder _holder;

        [SetUp]
        public void SetUp()
        {
            _holder = ScriptableObject.CreateInstance<SaveKeyHolder>();
        }

        [TearDown]
        public void TearDown()
        {
            if (_holder != null)
            {
                UnityEngine.Object.DestroyImmediate(_holder);
            }
        }

        [TestCase("profile_main")]
        [TestCase("slot-01")]
        [TestCase("hồ_sơ")]
        public void ValidationProjection_WhenKeyIsValid_MatchesRuntime(
            string key)
        {
            Assert.DoesNotThrow(() => SaveKeyValidator.Validate(key));
            Assert.That(GetValidationError(key), Is.Empty);
        }

        [TestCase("")]
        [TestCase(" leading")]
        [TestCase("trailing ")]
        [TestCase("bad/key")]
        public void ValidationProjection_WhenKeyIsInvalid_ExplainsFailure(
            string key)
        {
            Assert.Throws<ArgumentException>(
                () => SaveKeyValidator.Validate(key));
            Assert.That(GetValidationError(key), Is.Not.Empty);
        }

        [Test]
        public void HeightProjection_DoesNotMutateSerializedKey()
        {
            _holder.Key = "profile_main";
            var serialized = new SerializedObject(_holder);
            SerializedProperty key = serialized.FindProperty("Key");

            for (int index = 0; index < 20; index++)
            {
                Assert.That(
                    GetHeightForWidth(
                        480f,
                        false,
                        false),
                    Is.GreaterThan(0f));
            }

            Assert.That(key.stringValue, Is.EqualTo("profile_main"));
            Assert.That(_holder.Key, Is.EqualTo("profile_main"));
        }

        [Test]
        public void RenameGeometry_AtSupportedWidths_RemainsBounded()
        {
            float[] widths = { 240f, 280f, 320f, 480f, 680f, 780f };
            for (int index = 0; index < widths.Length; index++)
            {
                float height = GetHeightForWidth(
                    widths[index],
                    true,
                    true);
                Assert.That(float.IsNaN(height), Is.False);
                Assert.That(float.IsInfinity(height), Is.False);
                Assert.That(height, Is.GreaterThan(0f));
            }

            Assert.That(
                GetHeightForWidth(240f, true, true),
                Is.GreaterThanOrEqualTo(
                    GetHeightForWidth(780f, true, true)));
        }

        [Test]
        public void RenameActions_ReserveEqualSpaceForLongestLabel()
        {
            MethodInfo getWidth = typeof(SaveKeyPropertyDrawer).GetMethod(
                "GetActionWidth",
                BindingFlags.Static | BindingFlags.NonPublic);
            MethodInfo split = typeof(SaveKeyPropertyDrawer).GetMethod(
                "SplitActions",
                BindingFlags.Static | BindingFlags.NonPublic);
            Assert.That(getWidth, Is.Not.Null);
            Assert.That(split, Is.Not.Null);

            float width = (float)getWidth.Invoke(
                null,
                new object[] { true, new GUIContent("Save") });
            var action = new Rect(0f, 0f, width, 20f);
            object[] arguments = { action, null, null };
            split.Invoke(null, arguments);
            var save = (Rect)arguments[1];
            var cancel = (Rect)arguments[2];

            Assert.That(cancel.width, Is.EqualTo(save.width).Within(0.001f));
            Assert.That(save.xMin, Is.GreaterThanOrEqualTo(action.xMin));
            Assert.That(cancel.xMin, Is.GreaterThanOrEqualTo(save.xMax));
            Assert.That(cancel.xMax, Is.LessThanOrEqualTo(action.xMax + 0.001f));
        }

        [Test]
        public void RenameControlName_IsStableAndScopedToTargetAndProperty()
        {
            MethodInfo method = typeof(SaveKeyPropertyDrawer).GetMethod(
                "GetRenameControlName",
                BindingFlags.Static | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);

            string first = (string)method.Invoke(
                null,
                new object[] { _holder.GetInstanceID(), "Key" });
            string repeated = (string)method.Invoke(
                null,
                new object[] { _holder.GetInstanceID(), "Key" });
            string otherProperty = (string)method.Invoke(
                null,
                new object[] { _holder.GetInstanceID(), "Nested.Key" });

            SaveKeyHolder second =
                ScriptableObject.CreateInstance<SaveKeyHolder>();
            try
            {
                string otherTarget = (string)method.Invoke(
                    null,
                    new object[] { second.GetInstanceID(), "Key" });

                Assert.That(first, Is.Not.Empty);
                Assert.That(repeated, Is.EqualTo(first));
                Assert.That(otherProperty, Is.Not.EqualTo(first));
                Assert.That(otherTarget, Is.Not.EqualTo(first));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(second);
            }
        }

        [Test]
        public void RenameContext_AfterSelectionBecomesMultiple_IsRejected()
        {
            SaveKeyHolder second =
                ScriptableObject.CreateInstance<SaveKeyHolder>();
            try
            {
                _holder.Key = "profile_main";
                second.Key = "profile_main";
                var serialized = new SerializedObject(
                    new UnityEngine.Object[] { _holder, second });
                SerializedProperty key = serialized.FindProperty("Key");
                MethodInfo method = typeof(SaveKeyPropertyDrawer).GetMethod(
                    "IsRenameContextValid",
                    BindingFlags.Static | BindingFlags.NonPublic);

                Assert.That(method, Is.Not.Null);
                Assert.That(
                    method.Invoke(null, new object[] { key }),
                    Is.EqualTo(false));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(second);
            }
        }

        private static string GetValidationError(string key)
        {
            MethodInfo method = typeof(SaveKeyPropertyDrawer).GetMethod(
                "GetValidationError",
                BindingFlags.Static | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);
            return (string)method.Invoke(null, new object[] { key });
        }

        private static float GetHeightForWidth(
            float width,
            bool isRenaming,
            bool hasValidation)
        {
            MethodInfo method = typeof(SaveKeyPropertyDrawer).GetMethod(
                "GetHeightForWidth",
                BindingFlags.Static | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);
            return (float)method.Invoke(
                null,
                new object[] { width, isRenaming, hasValidation, null });
        }

        private sealed class SaveKeyHolder : ScriptableObject
        {
            [SaveKey]
            public string Key;
        }
    }
}
