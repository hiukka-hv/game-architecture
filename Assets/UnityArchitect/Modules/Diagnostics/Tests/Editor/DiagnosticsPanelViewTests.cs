using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using UnityArchitect.Core.Diagnostics;

namespace UnityArchitect.Platforms.Unity.Diagnostics.Tests
{
    // Builds the real UXML templates without a panel. UI Toolkit needs a panel to dispatch
    // clicks, so actions go through the host methods the view's callbacks call.
    [TestFixture]
    public sealed class DiagnosticsPanelViewTests
    {
        private const string ViewsFolder = "Assets/UnityArchitect/Modules/Diagnostics/Runtime/Unity/Views/";

        private readonly List<UnityEngine.Object> _owned = new List<UnityEngine.Object>();
        private bool _toggle;
        private float _slider = 0.25f;
        private string _text = "start";
        private int _choice = -1;
        private int _destructiveRuns;

        // NUnit reuses one fixture instance, so the control state starts fresh per test.
        [SetUp]
        public void SetUp()
        {
            _toggle = false;
            _slider = 0.25f;
            _text = "start";
            _choice = -1;
            _destructiveRuns = 0;
        }

        [TearDown]
        public void TearDown()
        {
            foreach (UnityEngine.Object owned in _owned)
            {
                UnityEngine.Object.DestroyImmediate(owned);
            }
            _owned.Clear();
        }

        [Test]
        public void View_BuildsOneRowPerControlWithItsModifierClass()
        {
            (UnityRuntimeDebugHost host, DiagnosticsPanelView view) = Create(ControlsPage());

            host.OpenHub();
            view.Sync(true);

            string[] expected =
            {
                "diag-row--header", "diag-row--value", "diag-row--button", "diag-row--toggle",
                "diag-row--slider", "diag-row--text-field", "diag-row--text-area", "diag-row--choice",
                "diag-row--actions",
            };
            Assert.That(view.Rows.childCount, Is.EqualTo(expected.Length));
            for (int index = 0; index < expected.Length; index++)
            {
                Assert.That(view.Rows[index].ClassListContains(expected[index]), Is.True, expected[index]);
            }
            Assert.That(view.Rows[1].Q<Label>("row-value").text, Is.EqualTo("42"));
            Assert.That(view.Rows[3].Q<Button>("row-button").text, Is.EqualTo("OFF"));
            Assert.That(view.Rows[4].Q<Slider>("row-slider").value, Is.EqualTo(0.25f));
            Assert.That(view.Rows[5].Q<TextField>("row-text-field").value, Is.EqualTo("start"));
            Assert.That(view.Rows[6].Q<Label>("row-text").text, Is.EqualTo("log text"));
            Assert.That(view.Rows[7].Q<Button>("row-button").text, Is.EqualTo("Choose (3)…"));
            Assert.That(view.Rows[8].Q("row-actions").childCount, Is.EqualTo(2));
            Assert.That(IsShown(view.Root.Q("overlay")), Is.True);
            Assert.That(IsShown(view.Root.Q("launcher")), Is.False);
        }

        [Test]
        public void Edits_ReachTheControlsAndRefreshTheirRows()
        {
            (UnityRuntimeDebugHost host, DiagnosticsPanelView view) = Create(ControlsPage());
            host.OpenHub();
            view.Sync(true);
            DebugPage page = host.Pages.GetOrCreatePage(0);

            host.ApplySliderValue((DebugSlider)page.Controls[4], 0.25f, 0.75f);
            host.SetTextValue((DebugTextField)page.Controls[5], "typed");
            // The toggle runs as a host operation, which keeps the host busy until it settles.
            host.SetToggle((DebugToggle)page.Controls[3], true);
            view.Sync(true);

            Assert.That(_toggle, Is.True);
            Assert.That(_slider, Is.EqualTo(0.75f));
            Assert.That(_text, Is.EqualTo("typed"));
            Assert.That(view.Rows[3].Q<Button>("row-button").text, Is.EqualTo("ON"));
            Assert.That(view.Rows[4].Q<Label>("row-label").text, Is.EqualTo($"Speed: {0.75f:0.00}"));
        }

        [Test]
        public void DestructiveButton_RunsOnlyOnTheSecondPress()
        {
            (UnityRuntimeDebugHost host, DiagnosticsPanelView view) = Create(ControlsPage());
            host.OpenHub();
            view.Sync(true);
            DebugButton reset = (DebugButton)host.Pages.GetOrCreatePage(0).Controls[2];

            host.PressButton(reset);
            view.Sync(true);
            Assert.That(_destructiveRuns, Is.Zero);
            Assert.That(view.Rows[2].Q<Button>("row-button").text, Is.EqualTo("CONFIRM: Reset"));

            host.PressButton(reset);
            Assert.That(_destructiveRuns, Is.EqualTo(1));
        }

