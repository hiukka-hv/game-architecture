using System;

namespace UnityArchitect.Platforms.Unity.MVP
{
    public interface IPresenter : IDisposable
    {
        bool IsInitialized { get; }

        bool IsActive { get; }

        bool IsDisposed { get; }

        void Initialize();

        void Activate();

        void Deactivate();
    }
}