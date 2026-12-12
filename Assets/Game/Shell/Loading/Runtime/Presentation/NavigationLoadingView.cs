using System;
using UnityEngine;

namespace Game.Loading
{
    public sealed class NavigationLoadingView : LoadingView
    {
        [SerializeField]
        private RectTransform indicatorTransform;

        [Min(0f)]
        [SerializeField]
        private float rotationSpeed = 180f;

        private bool _rotationEnabled;

        public RectTransform IndicatorTransform => indicatorTransform;
        public float RotationSpeed => rotationSpeed;

        protected override void OnShown()
        {
            _rotationEnabled = false;
            if (indicatorTransform == null)
            {
                throw new InvalidOperationException("Navigation loading indicator transform is not assigned.");
            }

            if (float.IsNaN(rotationSpeed) || float.IsInfinity(rotationSpeed) || rotationSpeed < 0f)
            {
                throw new InvalidOperationException("Navigation loading rotation speed must be a finite, non-negative value.");
            }

            _rotationEnabled = rotationSpeed > 0f;
        }

        protected override void OnHidden()
        {
            _rotationEnabled = false;
        }

        private void Update()
        {
            if (!_rotationEnabled || !isActiveAndEnabled || indicatorTransform == null)
            {
                return;
            }

            indicatorTransform.Rotate(0f, 0f, -rotationSpeed * Time.unscaledDeltaTime);
        }
    }
}
