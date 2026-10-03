using System;
using System.Threading;
using NUnit.Framework;

namespace UnityArchitect.Systems.PlayerProgress.Tests
{
    [Property("UnityArchitect.NUnitContract", "ContextFree")]
    public sealed class PlayerProgressSnapshotPreparerTests
    {
        [Test]
        public void Prepare_WhenRequiredSectionMissing_DoesNotInvokeMigration()
        {
            int calls = 0;
            PlayerProgressSnapshotPreparer preparer = Preparer(
                Rule("a", 2, migrate: section => { calls++; return Section("a", 2); }),
                Rule("required", 1));
            PlayerProgressPreparationResult result = preparer.Prepare(Snapshot(Section("a", 1)));
            Assert.That(result.Status, Is.EqualTo(PlayerProgressPreparationStatus.MissingSection));
            Assert.That(result.SectionId, Is.EqualTo("required"));
            Assert.That(result.Snapshot, Is.Null);
            Assert.That(calls, Is.Zero);
        }

        [TestCase(3, PlayerProgressPreparationStatus.NewerSchema)]
        [TestCase(1, PlayerProgressPreparationStatus.MigrationMissing)]
        public void Prepare_WhenSchemaUnsupported_RejectsBeforeValidation(
            int version, PlayerProgressPreparationStatus expected)
        {
            int calls = 0;
            PlayerProgressSectionRule rule = new PlayerProgressSectionRule("a", 2, true,
                section => { calls++; return null; });
            PlayerProgressPreparationResult result = Preparer(rule).Prepare(Snapshot(Section("a", version)));
            Assert.That(result.Status, Is.EqualTo(expected));
            Assert.That(calls, Is.Zero);
        }

        [Test]
        public void Prepare_WhenMigrationSucceeds_PreservesUnknownSectionsAndOriginal()
        {
            byte[] originalBytes = { 1 };
            PlayerProgressSection old = new PlayerProgressSection("a", 1, originalBytes);
            PlayerProgressSection unknown = Section("future", 88);
            PlayerProgressSnapshot source = Snapshot(old, unknown);
            PlayerProgressSnapshotPreparer preparer = Preparer(
                Rule("a", 2, migrate: section =>
                {
                    byte[] copy = section.CopyPayload();
                    copy[0] = 9;
                    return new PlayerProgressSection(section.Id, 2, copy);
                }));
            PlayerProgressPreparationResult result = preparer.Prepare(source);
            Assert.That(result.Success, Is.True);
            Assert.That(result.WasMigrated, Is.True);
            Assert.That(result.Snapshot.Id, Is.Not.EqualTo(source.Id));
            Assert.That(result.Snapshot.Sections[0].SchemaVersion, Is.EqualTo(2));
            Assert.That(result.Snapshot.Sections[0].CopyPayload(), Is.EqualTo(new byte[] { 9 }));
            Assert.That(result.Snapshot.Sections[1], Is.SameAs(unknown));
            Assert.That(source.Sections[0].SchemaVersion, Is.EqualTo(1));
            Assert.That(source.Sections[0].CopyPayload(), Is.EqualTo(new byte[] { 1 }));
            Assert.That(originalBytes, Is.EqualTo(new byte[] { 1 }));
        }

        [Test]
        public void Prepare_WhenAlreadyCurrent_DoesNotChangeIdentityOrInvokeMigration()
        {
            int migrations = 0;
            PlayerProgressSnapshot source = Snapshot(Section("a", 2));
            PlayerProgressPreparationResult result = Preparer(
                Rule("a", 2, migrate: section => { migrations++; return section; })).Prepare(source);
            Assert.That(result.Success, Is.True);
            Assert.That(result.WasMigrated, Is.False);
            Assert.That(result.Snapshot, Is.SameAs(source));
            Assert.That(migrations, Is.Zero);
        }

        [TestCase("other", 2)]
        [TestCase("a", 1)]
        [TestCase("a", 3)]
        public void Prepare_WhenMigrationReturnsWrongIdentityOrSchema_DoesNotPublish(string id, int version)
        {
            PlayerProgressPreparationResult result = Preparer(
                Rule("a", 2, migrate: section => Section(id, version))).Prepare(Snapshot(Section("a", 1)));
            Assert.That(result.Status, Is.EqualTo(PlayerProgressPreparationStatus.InvalidData));
            Assert.That(result.Snapshot, Is.Null);
        }

        [Test]
        public void Prepare_WhenLaterSectionFails_DoesNotPublishPartiallyMigratedSnapshot()
        {
            PlayerProgressSnapshot source = Snapshot(Section("a", 1), Section("b", 1));
            PlayerProgressSnapshotPreparer preparer = Preparer(
                Rule("a", 2, migrate: section => Section("a", 2)),
                new PlayerProgressSectionRule("b", 1, true, section => "Negative balance."));
            PlayerProgressPreparationResult result = preparer.Prepare(source);
            Assert.That(result.Success, Is.False);
            Assert.That(result.SectionId, Is.EqualTo("b"));
            Assert.That(result.Snapshot, Is.Null);
            Assert.That(source.Sections[0].SchemaVersion, Is.EqualTo(1));
        }

