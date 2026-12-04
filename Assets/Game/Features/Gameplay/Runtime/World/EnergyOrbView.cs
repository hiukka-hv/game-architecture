using System;
using UnityEngine;

namespace Game.Gameplay
{
    [DisallowMultipleComponent]
    public sealed class EnergyOrbView : MonoBehaviour
    {
        [SerializeField]
        private RectTransform body;

        public RectTransform Body
        {
            get
            {
                if (body == null)
                {
                    throw new InvalidOperationException(
                        $"Energy orb '{name}' body is not assigned.");
                }

                return body;
            }
        }

        public void ValidateConfiguration()
        {
            _ = Body;
        }

        internal void PlaceAt(Vector2 anchoredPosition)
        {
            Body.anchoredPosition = anchoredPosition;
        }
    }
}
