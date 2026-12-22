using System;
using UnityEngine;

namespace Game.Gameplay
{
    [DisallowMultipleComponent]
    public sealed class GameplayView : MonoBehaviour, IGameplayView
    {
        [SerializeField]
        private RectTransform contentRoot;

        public Transform ContentRoot
        {
            get
            {
                if (contentRoot == null)
                {
                    throw new InvalidOperationException(
                        $"Gameplay view '{name}' content root is not assigned.");
                }

                return contentRoot;
            }
        }

        public void ValidateConfiguration()
        {
            _ = ContentRoot;
        }
    }
}
