using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

namespace UnityArchitect.Platforms.Unity.Advertising
{
    [AddComponentMenu(
        "Unity Architect/Advertising/Native Ad Visibility Relay")]
    [DisallowMultipleComponent]
    public sealed class UnityAdvertisingNativeVisibilityRelay : UIBehaviour
    {
        private readonly List<CanvasGroup> _groups =
            new List<CanvasGroup>(4);
        private UnityAdvertisingNativeView _view;

        internal void Bind(UnityAdvertisingNativeView view)
        {
            _view = view;
            NotifyOwnerState();
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            NotifyOwnerState();
        }

        protected override void OnDisable()
        {
            _view?.SetOwnerAvailable(false);
            base.OnDisable();
        }

        protected override void OnCanvasGroupChanged()
        {
            base.OnCanvasGroupChanged();
            NotifyOwnerState();
        }

        protected override void OnTransformParentChanged()
        {
            base.OnTransformParentChanged();
            NotifyOwnerState();
        }

        private void NotifyOwnerState()
        {
            _view?.SetOwnerAvailable(
                isActiveAndEnabled && AreParentGroupsAvailable());
        }

        private bool AreParentGroupsAvailable()
        {
            Transform current = transform;

            while (current != null)
            {
                current.GetComponents(_groups);
                bool ignoreParents = false;

                for (int index = 0; index < _groups.Count; index++)
                {
                    CanvasGroup group = _groups[index];

                    if (group == null || !group.isActiveAndEnabled)
                    {
                        continue;
                    }

                    if (group.alpha <= 0.001f ||
                        !group.interactable ||
                        !group.blocksRaycasts)
                    {
                        return false;
                    }

                    ignoreParents |= group.ignoreParentGroups;
                }

                if (ignoreParents)
                {
                    break;
                }

                current = current.parent;
            }

            return true;
        }
    }
}
