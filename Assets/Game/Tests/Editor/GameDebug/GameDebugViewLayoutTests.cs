using System.Linq;
using System.Threading.Tasks;
using Game.GameDebug;
using NUnit.Framework;
using UnityArchitect.Core.Diagnostics;
using UnityEditor;
using UnityEngine;

namespace Game.Tests.GameDebug
{
    public sealed class GameDebugViewLayoutTests
    {
        private const string PopupPath = "Assets/Game/Presentation/Prefabs/Popups/Debug/DebugPopup.prefab";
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
        public void OnlyTheFirstSectionStartsOpen_AndATapOnATitleFoldsIt()
        {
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
            Assert.That(active, Is.EqualTo(2), "the title and the choice; options and search stay folded");
            Assert.That(ActiveLines(), Is.EqualTo(1), "the action row puts both buttons on one line");
        }

        private static DebugPage Page(string id, string name) => new DebugPageBuilder(id, name)
            .Value("A", () => "1")
            .Value("B", () => "2")
            .Build();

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
