using System;
using System.Text;
using NUnit.Framework;
using UnityArchitect.Platforms.Unity.PlayerProgress;
using UnityArchitect.Systems.PlayerProgress;

namespace Game.PlayerProgress.Tests
{
    public sealed class UnityCloudSaveProgressSnapshotDecoderTests
    {
        internal static readonly UnityCloudSaveCapacityOptions Options = new UnityCloudSaveCapacityOptions();
        internal static readonly PlayerProgressProfile Profile = new PlayerProgressProfile(
            "sandbox", "ugs/project", "source", PlayerProgressProfileKind.Player);

        internal static UnityCloudSaveProgressSnapshotDecoder.Entry ValidEntry()
        {
            PlayerProgressSnapshot snapshot = new PlayerProgressSnapshot(new string('b', 32), new[]
            {
                new PlayerProgressSection("settings", 1, new byte[] { 1, 2 }),
                new PlayerProgressSection("progress", 2, new byte[] { 3, 4, 5 })
            });
            UnityCloudSaveEnvelopeCodec.Envelope envelope = new UnityCloudSaveEnvelopeCodec(Options).Encode(
                Profile, snapshot, new string('a', 32), new string('c', 32),
                Array.Empty<PlayerProgressCloudReference>(), Array.Empty<PlayerProgressCloudReference>()).Value;
            return new UnityCloudSaveProgressSnapshotDecoder.Entry(
                "player_progress_candidate_v1_" + new string('a', 32),
                "lock", Encoding.UTF8.GetString(envelope.CopyBytes()));
        }

        [Test]
        public void Decode_WhenComplete_PreservesEverySectionAndSchema()
        {
            PlayerProgressCloudReadResult result = new UnityCloudSaveProgressSnapshotDecoder(Options).Decode(
                Profile, new[] { ValidEntry() });
            Assert.That(result.Status, Is.EqualTo(PlayerProgressCloudReadStatus.ObservedCandidates));
            Assert.That(result.Candidates[0].Snapshot.Sections.Count, Is.EqualTo(2));
            PlayerProgressSection progress = null;
            foreach (PlayerProgressSection section in result.Candidates[0].Snapshot.Sections)
            {
                if (section.Id == "progress")
                {
                    progress = section;
                }
            }
            Assert.That(progress, Is.Not.Null);
            Assert.That(progress.SchemaVersion, Is.EqualTo(2));
            CollectionAssert.AreEqual(new byte[] { 3, 4, 5 }, progress.CopyPayload());
        }

        [TestCase("corrupt")]
        [TestCase("identity")]
        [TestCase("duplicate")]
        public void Decode_WhenObservationInvalid_ReturnsNoPartialCandidates(string scenario)
        {
            UnityCloudSaveProgressSnapshotDecoder.Entry entry = ValidEntry();
            PlayerProgressProfile profile = scenario == "identity" ? new PlayerProgressProfile(
                "sandbox", "ugs/project", "other", PlayerProgressProfileKind.Player) : Profile;
            UnityCloudSaveProgressSnapshotDecoder.Entry[] entries = scenario == "duplicate"
                ? new[] { entry, entry } : new[] { scenario == "corrupt"
                    ? new UnityCloudSaveProgressSnapshotDecoder.Entry(entry.Key, entry.WriteLock, "{}") : entry };
            PlayerProgressCloudReadResult result = new UnityCloudSaveProgressSnapshotDecoder(Options).Decode(
                profile, entries);
            Assert.That(result.Status, Is.Not.EqualTo(PlayerProgressCloudReadStatus.ObservedCandidates));
            Assert.That(result.Candidates, Is.Empty);
        }
    }
}
