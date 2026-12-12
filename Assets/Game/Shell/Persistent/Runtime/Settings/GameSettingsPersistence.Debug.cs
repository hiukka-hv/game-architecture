using System;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Game.Debugging;
using Game.Settings;
using UnityArchitect.Platforms.Unity.Lifecycle;
using UnityArchitect.Platforms.Unity.Scene;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.Save;

namespace Game.Persistent
{
    internal sealed partial class GameSettingsPersistence
    {
        private void RegisterDebugData()
        {
            if (_debugRegistry == null || _debugEditor != null || _debugStopped || _stopping)
            {
                return;
            }
            IDebugDataEditor editor = new RuntimeDebugDataEditor<GameSettingsData>(
                SaveKey, ReadDebugDataAsync, WriteDebugDataAsync, () => DebugCapabilities);
            _debugRegistry.Register(editor);
            _debugEditor = editor;
        }

        internal async Task<DebugDataSnapshot> ReadDebugDataAsync(CancellationToken cancellationToken)
        {
            using (Operation operation = AcquireOperation(cancellationToken))
            {
                await _operationGate.WaitAsync(operation.Token);
                try
                {
                    operation.Token.ThrowIfCancellationRequested();
                    ThrowIfDisposed();
                    return CreateDebugSnapshot();
                }
                finally
                {
                    _operationGate.Release();
                }
            }
        }

        internal async Task<DebugDataApplyResult> WriteDebugDataAsync(
            DebugDataSnapshot baseline, GameSettingsData data, bool persist, CancellationToken cancellationToken)
        {
            using (Operation operation = AcquireOperation(cancellationToken))
            {
                await _operationGate.WaitAsync(operation.Token);
                try
                {
                    operation.Token.ThrowIfCancellationRequested();
                    ThrowIfDisposed();
                    DebugDataCapabilities required = DebugDataCapabilities.Apply |
                        (persist ? DebugDataCapabilities.Save : DebugDataCapabilities.ReadOnly);
                    if ((DebugCapabilities & required) != required)
                    {
                        throw new InvalidOperationException("Settings are not ready for this operation.");
                    }
                    baseline.RequireCurrent(CreateDebugSnapshot());
                    if (data == null)
                    {
                        throw new ArgumentNullException(nameof(data));
                    }
                    ValidateDebugVolume(data.MasterVolume);
                    ValidateDebugVolume(data.MusicVolume);
                    ValidateDebugVolume(data.SoundVolume);
                    GameSettingsValueValidator.NormalizeLanguageCode(data.LanguageCode);
                    GameSettingsValueValidator.NormalizeQualityPresetId(data.QualityPresetId);
                    operation.Token.ThrowIfCancellationRequested();
                    // Synchronous validation + publication on the owning Unity thread; no await gap.
                    _settings.Apply(data);
                    _debugRevision++;
                    if (persist)
                    {
                        CancelDebounce();
                        lock (_stateGate)
                        {
                            _dirty = true;
                            _revision++;
                        }
                        try
                        {
                            // Already owns the gate: never call SaveNowAsync / FlushAsync recursively.
                            await FlushCoreAsync(operation.Token);
                        }
                        catch (Exception exception)
                        {
                            return new DebugDataApplyResult(
                                CreateDebugSnapshot(), true, true, null, exception.Message);
                        }
                    }
                    return DebugDataApplyResult.Applied(CreateDebugSnapshot(), persist);
                }
                finally
                {
                    _operationGate.Release();
                }
            }
        }

        private DebugDataSnapshot CreateDebugSnapshot()
        {
            return new DebugDataSnapshot(this, _debugRevision, new DebugDataDocument(_settings.CreateData()),
                _profile?.Context ?? this, _profile == null ? "Application settings" : "Active player settings");
        }

        private static void ValidateDebugVolume(float value)
        {
            if (GameSettingsValueValidator.NormalizeVolume(value) != value)
            {
                throw new ArgumentException("Volume must be between 0 and 1.");
            }
        }
    }
}
