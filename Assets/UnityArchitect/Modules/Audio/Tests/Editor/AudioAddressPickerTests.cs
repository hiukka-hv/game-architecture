using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.Audio.Editor;
using UnityArchitect.Platforms.Unity.EditorUi;

namespace UnityArchitect.Platforms.Unity.Audio.Tests
{
    public sealed class AudioAddressPickerTests
    {
        private readonly List<UnityEngine.Object> _createdObjects = new List<UnityEngine.Object>();

        [TearDown]
        public void TearDown()
        {
            for (int index = _createdObjects.Count - 1; index >= 0; index--)
            {
                UnityEngine.Object created = _createdObjects[index];
                if (created != null)
                {
                    Undo.ClearUndo(created);
                    UnityEngine.Object.DestroyImmediate(created);
                }
            }

            _createdObjects.Clear();
        }

        [Test]
        public void Selection_RequiresSameUniqueLiveClip()
        {
            AudioClip first = AudioClip.Create("First", 1, 1, 44100, false);
            AudioClip second = AudioClip.Create("Second", 1, 1, 44100, false);
            try
            {
                var original = new[] { new AudioEntryInfo("Test", "", "", first) };
                Assert.That(AudioAddressPropertyDrawer.IsSelectionCurrent(original, original, "Test"), Is.True);
                Assert.That(AudioAddressPropertyDrawer.IsSelectionCurrent(original,
                    new AudioEntryInfo[0], "Test"), Is.False);
                Assert.That(AudioAddressPropertyDrawer.IsSelectionCurrent(original,
                    new[] { new AudioEntryInfo("Test", "", "", second) }, "Test"), Is.False);
                Assert.That(AudioAddressPropertyDrawer.IsSelectionCurrent(original,
                    new[] { original[0], original[0] }, "Test"), Is.False);
                UnityEngine.Object.DestroyImmediate(first);
                Assert.That(AudioAddressPropertyDrawer.IsSelectionCurrent(original, original, "Test"), Is.False);
            }
            finally
            {
                if (first != null) UnityEngine.Object.DestroyImmediate(first);
                UnityEngine.Object.DestroyImmediate(second);
            }
        }

        [Test]
        public void Selection_RejectsChangedTargetBeforeClearing()
        {
            AudioAddressTestAsset target = CreateAsset("Original");
            UnityEngine.Object[] targets = { target };
            var snapshot = new UnityArchitect.Platforms.Unity.EditorUi.EditorUiSelectionSnapshot(targets);
            target.SetAudioAddress("Newer");
            Assert.That(AudioAddressPropertyDrawer.TryApplySelection(targets, "audioAddress", "",
                snapshot, new AudioEntryInfo[0]), Is.False);
            Assert.That(target.AudioAddress, Is.EqualTo("Newer"));
        }

        [Test]
        public void MatchesSearch_WhenQueryTargetsCatalogFields_FindsEntry()
        {
            AudioClip clip = AudioClip.Create("ButtonConfirm", 1, 1, 44100, false);
            _createdObjects.Add(clip);
            var entry = new AudioEntryInfo("Confirm", "Interface Effects", "Assets/Game/Audio/UI/ButtonConfirm.wav", clip);

            Assert.That(AudioAddressPicker.MatchesSearch(entry, "AUDIO/UI"), Is.True);
            Assert.That(AudioAddressPicker.MatchesSearch(entry, "effects"), Is.True);
            Assert.That(AudioAddressPicker.MatchesSearch(entry, "game/audio"), Is.True);
            Assert.That(AudioAddressPicker.MatchesSearch(entry, "buttonconfirm"), Is.True);
            Assert.That(AudioAddressPicker.MatchesSearch(entry, "music"), Is.False);
        }

        [Test]
        public void BuildDisplayText_WhenValueIsEmptyMissingOrMixed_DescribesState()
        {
            AudioEntryInfo[] entries =
            {
                new AudioEntryInfo("Confirm", "Interface Effects", "Assets/Game/Audio/UI/ButtonConfirm.wav", null)
            };

            Assert.That(AudioAddressPropertyDrawer.BuildDisplayText(string.Empty, false, true, entries), Is.EqualTo("None"));
            Assert.That(AudioAddressPropertyDrawer.BuildDisplayText("Missing", false, true, entries), Is.EqualTo("Missing: Missing"));
            Assert.That(
                AudioAddressPropertyDrawer.BuildDisplayText("Confirm", false, false, Array.Empty<AudioEntryInfo>()),
                Is.EqualTo("Confirm"));
            Assert.That(AudioAddressPropertyDrawer.BuildDisplayText(string.Empty, true, true, entries), Is.EqualTo("—"));
        }

        [Test]
        public void SelectorState_WhenLoadingOrDuplicated_PreservesDistinctState()
        {
            Assert.That(AudioAddressPropertyDrawer.ResolveState(false, false, "Confirm", 0), Is.EqualTo(EditorUiProperty.SelectorState.Loading));
            Assert.That(AudioAddressPropertyDrawer.ResolveState(false, true, "Confirm", 2), Is.EqualTo(EditorUiProperty.SelectorState.Ambiguous));

            AudioEntryInfo[] duplicates =
            {
                new AudioEntryInfo("Confirm", "Interface Effects", "Assets/Game/Audio/UI/ButtonConfirm.wav", null),
                new AudioEntryInfo("Confirm", "Duplicate Effects", "Assets/Game/Audio/UI/ButtonConfirmDuplicate.wav", null)
            };
            Assert.That(AudioAddressPropertyDrawer.BuildDisplayText("Confirm", false, true, duplicates), Is.EqualTo("Ambiguous: Confirm"));
            Assert.That(AudioAddressPicker.IsOptionSelectable(1), Is.True);
            Assert.That(AudioAddressPicker.IsOptionSelectable(2), Is.False);
        }

