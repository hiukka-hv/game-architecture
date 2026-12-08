using System.Collections.Generic;
using NUnit.Framework;
using UnityArchitect.Platforms.Unity.Resource.Editor;

namespace UnityArchitect.Platforms.Unity.Resource.Tests
{
    /// <summary>The file-name address rule and the reference rewrite of its migration.</summary>
    public sealed class AddressNamingTests
    {
        [Test]
        public void AddressOf_IsTheFileNameWithoutItsExtension()
        {
            Assert.That(AddressNaming.AddressOf("Assets/Game/Popups/SettingsPopup.prefab"), Is.EqualTo("SettingsPopup"));
            Assert.That(AddressNaming.AddressOf("Assets/Scenes/Menu.unity"), Is.EqualTo("Menu"));
        }

        [Test]
        public void RewriteReferences_ReplacesWholeValuesOnly()
        {
            var renames = new Dictionary<string, string> { ["scenes/menu"] = "Menu" };
            const string text = "  address: scenes/menu\r\n  other: scenes/menu-dark\r\n  - 'scenes/menu'\n  note: x\n";

            string result = AddressReferences.RewriteReferences(text, renames, out int count);

            Assert.That(count, Is.EqualTo(2));
            Assert.That(result,
                Is.EqualTo("  address: Menu\r\n  other: scenes/menu-dark\r\n  - 'Menu'\n  note: x\n"));
        }

        [Test]
        public void Renames_SkipAddressesThatDoNotChange()
        {
            var renames = new[]
            {
                new AddressRename("a", "Assets/Menu.unity", "scenes/menu", "Menu", "Scenes"),
                new AddressRename("b", "Assets/Hud.prefab", "Hud", "Hud", "UI"),
            };

            Assert.That(AddressReferences.Renames(renames),
                Is.EqualTo(new Dictionary<string, string> { ["scenes/menu"] = "Menu" }));
        }

        [Test]
        public void EveryAddressableAssetInTheProject_IsAddressedByItsUniqueFileName()
        {
            var settings = AddressNaming.ProjectSettings;
            Assume.That(settings, Is.Not.Null);
            Assume.That(AddressNamingSettings.instance.Enabled, Is.True);

            IReadOnlyList<AddressRename> renames = AddressNaming.Plan(settings, AddressNamingSettings.instance.ManualLabel);

            Assert.That(renames, Is.Empty, string.Join("\n", Describe(renames)));
            Assert.That(AddressNaming.Duplicates(settings, renames).Keys, Is.Empty);
        }

        private static IEnumerable<string> Describe(IEnumerable<AddressRename> renames)
        {
            foreach (AddressRename rename in renames)
            {
                yield return $"{rename.AssetPath}: '{rename.OldAddress}' should be '{rename.NewAddress}'";
            }
        }
    }
}
