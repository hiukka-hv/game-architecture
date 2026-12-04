using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;
using UnityEngine;
using UnityArchitect.Platforms.Unity.Audio.Editor;

namespace UnityArchitect.Platforms.Unity.Audio.Tests
{
    public sealed class AudioAddressableEditorUtilityTests
    {
        private string _root;
        private AddressableAssetSettings _settings;
        private AddressableAssetGroup _source;
        private AddressableAssetGroup _destination;
        private AudioClip _clip;
        private DefaultAsset _folder;

        [SetUp]
        public void SetUp()
        {
            string name = "AudioEditorTests_" + Guid.NewGuid().ToString("N");
            AssetDatabase.CreateFolder("Assets", name);
            _root = "Assets/" + name;
            AssetDatabase.CreateFolder(_root, "Clips");
            _folder = AssetDatabase.LoadAssetAtPath<DefaultAsset>(_root + "/Clips");
            _settings = AddressableAssetSettings.Create(_root + "/Settings", "TestSettings", false, true);
            _source = _settings.CreateGroup("Source", true, false, false, null);
            _destination = _settings.CreateGroup("Destination", false, false, false, null);
            _clip = CreateClip("Click");
        }

        [TearDown]
        public void TearDown()
        {
            if (_settings != null)
            {
                foreach (AddressableAssetGroup group in _settings.groups)
                {
                    if (group != null)
                    {
                        Undo.ClearUndo(group);
                    }
                }

                Undo.ClearUndo(_settings);
            }

            if (!string.IsNullOrEmpty(_root))
            {
                DeleteTestAssets();
            }

            AudioAddressableEditorUtility.InvalidateEntryCache();
        }

        // Addressables lists every imported group in the project's own settings, so deleting the folder alone
        // would leave a missing group behind in that tracked asset.
        private void DeleteTestAssets()
        {
            AddressableAssetSettings project = AddressableAssetSettingsDefaultObject.Settings;
            var registered = new List<AddressableAssetGroup>();
            if (project != null)
            {
                foreach (AddressableAssetGroup group in project.groups)
                {
                    if (group != null &&
                        AssetDatabase.GetAssetPath(group).StartsWith(_root + "/", StringComparison.Ordinal))
                    {
                        registered.Add(group);
                    }
                }
            }

            AssetDatabase.DeleteAsset(_root);
            if (registered.Count == 0)
            {
                return;
            }

            project.groups.RemoveAll(group => registered.Exists(added => ReferenceEquals(added, group)));
            EditorUtility.SetDirty(project);
            AssetDatabase.SaveAssetIfDirty(project);
        }

        [Test]
        public void Register_MoveAndRename_UndoRestoresSourceAndAddress()
        {
            AudioAddressableEditorUtility.Register(_settings, _clip, _source, "audio/old");
            AudioAddressableEditorUtility.Register(_settings, _clip, _destination, "audio/new");
            Assert.That(FindDirectEntry(_source), Is.Null);
            Assert.That(FindDirectEntry(_destination).address, Is.EqualTo("audio/new"));

            Undo.PerformUndo();
            Assert.That(FindDirectEntry(_destination), Is.Null);
            Assert.That(FindDirectEntry(_source).address, Is.EqualTo("audio/old"));
        }

        [Test]
        public void Register_UnchangedEntry_DoesNotCreateUndoGroup()
        {
            AudioAddressableEditorUtility.Register(_settings, _clip, _source, "audio/click");
            int group = Undo.GetCurrentGroup();
            AudioAddressableEditorUtility.Register(_settings, _clip, _source, "audio/click");
            Assert.That(Undo.GetCurrentGroup(), Is.EqualTo(group));
            Assert.That(_source.entries.Count, Is.EqualTo(1));
        }

        [Test]
        public void Register_RejectsUnsavedClip()
        {
            AudioClip transient = AudioClip.Create("Transient", 1, 1, 44100, false);
            try
            {
                Assert.Throws<InvalidOperationException>(() => AudioAddressableEditorUtility.Register(_settings, transient, _source, "audio/transient"));
                Assert.That(_source.entries.Count, Is.Zero);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(transient);
            }
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase(" ")]
        public void Register_RejectsBlankAddress(string address)
        {
            Assert.Throws<InvalidOperationException>(() => AudioAddressableEditorUtility.Register(_settings, _clip, _source, address));
            Assert.That(_source.entries.Count, Is.Zero);
        }

