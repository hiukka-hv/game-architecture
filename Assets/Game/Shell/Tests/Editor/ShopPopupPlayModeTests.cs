using System.Collections;
using System.Linq;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Game.Menu;
using Game.Shop;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using UnityArchitect.Platforms.Unity.Bootstrap;

namespace Game.Tests
{
    [TestFixture]
    [Category("Integration")]
    public sealed class ShopPopupPlayModeTests
    {
        private const string BootstrapSceneName = "Bootstrap";
        private const float OperationTimeoutSeconds = 120f;
        private const float UiTimeoutSeconds = 10f;

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (!Application.isPlaying)
            {
                yield break;
            }

            UnityApplicationBootstrap bootstrap = FindLoadedBootstrap();
            if (bootstrap != null && bootstrap.Application != null)
            {
                Task shutdownTask = bootstrap.ShutdownAsync().AsTask();
                yield return WaitForTask(shutdownTask, "Shop cleanup");
                shutdownTask.GetAwaiter().GetResult();
            }

            yield return new ExitPlayMode();
        }

        [UnityTest]
        public IEnumerator OpenClose_WhenApplicationRuns_ReusesShopPopup()
        {
            yield return new EnterPlayMode();

            UnityApplicationBootstrap bootstrap = FindLoadedBootstrap();
            if (bootstrap == null)
            {
                AsyncOperation load = SceneManager.LoadSceneAsync(
                    BootstrapSceneName,
                    LoadSceneMode.Single);
                Assert.That(load, Is.Not.Null);
                yield return load;
                bootstrap = FindRequiredLoadedBootstrap();
            }

            Task startupTask = bootstrap.WaitForStartupAsync().AsTask();
            yield return WaitForTask(startupTask, "application startup");
            startupTask.GetAwaiter().GetResult();

            MenuView menu = FindSingleLoaded<MenuView>(true);
            Button shopButton = RequireButton(
                menu.transform,
                "VisualRoot/Header/TopRight/ShopButton");
            shopButton.onClick.Invoke();
            yield return WaitForShopState(true);

            ShopView first = FindSingleLoaded<ShopView>(true);
            GameObject firstPopup = first.transform.parent.gameObject;
            Assert.DoesNotThrow(first.ValidateConfiguration);
            Assert.That(first.Rows.Count(row => row.gameObject.activeSelf), Is.GreaterThan(0),
                "The Shop lists no pack.");
            RequireButton(first.transform, "VisualRoot/RestoreButton");
            Button close = RequireButton(
                first.transform,
                "VisualRoot/CloseButton");
            close.onClick.Invoke();
            yield return WaitForShopState(false);

            shopButton.onClick.Invoke();
            yield return WaitForShopState(true);
            ShopView reopened = FindSingleLoaded<ShopView>(true);
            Assert.That(
                reopened.transform.parent.gameObject,
                Is.SameAs(firstPopup));

            RequireButton(reopened.transform, "VisualRoot/CloseButton")
                .onClick.Invoke();
            yield return WaitForShopState(false);

            Task shutdownTask = bootstrap.ShutdownAsync().AsTask();
            yield return WaitForTask(shutdownTask, "application shutdown");
            shutdownTask.GetAwaiter().GetResult();
            Assert.That(FindLoaded<ShopView>(false), Is.Empty);
        }

        private static IEnumerator WaitForShopState(bool isActive)
        {
            float deadline = Time.realtimeSinceStartup + UiTimeoutSeconds;
            while (Time.realtimeSinceStartup < deadline)
            {
                ShopView[] values = FindLoaded<ShopView>(true);
                if (values.Length == 1 &&
                    values[0].gameObject.activeInHierarchy == isActive)
                {
                    yield break;
                }

                yield return null;
            }

            Assert.Fail(
                isActive
                    ? "Shop popup did not become active."
                    : "Shop popup did not become inactive.");
        }

        private static IEnumerator WaitForTask(Task task, string label)
        {
            float deadline =
                Time.realtimeSinceStartup + OperationTimeoutSeconds;
            while (!task.IsCompleted &&
                   Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }

            Assert.That(task.IsCompleted, Is.True, $"Timed out: {label}.");
        }

        private static Button RequireButton(Transform root, string path)
        {
            Transform target = root.Find(path);
            Assert.That(target, Is.Not.Null, $"Missing button '{path}'.");
            Button button = target.GetComponent<Button>();
            Assert.That(button, Is.Not.Null);
            return button;
        }

        private static UnityApplicationBootstrap FindLoadedBootstrap()
        {
            return FindLoaded<UnityApplicationBootstrap>(true)
                .SingleOrDefault();
        }

        private static UnityApplicationBootstrap
            FindRequiredLoadedBootstrap()
        {
            UnityApplicationBootstrap bootstrap = FindLoadedBootstrap();
            Assert.That(bootstrap, Is.Not.Null);
            return bootstrap;
        }

        private static T FindSingleLoaded<T>(bool includeInactive)
            where T : Component
        {
            T[] values = FindLoaded<T>(includeInactive);
            Assert.That(values, Has.Length.EqualTo(1));
            return values[0];
        }

        private static T[] FindLoaded<T>(bool includeInactive)
            where T : Component
        {
            return Resources.FindObjectsOfTypeAll<T>()
                .Where(value =>
                    value != null &&
                    value.gameObject.scene.IsValid() &&
                    value.gameObject.scene.isLoaded &&
                    (includeInactive || value.gameObject.activeInHierarchy))
                .ToArray();
        }
    }
}
