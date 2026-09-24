using System;
using System.Threading;
using System.Threading.Tasks;
using UnityArchitect.Core.Diagnostics;
using UnityArchitect.Systems.Time;

namespace Game.Debugging
{
    internal sealed class TimeDebugPageProvider :
        IDebugPageProvider,
        IDisposable
    {
        private readonly DebugServiceAccessor _services;
        private readonly float _entryScale;
        private IGamePauseHandle _pauseHandle;
        private string _lastAction = "None";

        public string Id => "time";
        public string DisplayName => "Time";
        public int Order => 7;

        public TimeDebugPageProvider(
            DebugServiceAccessor services)
        {
            _services = services
                ?? throw new ArgumentNullException(nameof(services));
            _entryScale = GetGameClock().DesiredTimeScale;
        }

        public DebugPage CreatePage()
        {
            return new DebugPageBuilder(Id, DisplayName)
                .Header("Wall and Monotonic Clock")
                .Value("UTC", () => GetClock().UtcNow.ToString("O"))
                .Value(
                    "Unix Milliseconds",
                    () => GetClock().UnixTimeMilliseconds.ToString())
                .Value(
                    "Monotonic Elapsed",
                    () => $"{GetClock().Elapsed.TotalSeconds:0.000}s")
                .Header("Unity Game Time")
                .Value("Paused", () => GetGameClock().IsPaused.ToString())
                .Value(
                    "Actual Scale",
                    () => GetGameClock().TimeScale.ToString("0.###"))
                .Value(
                    "Resume Scale",
                    () => GetGameClock().DesiredTimeScale.ToString("0.###"))
                .Value(
                    "Delta",
                    () => GetGameClock().DeltaTime.ToString("0.000000"))
                .Value(
                    "Unscaled Delta",
                    () => GetGameClock().UnscaledDeltaTime.ToString("0.000000"))
                .Value(
                    "Fixed Delta",
                    () => GetGameClock().FixedDeltaTime.ToString("0.000000"))
                .Value("Last Action", () => _lastAction)
                .Slider(
                    "Resume Scale",
                    0.05f,
                    2f,
                    () => GetGameClock().DesiredTimeScale,
                    SetScale)
                .Button("Pause", PauseAsync)
                .Button("Resume", ResumeAsync)
                .Button("Set 0.25x", token => SetScaleAsync(0.25f, token))
                .Button("Set 1x", token => SetScaleAsync(1f, token))
                .Button("Set 2x", token => SetScaleAsync(2f, token))
                .Button(
                    $"Restore Entry Scale ({_entryScale:0.###}x)",
                    RestoreEntryScaleAsync,
                    true)
                .Build();
        }

        private Task PauseAsync(CancellationToken token)
        {
            token.ThrowIfCancellationRequested();

            if (_pauseHandle == null || !_pauseHandle.IsActive)
            {
                _pauseHandle = GetGameClock().AcquirePause();
            }

            _lastAction = "Paused";
            return Task.CompletedTask;
        }

        private Task ResumeAsync(CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            ReleasePause();

            IGameClock clock = GetGameClock();
            _lastAction = clock.IsPaused
                ? $"Debug pause released; waiting at " +
                  $"{clock.DesiredTimeScale:0.###}x"
                : $"Resumed at {clock.TimeScale:0.###}x";
            return Task.CompletedTask;
        }

        private Task SetScaleAsync(
            float value,
            CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            SetScale(value);
            return Task.CompletedTask;
        }

        private void SetScale(float value)
        {
            IGameClock clock = GetGameClock();
            clock.SetTimeScale(value);
            _lastAction = clock.IsPaused
                ? $"Resume scale set to {value:0.###}x"
                : $"Scale set to {value:0.###}x";
        }

        private Task RestoreEntryScaleAsync(CancellationToken token)
        {
            token.ThrowIfCancellationRequested();

            IGameClock clock = GetGameClock();
            clock.SetTimeScale(_entryScale);
            ReleasePause();
            _lastAction = clock.IsPaused
                ? $"Entry scale restored; waiting at {_entryScale:0.###}x"
                : $"Entry scale restored to {_entryScale:0.###}x";
            return Task.CompletedTask;
        }

        public void Dispose()
        {
            ReleasePause();
        }

        private void ReleasePause()
        {
            _pauseHandle?.Dispose();
            _pauseHandle = null;
        }

        private IClock GetClock()
        {
            return _services.GetApplication<IClock>();
        }

        private IGameClock GetGameClock()
        {
            return _services.GetApplication<IGameClock>();
        }
    }
}