        [Test]
        public void Register_RejectsReadOnlyDestination()
        {
            AddressableAssetGroup readOnly = _settings.CreateGroup("ReadOnly", false, true, false, null);
            Assert.Throws<InvalidOperationException>(() => AudioAddressableEditorUtility.Register(_settings, _clip, readOnly, "audio/click"));
            Assert.That(readOnly.entries.Count, Is.Zero);
        }

        [Test]
        public void Register_ReadOnlyEntry_CannotBeMovedOrRenamed()
        {
            AddressableAssetEntry existing = _settings.CreateOrMoveEntry(ClipGuid, _source, true, false);
            existing.SetAddress("audio/old", false);
            Assert.Throws<InvalidOperationException>(() => AudioAddressableEditorUtility.Register(_settings, _clip, _destination, "audio/new"));
            Assert.That(FindDirectEntry(_source).address, Is.EqualTo("audio/old"));
            Assert.That(FindDirectEntry(_destination), Is.Null);
        }

        [Test]
        public void Register_RejectsNonAudioCollision()
        {
            string path = _root + "/Other.txt";
            File.WriteAllText(path, "test");
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            AddressableAssetEntry other = _settings.CreateOrMoveEntry(AssetDatabase.AssetPathToGUID(path), _source, false, false);
            other.SetAddress("audio/click", false);
            Assert.Throws<InvalidOperationException>(() => AudioAddressableEditorUtility.Register(_settings, _clip, _destination, "audio/click"));
            Assert.That(FindDirectEntry(_destination), Is.Null);
        }

        [Test]
        public void Catalog_PreservesExactAddressAndCountsNonAudioOwner()
        {
            AddressableAssetEntry existing = _settings.CreateOrMoveEntry(ClipGuid, _source, false, false);
            existing.SetAddress(" Audio/Click ", false);
            string path = _root + "/Other.txt";
            File.WriteAllText(path, "test");
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            AddressableAssetEntry other = _settings.CreateOrMoveEntry(AssetDatabase.AssetPathToGUID(path), _destination, false, false);
            other.SetAddress(" Audio/Click ", false);
            var entries = new List<AudioEntryInfo>();
            var issues = new List<string>();
            AudioAddressableEditorUtility.CollectEntries(_settings, entries, issues);
            Assert.That(entries.Count, Is.EqualTo(1));
            Assert.That(entries[0].Address, Is.EqualTo(" Audio/Click "));
            Assert.That(issues.Count, Is.EqualTo(1));
            Dictionary<string, int> counts = AudioAddressableEditorUtility.BuildMatchCounts(_settings, entries);
            Assert.That(counts[" Audio/Click "], Is.EqualTo(2));
            Assert.That(counts.ContainsKey("Audio/Click"), Is.False);
        }

        [Test]
        public void Catalog_NonAudioOnlyAddress_IsMissing()
        {
            string path = _root + "/Other.txt";
            File.WriteAllText(path, "test");
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            AddressableAssetEntry other = _settings.CreateOrMoveEntry(AssetDatabase.AssetPathToGUID(path), _destination, false, false);
            other.SetAddress("audio/missing", false);

            var entries = new List<AudioEntryInfo>();
            var issues = new List<string>();
            AudioAddressableEditorUtility.CollectEntries(_settings, entries, issues);
            Assert.That(entries, Is.Empty);
            Dictionary<string, int> counts = AudioAddressableEditorUtility.BuildMatchCounts(_settings, entries);
            Assert.That(counts.ContainsKey("audio/missing"), Is.False);
        }

        [TestCase(ExistingAudioEntryPolicy.Keep, AudioFolderEntryAction.Keep)]
        [TestCase(ExistingAudioEntryPolicy.MoveToSelectedGroup, AudioFolderEntryAction.Move)]
        [TestCase(ExistingAudioEntryPolicy.RebuildAddressAndMove, AudioFolderEntryAction.RebuildAndMove)]
        public void Folder_PolicyPreservesOrRebuildsAddress(ExistingAudioEntryPolicy policy, AudioFolderEntryAction action)
        {
            AudioAddressableEditorUtility.Register(_settings, _clip, _source, "custom/click");
            AudioFolderPreview preview = AudioAddressableEditorUtility.PreviewFolder(_settings, _folder, _destination, "Audio", policy);
            Assert.That(preview.Issues, Is.Empty);
            Assert.That(preview.Entries.Count, Is.EqualTo(1));
            Assert.That(preview.Entries[0].Action, Is.EqualTo(action));
            AudioFolderRegistrationResult result = AudioAddressableEditorUtility.RegisterFolder(_settings, _folder, _destination, "Audio", policy);
            Assert.That(result.Skipped, Is.EqualTo(policy == ExistingAudioEntryPolicy.Keep ? 1 : 0));
            AddressableAssetEntry entry = policy == ExistingAudioEntryPolicy.Keep ? FindDirectEntry(_source) : FindDirectEntry(_destination);
            Assert.That(entry.address, Is.EqualTo(policy == ExistingAudioEntryPolicy.RebuildAddressAndMove ? "Audio/Click" : "custom/click"));
        }

