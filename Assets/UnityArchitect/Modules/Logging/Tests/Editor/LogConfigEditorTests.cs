using System;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Systems.Logging;

namespace UnityArchitect.Platforms.Unity.Logging.Tests
{
    [TestFixture]
    public sealed class LogConfigEditorTests
    {
        private LogConfig _config;
        private UnityEditor.Editor _editor;

        [SetUp]
        public void SetUp()
        {
            _config = ScriptableObject.CreateInstance<LogConfig>();
            LogConfigTests.SynchronizeLevels(_config);
            _editor = UnityEditor.Editor.CreateEditor(_config);
        }

        [TearDown]
        public void TearDown()
        {
            UnityEngine.Object.DestroyImmediate(_editor);
            UnityEngine.Object.DestroyImmediate(_config);
        }

        [Test]
        public void ApplyPreset_WhenErrorsOnly_RecordsUndoAndFiltersLevels()
        {
            SerializedObject serialized = _editor.serializedObject;
            serialized.Update();

            InvokeApplyPreset("ErrorsOnly", serialized);

            Assert.That(_config.IsEnabled(LogLevel.Debug), Is.False);
            Assert.That(_config.IsEnabled(LogLevel.Warning), Is.False);
            Assert.That(_config.IsEnabled(LogLevel.Error), Is.True);
            Assert.That(_config.IsEnabled(LogLevel.Critical), Is.True);

            Undo.PerformUndo();

            Assert.That(_config.IsEnabled(LogLevel.Debug), Is.True);
            Assert.That(_config.IsEnabled(LogLevel.Warning), Is.True);
        }

        [TestCase(false, false, false, true)]
        [TestCase(true, false, false, false)]
        [TestCase(false, true, false, false)]
        [TestCase(false, false, true, false)]
        public void Authoring_WhenEditorStateChanges_RequiresIdleState(
            bool playing, bool compiling, bool updating, bool expected)
        {
            MethodInfo method = _editor.GetType().GetMethod("CanAuthor",
                BindingFlags.Static | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);
            Assert.That(method.Invoke(null, new object[] { playing, compiling, updating }), Is.EqualTo(expected));
        }

        private void InvokeApplyPreset(
            string presetName,
            SerializedObject serialized)
        {
            Type editorType = _editor.GetType();
            Type presetType =
                editorType.GetNestedType(
                    "LogPreset",
                    BindingFlags.NonPublic);
            MethodInfo applyPreset =
                editorType.GetMethod(
                    "ApplyPreset",
                    BindingFlags.Instance | BindingFlags.NonPublic);

            Assert.That(presetType, Is.Not.Null);
            Assert.That(applyPreset, Is.Not.Null);

            object preset = Enum.Parse(presetType, presetName);
            applyPreset.Invoke(
                _editor,
                new[]
                {
                    preset,
                    serialized.FindProperty("loggingEnabled"),
                    serialized.FindProperty("levels")
                });
        }
    }
}