        [Test]
        public void ApplySelection_WhenMultipleTargetsSelected_WritesAllAndUndoes()
        {
            AudioAddressTestAsset first = CreateAsset("First");
            AudioAddressTestAsset second = CreateAsset("Second");

            Undo.IncrementCurrentGroup();
            AudioAddressPropertyDrawer.ApplySelection(
                new UnityEngine.Object[] { first, second },
                "audioAddress",
                "Confirm");

            Assert.That(first.AudioAddress, Is.EqualTo("Confirm"));
            Assert.That(second.AudioAddress, Is.EqualTo("Confirm"));

            Undo.FlushUndoRecordObjects();
            Undo.PerformUndo();

            Assert.That(first.AudioAddress, Is.EqualTo("First"));
            Assert.That(second.AudioAddress, Is.EqualTo("Second"));
        }

        [Test]
        public void GetEntries_WhenReadRepeatedly_ReusesCacheUntilInvalidated()
        {
            AudioAddressableEditorUtility.InvalidateEntryCache();
            int initialDiscoveryCount =
                AudioAddressableEditorUtility.EntryDiscoveryCount;

            AudioEntryInfo[] first = AudioAddressableEditorUtility.GetEntries();
            Assert.That(AudioAddressableEditorUtility.TryGetCachedEntries(out AudioEntryInfo[] snapshot), Is.True);
            Assert.That(first, Is.Not.SameAs(snapshot));
            int discoveryCount =
                AudioAddressableEditorUtility.EntryDiscoveryCount;
            Assert.That(discoveryCount, Is.EqualTo(initialDiscoveryCount + 1));

            for (int index = 0; index < 20; index++)
            {
                AudioEntryInfo[] copy = AudioAddressableEditorUtility.GetEntries();
                Assert.That(copy, Is.EqualTo(first));
                Assert.That(copy, Is.Not.SameAs(first));
                Assert.That(AudioAddressableEditorUtility.TryGetCachedEntries(out AudioEntryInfo[] current), Is.True);
                Assert.That(current, Is.SameAs(snapshot));
            }

            Assert.That(AudioAddressableEditorUtility.EntryDiscoveryCount, Is.EqualTo(discoveryCount));

            AudioAddressableEditorUtility.InvalidateEntryCache();
            Assert.That(AudioAddressableEditorUtility.TryGetCachedEntries(out _), Is.False);
            AudioAddressableEditorUtility.RefreshEntryCacheForTests();
            Assert.That(AudioAddressableEditorUtility.EntryDiscoveryCount, Is.EqualTo(discoveryCount + 1));
        }

        [Test]
        public void MatchesSearch_DestroyedClip_UsesRemainingFields()
        {
            AudioClip clip = AudioClip.Create("DestroyedClip", 1, 1, 44100, false);
            var entry = new AudioEntryInfo("Keep", "Effects", "Assets/Keep.wav", clip);
            UnityEngine.Object.DestroyImmediate(clip);
            Assert.That(AudioAddressPicker.MatchesSearch(entry, "keep"), Is.True);
            Assert.That(AudioAddressPicker.MatchesSearch(entry, "DestroyedClip"), Is.False);
        }

        [Test]
        public void Selection_RequiresExactAddressAndLiveOwner()
        {
            AudioClip clip = AudioClip.Create("ExactClip", 1, 1, 44100, false);
            _createdObjects.Add(clip);
            var original = new[] { new AudioEntryInfo("Audio/Test", "", "", clip) };
            var changed = new[] { new AudioEntryInfo("Test", "", "", clip) };
            Assert.That(AudioAddressPropertyDrawer.IsSelectionCurrent(original, changed, "Audio/Test"), Is.False);
            Assert.That(AudioAddressPropertyDrawer.IsSelectionCurrent(original, null, "Audio/Test"), Is.False);
            Assert.That(AudioAddressPropertyDrawer.IsSelectionCurrent(null, null, ""), Is.True);
        }

        [Test]
        public void Selection_DestroyedOwner_RejectsBeforeClearing()
        {
            AudioAddressTestAsset target = CreateAsset("Old");
            UnityEngine.Object[] targets = { target };
            var snapshot = new EditorUiSelectionSnapshot(targets);
            UnityEngine.Object.DestroyImmediate(target);
            Assert.That(AudioAddressPropertyDrawer.TryApplySelection(targets, "audioAddress", "", snapshot, Array.Empty<AudioEntryInfo>()), Is.False);
        }

        private AudioAddressTestAsset CreateAsset(string address)
        {
            AudioAddressTestAsset asset =
                ScriptableObject.CreateInstance<AudioAddressTestAsset>();
            asset.SetAudioAddress(address);
            _createdObjects.Add(asset);
            return asset;
        }

        private sealed class AudioAddressTestAsset : ScriptableObject
        {
            [SerializeField]
            [AudioAddress]
            private string audioAddress = string.Empty;

            public string AudioAddress => audioAddress;

            public void SetAudioAddress(string address)
            {
                audioAddress = address;
            }
        }
    }
}
