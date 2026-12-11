using System;
using System.Reflection;
using System.Runtime.ExceptionServices;
using NUnit.Framework;
using UnityEngine;
using UnityArchitect.Platforms.Unity.MVP;
using UnityArchitect.Platforms.Unity.Presentation;
using UnityArchitect.Platforms.Unity.Presentation.MVP;

namespace UnityArchitect.Platforms.Unity.UINavigation.Tests
{
    [TestFixture]
    [Timeout(5000)]
    public sealed class UINavigationPopupAuthoringServiceTests
    {
        private const string AuthoringServiceTypeName =
            "UnityArchitect.Platforms.Unity.UINavigation.Editor." +
            "UINavigationPopupAuthoringService, " +
            "UnityArchitect.Platforms.Unity.UINavigation.Editor";

        private const string AuthoringRequestTypeName =
            "UnityArchitect.Platforms.Unity.UINavigation.Editor." +
            "UINavigationPopupAuthoringRequest, " +
            "UnityArchitect.Platforms.Unity.UINavigation.Editor";

        [Test]
        public void CreatePopupRoot_WhenNavigationOnly_AddsScopeAndBridge()
        {
            GameObject root = CreatePopupRoot(0, null, null);

            try
            {
                Assert.That(
                    root.GetComponent<UnityUIScope>(),
                    Is.Not.Null);
                Assert.That(
                    root.GetComponent<
                        UnityUINavigationScopeLifecycleBridge>(),
                    Is.Not.Null);
                Transform view = root.transform.Find("View");
                Assert.That(view, Is.Not.Null);
                CanvasGroup group = view.GetComponent<CanvasGroup>();
                Assert.That(group, Is.Not.Null);
                Assert.That(group.alpha, Is.EqualTo(1f));
                Assert.That(group.interactable, Is.True);
                Assert.That(group.blocksRaycasts, Is.True);
                Assert.That(
                    view.Find("VisualRoot"),
                    Is.Not.Null);
                Assert.That(root.transform.Find("MvpScope"), Is.Null);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void CreatePopupRoot_WhenMvp_AddsUiScopeParticipant()
        {
            GameObject root = CreatePopupRoot(
                1,
                typeof(TestView),
                typeof(TestBinder));

            try
            {
                UnityUINavigationScopeLifecycleBridge bridge =
                    root.GetComponent<
                        UnityUINavigationScopeLifecycleBridge>();
                ViewRoot viewRoot =
                    root.GetComponentInChildren<ViewRoot>(true);
                UnityMvpUiScopeParticipant participant =
                    root.GetComponentInChildren<
                        UnityMvpUiScopeParticipant>(true);
                TestView view =
                    root.GetComponentInChildren<TestView>(true);
                TestBinder binder =
                    root.GetComponentInChildren<TestBinder>(true);
                Transform viewRootTransform =
                    root.transform.Find("View");
                Transform visual = viewRootTransform?.Find("VisualRoot");
                Transform mvpScope = root.transform.Find("MvpScope");
                Transform presenter = mvpScope?.Find("Presenter");
                FieldInfo participantsField =
                    typeof(UnityUINavigationScopeLifecycleBridge).GetField(
                        "participants",
                        BindingFlags.Instance | BindingFlags.NonPublic);
                MonoBehaviour[] participants =
                    participantsField?.GetValue(bridge) as MonoBehaviour[];

                Assert.That(root.GetComponent<UnityUIScope>(), Is.Not.Null);
                Assert.That(bridge, Is.Not.Null);
                Assert.That(viewRoot, Is.Not.Null);
                Assert.That(participant, Is.Not.Null);
                Assert.That(viewRootTransform, Is.Not.Null);
                Assert.That(visual, Is.Not.Null);
                Assert.That(mvpScope, Is.Not.Null);
                Assert.That(presenter, Is.Not.Null);
                Assert.That(
                    viewRoot.transform,
                    Is.SameAs(mvpScope));
                Assert.That(view.transform, Is.SameAs(viewRootTransform));
                Assert.That(binder.transform, Is.SameAs(presenter));
                Assert.That(
                    visual.GetComponents<MonoBehaviour>(),
                    Is.Empty);
                Assert.That(participant.ViewRoot, Is.SameAs(viewRoot));
                Assert.That(
                    participants,
                    Is.Empty);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static GameObject CreatePopupRoot(
            int mode,
            Type viewType,
            Type binderType)
        {
            Type serviceType = Type.GetType(
                AuthoringServiceTypeName,
                true);
            Type requestType = Type.GetType(
                AuthoringRequestTypeName,
                true);
            ConstructorInfo constructor = requestType.GetConstructors(
                BindingFlags.Instance |
                BindingFlags.Public |
                BindingFlags.NonPublic)[0];
            ParameterInfo[] parameters = constructor.GetParameters();
            object request = constructor.Invoke(
                new[]
                {
                    Enum.ToObject(parameters[0].ParameterType, mode),
                    null,
                    "TestPopup",
                    "test-popup",
                    "Assets/TestPopup.prefab",
                    "UI/Popups/TestPopup",
                    null,
                    typeof(UnityUINavigationPopup),
                    viewType,
                    binderType,
                    null,
                    Enum.ToObject(parameters[11].ParameterType, 0),
                    Enum.ToObject(parameters[12].ParameterType, 0)
                });
            MethodInfo createMethod = serviceType.GetMethod(
                "CreatePopupRoot",
                BindingFlags.Static | BindingFlags.NonPublic);

            Assert.That(createMethod, Is.Not.Null);

            try
            {
                return (GameObject)createMethod.Invoke(
                    null,
                    new[] { request });
            }
            catch (TargetInvocationException exception)
                when (exception.InnerException != null)
            {
                ExceptionDispatchInfo.Capture(
                    exception.InnerException).Throw();
                throw;
            }
        }

        private sealed class TestView :
            MonoBehaviour,
            IPresenterView
        {
        }

        private sealed class TestBinder : PresenterBinder
        {
            [SerializeField]
            private TestView view;

            protected override IPresenter CreatePresenter(
                IServiceProvider serviceProvider)
            {
                return new TestPresenter(view);
            }
        }

        private sealed class TestPresenter : Presenter<TestView>
        {
            public TestPresenter(TestView view)
                : base(view)
            {
            }
        }
    }
}
