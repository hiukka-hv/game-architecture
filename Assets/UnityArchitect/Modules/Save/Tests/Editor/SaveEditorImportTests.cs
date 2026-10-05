using System;
using System.IO;
using System.Reflection;
using System.Runtime.ExceptionServices;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.Save.Editor;

namespace UnityArchitect.Platforms.Unity.Save.Tests
{
    public sealed class SaveEditorImportTests
    {
        private string _directory;
        private string _source;
        private string _destination;
        private string _backup;

        [SetUp]
        public void SetUp()
        {
            _directory = Path.Combine(Path.GetTempPath(), "save-import-test-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_directory);
            _source = Path.Combine(_directory, "source.save");
            _destination = Path.Combine(_directory, "profile.save");
            _backup = _destination + SaveConfig.EditorBackupExtension;
        }

        [TearDown]
        public void TearDown()
        {
            Directory.Delete(_directory, true);
        }

        [TestCase(false, false)]
        [TestCase(false, true)]
        [TestCase(true, false)]
        [TestCase(true, true)]
        public void Import_WhenSourceUnreadable_PreservesPreviousBytes(bool hasPrimary, bool sourceIsDirectory)
        {
            File.WriteAllText(_backup, "old-backup");
            if (hasPrimary)
            {
                File.WriteAllText(_destination, "committed");
            }

            if (sourceIsDirectory)
            {
                Directory.CreateDirectory(_source);
            }

            Assert.Catch(() => Invoke("CopyAtomic", _source, _destination));
            Assert.That(File.ReadAllText(_backup), Is.EqualTo("old-backup"));
            Assert.That(File.Exists(_destination), Is.EqualTo(hasPrimary));
            if (hasPrimary)
            {
                Assert.That(File.ReadAllText(_destination), Is.EqualTo("committed"));
            }

            Assert.That(File.Exists(_destination + SaveConfig.EditorTemporaryExtension), Is.False);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void Import_WhenRetriedAfterSourceFailure_CommitsNewBytes(bool hasPrimary)
        {
            File.WriteAllText(_backup, "old-backup");
            if (hasPrimary)
            {
                File.WriteAllText(_destination, "committed");
            }

            Assert.Catch(() => Invoke("CopyAtomic", _source, _destination));
            byte[] expected = { 0, 1, 2, 127, 128, 255 };
            File.WriteAllBytes(_source, expected);
            Invoke("CopyAtomic", _source, _destination);
            CollectionAssert.AreEqual(expected, File.ReadAllBytes(_destination));
            Assert.That(File.Exists(_backup), Is.False);
            Assert.That(File.Exists(_destination + SaveConfig.EditorTemporaryExtension), Is.False);
            Invoke("CopyAtomic", _source, _destination);
            CollectionAssert.AreEqual(expected, File.ReadAllBytes(_destination));
        }

        [Test]
        public void Import_WhenDestinationBlocked_PreservesSoleBackupAndAllowsRetry()
        {
            File.WriteAllText(_backup, "only-old-progress");
            File.WriteAllText(_source, "replacement");
            Directory.CreateDirectory(_destination);
            Assert.Catch(() => Invoke("CopyAtomic", _source, _destination));
            Assert.That(File.ReadAllText(_backup), Is.EqualTo("only-old-progress"));
            Assert.That(File.Exists(_destination + SaveConfig.EditorTemporaryExtension), Is.False);
            Directory.Delete(_destination);
            Invoke("CopyAtomic", _source, _destination);
            Assert.That(File.ReadAllText(_destination), Is.EqualTo("replacement"));
            Assert.That(File.Exists(_backup), Is.False);
        }

        [Test]
        public void Import_WhenBackupPathBlocked_PreservesCommittedPrimary()
        {
            File.WriteAllText(_destination, "committed");
            File.WriteAllText(_source, "replacement");
            Directory.CreateDirectory(_backup);
            Assert.Catch(() => Invoke("CopyAtomic", _source, _destination));
            Assert.That(File.ReadAllText(_destination), Is.EqualTo("committed"));
            Directory.Delete(_backup);
            Invoke("CopyAtomic", _source, _destination);
            Assert.That(File.ReadAllText(_destination), Is.EqualTo("replacement"));
        }

        [Test]
        public void Import_WhenSourceIsDestination_PreservesContentAndCleansArtifacts()
        {
            File.WriteAllText(_destination, "same-file");
            File.WriteAllText(_backup, "stale-backup");
            Invoke("CopyAtomic", _destination, _destination);
            Assert.That(File.ReadAllText(_destination), Is.EqualTo("same-file"));
            Assert.That(File.Exists(_backup), Is.False);
        }

        [TestCase("", true)]
        [TestCase(".backup", true)]
        [TestCase(".editor.backup", true)]
        [TestCase(".bak", true)]
        [TestCase(".tmp", false)]
        [TestCase(".editor.tmp", false)]
        [TestCase(".backup.notes", false)]
        public void ReplacementCheck_WhenArtifactExists_IsReadOnlyAndRecognizesCommittedData(
            string suffix, bool requiresConfirmation)
        {
            string path = _destination + suffix;
            File.WriteAllText(path, "keep-until-confirmed");
            Assert.That(Invoke("HasExistingSave", _destination), Is.EqualTo(requiresConfirmation));
            Assert.That(File.ReadAllText(path), Is.EqualTo("keep-until-confirmed"));
            Assert.That(Directory.GetFiles(_directory), Has.Length.EqualTo(1));
        }

        [Test]
        public void ImportPreparation_WhenConfigValid_DoesNotCreateDirectoryOrFiles()
        {
            SaveConfig config = ScriptableObject.CreateInstance<SaveConfig>();
            try
            {
                SerializedObject serialized = new SerializedObject(config);
                serialized.FindProperty("directoryName").stringValue =
                    "save-import-preparation-" + Guid.NewGuid().ToString("N");
                serialized.ApplyModifiedPropertiesWithoutUndo();
                string destination = (string)Invoke("GetImportDestination", config, "profile");
                Assert.That(Invoke("HasExistingSave", destination), Is.False);
                Assert.That(Directory.Exists(config.ResolveDirectoryPath()), Is.False);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(config);
            }
        }

        [TestCase("../invalid", "profile")]
        [TestCase("valid", "../profile")]
        public void ImportPreparation_WhenConfigOrKeyInvalid_RejectsBeforeMutation(string directory, string key)
        {
            SaveConfig config = ScriptableObject.CreateInstance<SaveConfig>();
            try
            {
                SerializedObject serialized = new SerializedObject(config);
                serialized.FindProperty("directoryName").stringValue = directory;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                Assert.Catch(() => Invoke("GetImportDestination", config, key));
                Assert.That(Directory.GetFiles(_directory), Is.Empty);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(config);
            }
        }

        private static object Invoke(string name, params object[] arguments)
        {
            MethodInfo method = typeof(SaveManagerWindow).GetMethod(
                name, BindingFlags.Static | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);
            try
            {
                return method.Invoke(null, arguments);
            }
            catch (TargetInvocationException exception) when (exception.InnerException != null)
            {
                ExceptionDispatchInfo.Capture(exception.InnerException).Throw();
                throw;
            }
        }
    }
}
