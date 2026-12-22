using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Game.Gameplay.Editor;
using NUnit.Framework;
using UnityArchitect.Platforms.Unity.LevelFlow;
using UnityEngine;

namespace Game.Tests.Gameplay
{
    /// <summary>A level pack carries each level's data by address and puts it back.</summary>
    public sealed class LevelPackActionsTests
    {
        private readonly List<GameObject> _roots = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            _roots.ForEach(Object.DestroyImmediate);
            _roots.Clear();
        }

        [Test]
        public async Task ExportThenImport_RestoresEveryLevelByAddress()
        {
            GameObject first = Level("A", "one");
            GameObject second = Level("B", "two");
            GameObject plain = Root("plain");
            string json = LevelPackActions.Export(new[] { ("levels/a", first), ("levels/b", second), ("x", plain) });
            first.GetComponent<PackProbe>().value = "changed";
            second.GetComponent<PackProbe>().value = "changed";
            var roots = new Dictionary<string, GameObject> { ["levels/a"] = first, ["levels/b"] = second };
            var applied = new List<GameObject>();

            LevelPackImportResult result = await LevelPackActions.ImportAsync(json,
                address => roots.TryGetValue(address, out GameObject root) ? root : null, applied.Add);

            Assert.That(result.Applied, Is.EqualTo(2));
            Assert.That(result.Missing, Is.Empty, "A root without level data is not exported.");
            Assert.That(first.GetComponent<PackProbe>().value, Is.EqualTo("one"));
            Assert.That(second.GetComponent<PackProbe>().value, Is.EqualTo("two"));
            Assert.That(applied, Is.EqualTo(new[] { first, second }));
        }

        [Test]
        public async Task Import_ListsAddressesWithNoLevel()
        {
            string json = LevelPackActions.Export(new[] { ("gone", Level("A", "one")) });

            LevelPackImportResult result = await LevelPackActions.ImportAsync(json, address => null);

            Assert.That(result.Applied, Is.EqualTo(0));
            Assert.That(result.Missing, Is.EqualTo(new[] { "gone" }));
        }

        [Test]
        public void Import_RejectsAFileThatIsNotAPack()
        {
            Assert.That(async () => await LevelPackActions.ImportAsync("not json", address => null),
                Throws.ArgumentException);
        }

        private GameObject Level(string name, string value)
        {
            GameObject root = Root(name);
            root.AddComponent<PackProbe>().value = value;
            return root;
        }

        private GameObject Root(string name)
        {
            var root = new GameObject(name);
            _roots.Add(root);
            return root;
        }
    }

    /// <summary>A level data participant holding one string, for pack tests.</summary>
    public sealed class PackProbe : MonoBehaviour, ILevelDataParticipant
    {
        public string value;

        public string DataKey => "probe";

        public string Capture() => value;

        public Task RestoreAsync(string json, CancellationToken cancellationToken)
        {
            value = json;
            return Task.CompletedTask;
        }
    }
}