        [Test]
        public void Folder_InvalidPolicy_RejectsBeforeRegistration()
        {
            ExistingAudioEntryPolicy invalid = (ExistingAudioEntryPolicy)(-1);
            AudioFolderPreview preview = AudioAddressableEditorUtility.PreviewFolder(_settings, _folder, _destination, "Audio", invalid);
            Assert.That(preview.Issues, Is.Not.Empty);
            Assert.Throws<InvalidOperationException>(() => AudioAddressableEditorUtility.RegisterFolder(_settings, _folder, _destination, "Audio", invalid));
            Assert.That(_destination.entries.Count, Is.Zero);
        }

        [Test]
        public void Folder_KeepReadOnlyEntry_DoesNotMutate()
        {
            AddressableAssetEntry entry = _settings.CreateOrMoveEntry(ClipGuid, _source, true, false);
            entry.SetAddress("audio/keep", false);
            AudioFolderPreview preview = AudioAddressableEditorUtility.PreviewFolder(_settings, _folder, _destination, "Audio", ExistingAudioEntryPolicy.Keep);
            Assert.That(preview.Issues, Is.Empty);
            Assert.That(preview.KeepCount, Is.EqualTo(1));
            AudioFolderPreview move = AudioAddressableEditorUtility.PreviewFolder(_settings, _folder, _destination, "Audio", ExistingAudioEntryPolicy.MoveToSelectedGroup);
            Assert.That(move.Issues, Is.Not.Empty);
        }

        [Test]
        public void Folder_MutationFailure_RevertsRecordedGroups()
        {
            AudioAddressableEditorUtility.Register(_settings, _clip, _source, "audio/old");
            var expected = new InvalidOperationException("Injected registration failure.");
            InvalidOperationException failure = Assert.Throws<InvalidOperationException>(() =>
                AudioAddressableEditorUtility.ExecuteRegistration(_settings, new[] { _source, _destination }, "Test Audio Undo", () =>
                {
                    AddressableAssetEntry entry = _settings.CreateOrMoveEntry(ClipGuid, _destination, false, true);
                    entry.SetAddress("audio/new", true);
                    throw expected;
                }));
            Assert.That(failure, Is.SameAs(expected));
            Assert.That(FindDirectEntry(_destination), Is.Null);
            Assert.That(FindDirectEntry(_source).address, Is.EqualTo("audio/old"));
        }

        private string ClipGuid => AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(_clip));

        private AddressableAssetEntry FindDirectEntry(AddressableAssetGroup group)
        {
            foreach (AddressableAssetEntry entry in group.entries)
            {
                if (entry.guid == ClipGuid)
                {
                    return entry;
                }
            }

            return null;
        }

        private AudioClip CreateClip(string name)
        {
            string path = _root + "/Clips/" + name + ".wav";
            const int sampleRate = 44100;
            const int samples = 441;
            const short channels = 1;
            const short bitsPerSample = 16;
            const int dataSize = samples * sizeof(short);
            using (var writer = new BinaryWriter(File.Create(path)))
            {
                writer.Write(new[] { 'R', 'I', 'F', 'F' });
                writer.Write(36 + dataSize);
                writer.Write(new[] { 'W', 'A', 'V', 'E', 'f', 'm', 't', ' ' });
                writer.Write(16);
                writer.Write((short)1);
                writer.Write(channels);
                writer.Write(sampleRate);
                writer.Write(sampleRate * channels * bitsPerSample / 8);
                writer.Write((short)(channels * bitsPerSample / 8));
                writer.Write(bitsPerSample);
                writer.Write(new[] { 'd', 'a', 't', 'a' });
                writer.Write(dataSize);
                writer.Write(new byte[dataSize]);
            }

            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            Assert.That(clip, Is.Not.Null);
            return clip;
        }
    }
}