        [Test]
        public void ChoicePicker_FiltersAndSelectsAnOption()
        {
            (UnityRuntimeDebugHost host, DiagnosticsPanelView view) = Create(ControlsPage());
            host.OpenHub();
            view.Sync(true);
            DebugChoice choice = (DebugChoice)host.Pages.GetOrCreatePage(0).Controls[7];

            host.OpenChoice(choice);
            view.Sync(false);
            Assert.That(IsShown(view.Root.Q("choice-picker")), Is.True);
            Assert.That(IsShown(view.Root.Q("panel")), Is.False);
            Assert.That(view.Root.Q("choice-list").Query<Button>().ToList().Count, Is.EqualTo(3));

            host.SetChoiceSearch("ar");
            view.Sync(false);
            Assert.That(view.Root.Q("choice-list").Query<Button>().ToList().Count, Is.EqualTo(1));

            host.SelectChoiceOption(1);
            view.Sync(true);
            Assert.That(_choice, Is.EqualTo(1));
            Assert.That(IsShown(view.Root.Q("choice-picker")), Is.False);
            Assert.That(view.Rows[7].Q<Button>("row-button").text, Is.EqualTo("Bear"));
        }

        [Test]
        public void SearchAndPaging_ShowTheMatchingRowsAndPages()
        {
            DebugPage second = new DebugPageBuilder("beta", "Beta").Value("Other", () => "1").Build();
            (UnityRuntimeDebugHost host, DiagnosticsPanelView view) = Create(ControlsPage(), second);
            host.OpenHub();
            view.Sync(true);

            host.SetSearch("speed");
            view.Sync(false);
            Assert.That(view.VisibleControls.Count, Is.EqualTo(1));

            host.MovePage(1);
            view.Sync(false);
            Assert.That(view.Root.Q<Button>("page-button").text, Is.EqualTo("Beta"));
            Assert.That(host.Search, Is.Empty, "Changing page clears the control search.");
            Assert.That(view.Rows.childCount, Is.EqualTo(1));

            host.TogglePagePicker();
            view.Sync(false);
            Assert.That(view.Root.Q("page-list").Query<Button>().ToList().Count, Is.EqualTo(2));
            host.SetPageSearch("alp");
            view.Sync(false);
            Assert.That(view.Root.Q("page-list").Query<Button>().ToList().Count, Is.EqualTo(1));
        }

        [Test]
        public void GoBack_LeavesTheInnermostLayerFirst()
        {
            (UnityRuntimeDebugHost host, DiagnosticsPanelView view) = Create(ControlsPage());
            host.OpenHub();
            host.OpenChoice((DebugChoice)host.Pages.GetOrCreatePage(0).Controls[7]);

            host.GoBack();
            Assert.That(host.OpenChoiceControl, Is.Null);
            Assert.That(host.IsHubOpen, Is.True);
            host.GoBack();
            view.Sync(false);
            Assert.That(host.IsHubOpen, Is.False);
            Assert.That(IsShown(view.Root.Q("overlay")), Is.False);
            Assert.That(IsShown(view.Root.Q("launcher")), Is.True);
        }

        [Test]
        public void SafeAreaInsets_AreConvertedToPanelUnits()
        {
            Vector4 insets = DiagnosticsPanelView.GetSafeAreaInsets(
                new Rect(40f, 100f, 900f, 1800f), new Vector2(1000f, 2000f), new Vector2(500f, 1000f));

            Assert.That(insets, Is.EqualTo(new Vector4(20f, 50f, 30f, 50f)));
        }

        [TestCase(RuntimeDebugCorner.TopLeft, true, true)]
        [TestCase(RuntimeDebugCorner.BottomRight, false, false)]
        public void Launcher_IsPlacedInsideTheSafeAreaAtItsCorner(RuntimeDebugCorner corner, bool left, bool top)
        {
            VisualElement launcher = new VisualElement();
            DiagnosticsPanelView.PlaceLauncher(launcher, corner, new Vector4(1f, 2f, 3f, 4f), new Vector2(10f, 20f));

            Assert.That(launcher.style.left.keyword == StyleKeyword.Auto, Is.Not.EqualTo(left));
            Assert.That(launcher.style.top.keyword == StyleKeyword.Auto, Is.Not.EqualTo(top));
            float horizontal = left ? launcher.style.left.value.value : launcher.style.right.value.value;
            float vertical = top ? launcher.style.top.value.value : launcher.style.bottom.value.value;
            Assert.That(horizontal, Is.EqualTo(left ? 11f : 13f));
            Assert.That(vertical, Is.EqualTo(top ? 22f : 24f));
        }

