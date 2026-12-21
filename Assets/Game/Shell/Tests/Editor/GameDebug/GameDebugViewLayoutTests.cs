using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Game.GameDebug;
using NUnit.Framework;
using TMPro;
using UnityArchitect.Core.Diagnostics;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Tests.GameDebug
{
    public sealed class GameDebugViewLayoutTests
    {
        private const string PopupPath = "Assets/Game/Shell/Persistent/Debug/Prefabs/DebugPopup.prefab";
        private GameObject _popup;
        private GameDebugView _view;

        [SetUp]
        public void SetUp()
        {
            GameDebugView.ResetSections();
            _popup = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(PopupPath));
            _view = _popup.GetComponentInChildren<GameDebugView>(true);
            _view.ValidateConfiguration();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_popup);
            GameDebugView.ResetSections();
        }

        [Test]
        public void ATapOnATabShowsOnlyThatSection_AndThePopupReopensOnIt()
        {
            DebugPage[] pages = { Page("level", "Level"), Buttons("ads", "Ads") };
            _view.ShowPages(pages);

            Assert.That(ActiveLines(), Is.EqualTo(1), "the first section shows its two values on one line");
            Assert.That(Tabs(), Has.Length.EqualTo(2));

            Tabs()[1].OnPointerClick(null);
            Assert.That(ActiveLines(), Is.EqualTo(0));
            Assert.That(ActiveRows("ButtonRow"), Is.EqualTo(1));

            _view.ShowPages(pages);
            Assert.That(Tabs(), Has.Length.EqualTo(2), "the old tabs are gone");
            Assert.That(ActiveRows("ButtonRow"), Is.EqualTo(1), "the last tab opens again");

            _view.ShowPages(new[] { pages[0] });
            Assert.That(ActiveLines(), Is.EqualTo(1), "a scene without that section opens the first");
        }

        [Test]
        public void ATapAnywhereOnAToggleRowAsksForTheOtherValue_ExceptWhileBusy()
        {
            _view.ShowPages(new[]
            {
                new DebugPageBuilder("overlays", "Overlays")
                    .Toggle("FPS", () => true, (_, __) => Task.CompletedTask).Build()
            });
            var asked = new List<bool>();
            _view.ToggleRequested += (_, value) => asked.Add(value);
            GameDebugTap row = Content().GetComponentsInChildren<GameDebugTap>(false).Single();

            row.OnPointerClick(null);
            _view.SetBusy(true);
            row.OnPointerClick(null);

            Assert.That(asked, Is.EqualTo(new[] { false }));
        }

        [Test]
        public void ANumberFieldTakesDigitsOnly_AndATextFieldAnything()
        {
            _view.ShowPages(new[]
            {
                new DebugPageBuilder("level", "Level")
                    .NumberField("Level number", () => "1", _ => { })
                    .TextField("Name", () => "a", _ => { }).Build()
            });

            TMP_InputField[] inputs = Content().GetComponentsInChildren<TMP_InputField>(false);
            Assert.That(inputs.Select(input => input.contentType), Is.EqualTo(new[]
            {
                TMP_InputField.ContentType.IntegerNumber, TMP_InputField.ContentType.Standard
            }));
        }

        [Test]
        public void EveryControlIsTallEnoughForAFinger()
        {
            var serialized = new SerializedObject(_view);
            foreach (string row in new[] { "buttonRow", "toggleRow", "textFieldRow", "tabTemplate" })
            {
                var template = (GameObject)serialized.FindProperty(row).objectReferenceValue;
                Assert.That(template.GetComponent<LayoutElement>().minHeight, Is.GreaterThanOrEqualTo(112f), row);
            }
        }

        [Test]
        public void WithoutATabRow_OnlyTheFirstSectionStartsOpen_AndATapOnATitleFoldsIt()
        {
            var serialized = new SerializedObject(_view);
            serialized.FindProperty("tabContent").objectReferenceValue = null;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            _view.ShowPages(new[] { Page("level", "Level"), Page("ads", "Ads") });

            Assert.That(ActiveLines(), Is.EqualTo(1), "the open section's two values share one line");
            GameDebugTap[] titles = Content().GetComponentsInChildren<GameDebugTap>(false);
            Assert.That(titles, Has.Length.EqualTo(2));

            titles[0].OnPointerClick(null);
            Assert.That(ActiveLines(), Is.EqualTo(0));

            titles[1].OnPointerClick(null);
            Assert.That(ActiveLines(), Is.EqualTo(1));
        }

        [Test]
        public void ChoiceOptionsStayHiddenUntilTheChoiceOpens()
        {
            string[] options = Enumerable.Range(0, 10).Select(index => "kind" + index).ToArray();
            DebugPage page = new DebugPageBuilder("rewards", "Rewards")
                .Control(new DebugChoice("Kind", () => options, () => 0, _ => { }))
                .Control(new DebugActionRow("Apply", new DebugButton("Grant", _ => Task.CompletedTask),
                    new DebugButton("Spend", _ => Task.CompletedTask)))
                .Build();

            _view.ShowPages(new[] { page });

            Transform content = Content();
            int active = Enumerable.Range(0, content.childCount).Count(index => content.GetChild(index).gameObject.activeSelf
                && content.GetChild(index).name != "Line");
            Assert.That(active, Is.EqualTo(1), "the choice; options and search stay folded");
            Assert.That(ActiveLines(), Is.EqualTo(1), "the action row puts both buttons on one line");
        }

        private static DebugPage Page(string id, string name) => new DebugPageBuilder(id, name)
            .Value("A", () => "1")
            .Value("B", () => "2")
            .Build();

        private static DebugPage Buttons(string id, string name) => new DebugPageBuilder(id, name)
            .Button("Run", _ => Task.CompletedTask)
            .Build();

        private GameDebugTap[] Tabs() =>
            ((Transform)new SerializedObject(_view).FindProperty("tabContent").objectReferenceValue)
            .GetComponentsInChildren<GameDebugTap>(false);

        private int ActiveRows(string row)
        {
            Transform content = Content();
            return Enumerable.Range(0, content.childCount).Select(content.GetChild)
                .Count(child => child.name == row && child.gameObject.activeSelf);
        }

        private Transform Content() =>
            (Transform)new SerializedObject(_view).FindProperty("content").objectReferenceValue;

        private int ActiveLines()
        {
            Transform content = Content();
            return Enumerable.Range(0, content.childCount).Select(content.GetChild)
                .Count(child => child.name == "Line" && child.gameObject.activeSelf);
        }
    }
}
