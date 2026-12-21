using System.ComponentModel.Design;
using NUnit.Framework;
using UnityArchitect.Platforms.Unity.Presentation;
using UnityEditor;
using UnityEngine;

namespace UnityArchitect.Systems.Presentation.Tests
{
    public sealed class UnityUIPageScopeTests
    {
        private GameObject _page;

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_page);
        }

        [Test]
        public void Enter_EntersThePageScopeWhileThePageIsShown()
        {
            (UnityUIPageScope page, UnityUIScope scope) = Page();

            page.Enter();
            Assert.That(scope.IsEntered, Is.True);

            page.Exit();
            Assert.That(scope.IsEntered, Is.False);
        }

        [Test]
        public void Enter_LeavesTheScopeOutWhileThePageIsHidden()
        {
            (UnityUIPageScope page, UnityUIScope scope) = Page();
            _page.SetActive(false);

            page.Enter();

            Assert.That(scope.IsInitialized, Is.True);
            Assert.That(scope.IsEntered, Is.False);
        }

        private (UnityUIPageScope, UnityUIScope) Page()
        {
            _page = new GameObject("ShopPage");
            UnityUIScope scope = _page.AddComponent<UnityUIScope>();
            UnityUIPageScope page = _page.AddComponent<UnityUIPageScope>();
            var serialized = new SerializedObject(page);
            serialized.FindProperty("scope").objectReferenceValue = scope;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            page.Initialize(new ServiceContainer());
            return (page, scope);
        }
    }
}