        [Test]
        public void Scale_FollowsTheShortEdgeAndStaysUsableOnSmallScreens()
        {
            Assert.That(UnityRuntimeDebugHost.CalculateScale(new Rect(0f, 0f, 840f, 1600f), 420f, 1f),
                Is.EqualTo(2f));
            Assert.That(UnityRuntimeDebugHost.CalculateScale(new Rect(0f, 0f, 360f, 640f), 420f, 2f),
                Is.EqualTo(1f));
        }

        [Test]
        public void LongText_IsCutToTheLabelBudget()
        {
            string text = new string('x', DiagnosticsPanelView.MaximumTextLength + 10);

            Assert.That(DiagnosticsPanelView.LimitText(text).Length,
                Is.LessThan(DiagnosticsPanelView.MaximumTextLength + 20));
            Assert.That(DiagnosticsPanelView.LimitText("short"), Is.EqualTo("short"));
        }

        private DebugPage ControlsPage()
        {
            return new DebugPageBuilder("alpha", "Alpha")
                .Header("Header")
                .Value("Value", () => "42")
                .Button("Reset", token =>
                {
                    _destructiveRuns++;
                    return Task.CompletedTask;
                }, destructive: true)
                .Toggle("Enabled", () => _toggle, (value, token) =>
                {
                    _toggle = value;
                    return Task.CompletedTask;
                })
                .Slider("Speed", 0f, 1f, () => _slider, value => _slider = value)
                .TextField("Name", () => _text, value => _text = value)
                .Control(new DebugTextArea("Log", () => "log text"))
                .Control(new DebugChoice("Animal", () => new[] { "Ant", "Bear", "Cat" }, () => _choice,
                    index => _choice = index))
                .Control(new DebugActionRow("Actions",
                    new DebugButton("One", token => Task.CompletedTask),
                    new DebugButton("Two", token => Task.CompletedTask)))
                .Build();
        }

        private (UnityRuntimeDebugHost, DiagnosticsPanelView) Create(params DebugPage[] pages)
        {
            DiagnosticsUiConfig config = Own(ScriptableObject.CreateInstance<DiagnosticsUiConfig>());
            SerializedObject serialized = new SerializedObject(config);
            serialized.FindProperty("panelTemplate").objectReferenceValue = Template("DiagnosticsPanel");
            serialized.FindProperty("rowTemplate").objectReferenceValue = Template("DiagnosticsRow");
            serialized.FindProperty("itemTemplate").objectReferenceValue = Template("DiagnosticsItem");
            serialized.FindProperty("theme").objectReferenceValue = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(
                "Assets/UnityArchitect/Modules/Diagnostics/Runtime/Unity/Views/DiagnosticsRuntimeTheme.tss");
            serialized.ApplyModifiedPropertiesWithoutUndo();

            UnityRuntimeDebugHost host = Own(new GameObject("DiagnosticsPanelViewTests"))
                .AddComponent<UnityRuntimeDebugHost>();
            List<IDebugPageProvider> providers = new List<IDebugPageProvider>();
            for (int index = 0; index < pages.Length; index++)
            {
                providers.Add(new PageProvider(pages[index], index));
            }
            host.Configure(config, true);
            host.Initialize(new Services(providers));

            VisualElement root = new VisualElement();
            config.PanelTemplate.CloneTree(root);
            return (host, new DiagnosticsPanelView(root, host));
        }

        private static VisualTreeAsset Template(string name)
        {
            VisualTreeAsset template = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(ViewsFolder + name + ".uxml");
            Assert.That(template, Is.Not.Null, name);
            return template;
        }

        private static bool IsShown(VisualElement element)
        {
            return element.style.display.value != DisplayStyle.None;
        }

        private T Own<T>(T owned) where T : UnityEngine.Object
        {
            _owned.Add(owned);
            return owned;
        }

        private sealed class PageProvider : IDebugPageProvider
        {
            private readonly DebugPage _page;

            public PageProvider(DebugPage page, int order)
            {
                _page = page;
                Order = order;
            }

            public string Id => _page.Id;
            public string DisplayName => _page.DisplayName;
            public int Order { get; }
            public DebugPage CreatePage() => _page;
        }

        private sealed class Services : IServiceProvider
        {
            private readonly IReadOnlyList<IDebugPageProvider> _providers;

            public Services(IReadOnlyList<IDebugPageProvider> providers)
            {
                _providers = providers;
            }

            public object GetService(Type serviceType)
            {
                return serviceType == typeof(IReadOnlyList<IDebugPageProvider>) ? _providers : null;
            }
        }
    }
}
