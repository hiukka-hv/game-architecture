using System;
using UnityArchitect.Core.Lifecycle;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Presentation
{
    /// <summary>
    /// Lets a page inside a screen carry its own <see cref="UnityUIScope"/>, such as the Shop popup's content shown in
    /// the Shop tab. List it as a participant of the screen's navigation lifecycle bridge: the screen initializes the
    /// page's scope, and the scope is entered only while the screen is entered and this page is shown, so the page's
    /// presenters (and their show tracking) run when the player opens the tab. Main thread only.
    /// </summary>
    [AddComponentMenu("Unity Architect/Presentation/Page Scope")]
    [DisallowMultipleComponent]
    public sealed class UnityUIPageScope : MonoBehaviour, IScopeLifecycleParticipant
    {
        [SerializeField]
        [Tooltip("The page's own UI scope, on this object or one of its children.")]
        private UnityUIScope scope;

        private bool _screenEntered;
        private bool _inside;

        public void Initialize(IServiceProvider serviceProvider)
        {
            if (scope == null)
            {
                throw new InvalidOperationException($"Page scope '{name}' has no UI scope assigned.");
            }

            scope.Initialize(serviceProvider);
        }

        public void Enter()
        {
            _screenEntered = true;
            Sync();
        }

        public void Exit()
        {
            _screenEntered = false;
            Sync();
        }

        public void Dispose()
        {
            _screenEntered = false;
            Sync();
        }

        private void OnEnable() => Sync();

        private void OnDisable() => Sync();

        private void Sync()
        {
            bool inside = _screenEntered && isActiveAndEnabled && scope != null && scope.IsInitialized;
            if (inside == _inside)
            {
                return;
            }

            _inside = inside;
            if (inside)
            {
                scope.Enter();
            }
            else
            {
                scope.Exit();
            }
        }
    }
}
