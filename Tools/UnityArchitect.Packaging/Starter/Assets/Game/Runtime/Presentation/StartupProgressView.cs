using System;
using UnityEngine;
using UnityEngine.UI;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.GameFlow;
using UnityArchitect.Platforms.Unity.Bootstrap;

namespace Game.Presentation
{
    public sealed class StartupProgressView : MonoBehaviour, IUnityApplicationConsumer
    {
        [SerializeField]
        private Text label;

        private IGameFlowProgress _progress;

        public void Initialize(IServiceProvider serviceProvider)
        {
            if (label == null)
            {
                throw new InvalidOperationException("Assign the startup progress label.");
            }

            Unsubscribe();
            _progress = serviceProvider.GetRequiredService<IGameFlowProgress>();
            _progress.Changed += Render;
            Render();
        }

        private void Render()
        {
            GameFlowDisplayProgressSnapshot snapshot = _progress.GetDisplaySnapshot();
            label.text = Application.productName + "\n" + snapshot.OverallProgress.ToString("P0");
        }

        private void OnDestroy()
        {
            Unsubscribe();
        }

        private void Unsubscribe()
        {
            if (_progress != null)
            {
                _progress.Changed -= Render;
                _progress = null;
            }
        }
    }
}
