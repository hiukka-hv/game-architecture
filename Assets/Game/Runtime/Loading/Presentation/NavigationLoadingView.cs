using System;
using System.Threading;
using Cysharp.Threading.Tasks;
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

        private CancellationTokenSource _rotationCancellation;

        public RectTransform IndicatorTransform => indicatorTransform;

        public float RotationSpeed => rotationSpeed;

        protected override void OnShown()
        {
            CancelRotation();

            if (indicatorTransform == null)
            {
                throw new InvalidOperationException(
                    "Navigation loading indicator transform is not assigned.");
            }

            if (float.IsNaN(rotationSpeed) ||
                float.IsInfinity(rotationSpeed) ||
                rotationSpeed < 0f)
            {
                throw new InvalidOperationException(
                    "Navigation loading rotation speed must be a finite, " +
                    "non-negative value.");
            }

            if (rotationSpeed <= 0f)
            {
                return;
            }

            _rotationCancellation =
                CancellationTokenSource.CreateLinkedTokenSource(
                    this.GetCancellationTokenOnDestroy());

            RotateIndicatorAsync(_rotationCancellation.Token).Forget();
        }

        protected override void OnHidden()
        {
            CancelRotation();
        }

        private async UniTaskVoid RotateIndicatorAsync(
            CancellationToken cancellationToken)
        {
            try
            {
                while (true)
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    indicatorTransform.Rotate(
                        0f,
                        0f,
                        -rotationSpeed * Time.unscaledDeltaTime);

                    await UniTask.Yield(
                        PlayerLoopTiming.Update,
                        cancellationToken);
                }
            }
            catch (OperationCanceledException)
            {
            }
        }

        private void CancelRotation()
        {
            if (_rotationCancellation == null)
            {
                return;
            }

            _rotationCancellation.Cancel();
            _rotationCancellation.Dispose();
            _rotationCancellation = null;
        }

        private void OnDestroy()
        {
            CancelRotation();
        }
    }
}