        [Test]
        public void Prepare_WhenRelatedSectionsConflict_RejectsWholeSnapshot()
        {
            PlayerProgressSnapshotPreparer preparer = new PlayerProgressSnapshotPreparer(
                new[] { Rule("claims", 1), Rule("results", 1) }, 64,
                snapshot => snapshot.Sections[0].CopyPayload()[0] > snapshot.Sections[1].CopyPayload()[0]
                    ? "Claimed sequence exceeds result sequence." : null);
            PlayerProgressSnapshot source = Snapshot(
                new PlayerProgressSection("claims", 1, new byte[] { 5 }),
                new PlayerProgressSection("results", 1, new byte[] { 3 }));
            PlayerProgressPreparationResult result = preparer.Prepare(source);
            Assert.That(result.Status, Is.EqualTo(PlayerProgressPreparationStatus.InvalidData));
            Assert.That(result.SectionId, Is.Null);
            Assert.That(result.Snapshot, Is.Null);
        }

        [Test]
        public void Prepare_WhenCanceledAfterMigration_DoesNotInvokeValidationOrPublish()
        {
            using (CancellationTokenSource cancellation = new CancellationTokenSource())
            {
                int validations = 0;
                PlayerProgressSnapshotPreparer preparer = Preparer(new PlayerProgressSectionRule(
                    "a", 2, true,
                    section => { validations++; return null; },
                    section => { cancellation.Cancel(); return Section("a", 2); }));
                Assert.Throws<OperationCanceledException>(() =>
                    preparer.Prepare(Snapshot(Section("a", 1)), cancellation.Token));
                Assert.That(validations, Is.Zero);
            }
        }

        [Test]
        public void Prepare_WhenInputOrMigrationExceedsLimit_DoesNotPublish()
        {
            int migrations = 0;
            PlayerProgressSnapshotPreparer preparer = new PlayerProgressSnapshotPreparer(
                new[] { Rule("a", 2, migrate: section =>
                {
                    migrations++;
                    return new PlayerProgressSection("a", 2, new byte[3]);
                }) }, 2, snapshot => null);
            PlayerProgressPreparationResult oversized = preparer.Prepare(
                Snapshot(new PlayerProgressSection("a", 1, new byte[3])));
            Assert.That(oversized.Status, Is.EqualTo(PlayerProgressPreparationStatus.PayloadTooLarge));
            Assert.That(migrations, Is.Zero);
            PlayerProgressPreparationResult grown = preparer.Prepare(Snapshot(Section("a", 1)));
            Assert.That(grown.Status, Is.EqualTo(PlayerProgressPreparationStatus.PayloadTooLarge));
            Assert.That(grown.Snapshot, Is.Null);
        }

        [Test]
        public void Prepare_WhenCallbackRejectsData_DoesNotExposeExceptionPayload()
        {
            PlayerProgressSnapshotPreparer preparer = Preparer(
                Rule("a", 2, migrate: section => throw new FormatException("sensitive payload")));
            PlayerProgressPreparationResult result = preparer.Prepare(Snapshot(Section("a", 1)));
            Assert.That(result.Status, Is.EqualTo(PlayerProgressPreparationStatus.InvalidData));
            Assert.That(result.Error, Does.Not.Contain("sensitive"));
            Assert.That(result.Snapshot, Is.Null);
        }

        [Test]
        public void Prepare_WhenOptionalSectionAbsent_DoesNotCreateDefaults()
        {
            PlayerProgressSnapshot source = Snapshot(Section("unknown", 4));
            PlayerProgressPreparationResult result = Preparer(
                new PlayerProgressSectionRule("optional", 1, false, section => null)).Prepare(source);
            Assert.That(result.Success, Is.True);
            Assert.That(result.Snapshot, Is.SameAs(source));
            Assert.That(result.Snapshot.Sections.Count, Is.EqualTo(1));
        }

        [Test]
        public void Constructor_WhenRulesRepeat_RejectsAmbiguousOwnership()
        {
            Assert.Throws<ArgumentException>(() => Preparer(Rule("a", 1), Rule("a", 2)));
        }

        private static PlayerProgressSection Section(string id, int version)
        {
            return new PlayerProgressSection(id, version, new byte[] { 1 });
        }

        private static PlayerProgressSnapshot Snapshot(params PlayerProgressSection[] sections)
        {
            return new PlayerProgressSnapshot(Guid.NewGuid().ToString("N"), sections);
        }

        private static PlayerProgressSectionRule Rule(
            string id, int version, Func<PlayerProgressSection, PlayerProgressSection> migrate = null)
        {
            return new PlayerProgressSectionRule(id, version, true, section => null, migrate);
        }

        private static PlayerProgressSnapshotPreparer Preparer(params PlayerProgressSectionRule[] rules)
        {
            return new PlayerProgressSnapshotPreparer(rules, 64, snapshot => null);
        }
    }
}
