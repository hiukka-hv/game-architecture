using System;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Systems.Audio;

namespace UnityArchitect.Platforms.Unity.Audio.Tests
{
    public sealed class AudioDomainTests
    {
        private IServiceScope _scope;
        private FakeAudioBackend _backend;
        private IAudioService _audio;

        [SetUp]
        public void SetUp()
        {
            _backend = new FakeAudioBackend();
            ServiceCollection services = new ServiceCollection();
            services.AddSingleton<IAudioBackend>(_backend);
            services.AddAudioServices();
            _scope = services.BuildScope(new EmptyProvider());
            _audio = _scope.GetRequiredService<IAudioService>();
        }

        [TearDown]
        public void TearDown()
        {
            _scope?.Dispose();
        }

        [Test]
        public void Music_DefaultOptions_AreReused()
        {
            _audio.PlayMusicAsync("music");
            MusicPlayOptions options = _backend.MusicOptions;
            Assert.AreEqual(1f, options.Volume);
            Assert.AreEqual(0f, options.FadeDuration);
            Assert.IsTrue(options.Loop);
            _audio.PlayMusicAsync("other");
            Assert.AreSame(options, _backend.MusicOptions);
        }

        [Test]
        public void Sfx_DefaultOptions_AreReused()
        {
            _audio.PlaySfxAsync("sfx");
            SfxPlayOptions options = _backend.SfxOptions;
            Assert.AreEqual(1f, options.Volume);
            _audio.PlaySfxAsync("other");
            Assert.AreSame(options, _backend.SfxOptions);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void Music_ForwardsKeyOptionsTokenAndTask(bool canceled)
        {
            using (CancellationTokenSource source = new CancellationTokenSource())
            {
                if (canceled)
                {
                    source.Cancel();
                }

                MusicPlayOptions options = new MusicPlayOptions(0.4f, 0.7f, false);
                TaskCompletionSource<bool> completion = new TaskCompletionSource<bool>();
                _backend.Result = completion.Task;
                Assert.AreSame(completion.Task, _audio.PlayMusicAsync(" music/key ", options, source.Token));
                Assert.AreEqual(" music/key ", _backend.Key);
                Assert.AreSame(options, _backend.MusicOptions);
                Assert.AreEqual(source.Token, _backend.Token);
                Assert.AreEqual(1, _backend.Calls);
                completion.SetResult(true);
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void Sfx_ForwardsKeyOptionsTokenAndTask(bool canceled)
        {
            using (CancellationTokenSource source = new CancellationTokenSource())
            {
                if (canceled)
                {
                    source.Cancel();
                }

                SfxPlayOptions options = new SfxPlayOptions(0.3f);
                TaskCompletionSource<bool> completion = new TaskCompletionSource<bool>();
                _backend.Result = completion.Task;
                Assert.AreSame(completion.Task, _audio.PlaySfxAsync(" sfx/key ", options, source.Token));
                Assert.AreEqual(" sfx/key ", _backend.Key);
                Assert.AreSame(options, _backend.SfxOptions);
                Assert.AreEqual(source.Token, _backend.Token);
                Assert.AreEqual(1, _backend.Calls);
                completion.SetResult(true);
            }
        }

        [TestCase(0f, false)]
        [TestCase(0.5f, true)]
        [TestCase(float.MaxValue, false)]
        public void Stop_ForwardsFadeTokenAndTask(float fade, bool canceled)
        {
            using (CancellationTokenSource source = new CancellationTokenSource())
            {
                if (canceled)
                {
                    source.Cancel();
                }

                TaskCompletionSource<bool> completion = new TaskCompletionSource<bool>();
                _backend.Result = completion.Task;
                Assert.AreSame(completion.Task, _audio.StopMusicAsync(fade, source.Token));
                Assert.AreEqual(fade, _backend.FadeDuration);
                Assert.AreEqual(source.Token, _backend.Token);
                Assert.AreEqual(1, _backend.Calls);
                completion.SetResult(true);
            }
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase(" \t\r\n")]
        public void Playback_InvalidKey_ThrowsBeforeBackend(string key)
        {
            Assert.AreEqual("key", Assert.Throws<ArgumentException>(() => _audio.PlayMusicAsync(key)).ParamName);
            Assert.AreEqual("key", Assert.Throws<ArgumentException>(() => _audio.PlaySfxAsync(key)).ParamName);
            Assert.AreEqual(0, _backend.Calls);
        }

        [TestCase(0f)]
        [TestCase(1f)]
        public void Volume_Boundaries_AreAccepted(float volume)
        {
            Assert.AreEqual(volume, new MusicPlayOptions(volume).Volume);
            Assert.AreEqual(volume, new SfxPlayOptions(volume).Volume);
            _audio.SetVolume(AudioChannel.Music, volume);
            Assert.AreEqual(volume, _backend.Volume);
            Assert.AreEqual(AudioChannel.Music, _backend.Channel);
            Assert.AreEqual(1, _backend.Calls);
        }

        [TestCase(0.5f)]
        [TestCase(3f)]
        public void SfxPitch_ValidValue_IsKept(float pitch)
        {
            Assert.AreEqual(1f, new SfxPlayOptions(0.5f).Pitch);
            Assert.AreEqual(pitch, new SfxPlayOptions(pitch: pitch).Pitch);
        }

        [TestCase(0f)]
        [TestCase(-1f)]
        [TestCase(3.1f)]
        [TestCase(float.NaN)]
        [TestCase(float.PositiveInfinity)]
        public void SfxPitch_InvalidValue_Throws(float pitch)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new SfxPlayOptions(pitch: pitch));
        }

        [TestCase(-0.1f)]
        [TestCase(1.1f)]
        [TestCase(float.NaN)]
        [TestCase(float.PositiveInfinity)]
        [TestCase(float.NegativeInfinity)]
        public void Volume_InvalidValue_UsesSameContract(float volume)
        {
            ArgumentOutOfRangeException music = Assert.Throws<ArgumentOutOfRangeException>(() => new MusicPlayOptions(volume));
            ArgumentOutOfRangeException sfx = Assert.Throws<ArgumentOutOfRangeException>(() => new SfxPlayOptions(volume));
            ArgumentOutOfRangeException service = Assert.Throws<ArgumentOutOfRangeException>(() => _audio.SetVolume(AudioChannel.Master, volume));
            Assert.AreEqual("volume", service.ParamName);
            Assert.AreEqual(volume, service.ActualValue);
            Assert.AreEqual(music.Message, service.Message);
            Assert.AreEqual(sfx.Message, service.Message);
            Assert.AreEqual(0, _backend.Calls);
        }

        [TestCase(0f)]
        [TestCase(0.5f)]
        [TestCase(float.MaxValue)]
        public void MusicOptions_ValidFade_IsPreserved(float fade)
        {
            MusicPlayOptions options = new MusicPlayOptions(0.5f, fade, false);
            Assert.AreEqual(0.5f, options.Volume);
            Assert.AreEqual(fade, options.FadeDuration);
            Assert.IsFalse(options.Loop);
        }

        [TestCase(-0.1f)]
        [TestCase(float.NaN)]
        [TestCase(float.PositiveInfinity)]
        [TestCase(float.NegativeInfinity)]
        public void Fade_InvalidValue_UsesSameContract(float fade)
        {
            ArgumentOutOfRangeException options = Assert.Throws<ArgumentOutOfRangeException>(() => new MusicPlayOptions(1f, fade));
            ArgumentOutOfRangeException service = Assert.Throws<ArgumentOutOfRangeException>(() => _audio.StopMusicAsync(fade));
            Assert.AreEqual("fadeDuration", service.ParamName);
            Assert.AreEqual(fade, service.ActualValue);
            Assert.AreEqual(options.Message, service.Message);
            Assert.AreEqual(0, _backend.Calls);
        }

        [TestCase(-1)]
        [TestCase(3)]
        public void InvalidChannel_IsRejectedBeforeVolume(int value)
        {
            AudioChannel channel = (AudioChannel)value;
            Assert.AreEqual("channel", Assert.Throws<ArgumentOutOfRangeException>(() => _audio.GetVolume(channel)).ParamName);
            Assert.AreEqual("channel", Assert.Throws<ArgumentOutOfRangeException>(() => _audio.SetVolume(channel, float.NaN)).ParamName);
            Assert.AreEqual("channel", Assert.Throws<ArgumentOutOfRangeException>(() => _audio.IsMuted(channel)).ParamName);
            Assert.AreEqual("channel", Assert.Throws<ArgumentOutOfRangeException>(() => _audio.SetMuted(channel, true)).ParamName);
            Assert.AreEqual(0, _backend.Calls);
        }

        [Test]
        public void MusicOptions_InvalidVolumeAndFade_ValidatesVolumeFirst()
        {
            Assert.AreEqual("volume", Assert.Throws<ArgumentOutOfRangeException>(() => new MusicPlayOptions(float.NaN, -1f)).ParamName);
        }

        [TestCase(AudioChannel.Master, 0)]
        [TestCase(AudioChannel.Music, 1)]
        [TestCase(AudioChannel.Sfx, 2)]
        public void Channel_NumericValueAndSettingsForwarding(AudioChannel channel, int value)
        {
            Assert.AreEqual(value, (int)channel);
            _audio.SetVolume(channel, 0.25f);
            Assert.AreEqual(channel, _backend.Channel);
            Assert.AreEqual(0.25f, _backend.Volume);
            Assert.AreEqual(0.25f, _audio.GetVolume(channel));
            Assert.AreEqual(channel, _backend.Channel);
            _audio.SetMuted(channel, true);
            Assert.IsTrue(_backend.Muted);
            Assert.AreEqual(channel, _backend.Channel);
            Assert.IsTrue(_audio.IsMuted(channel));
            Assert.AreEqual(channel, _backend.Channel);
            _audio.SetMuted(channel, false);
            Assert.IsFalse(_audio.IsMuted(channel));
            Assert.AreEqual(6, _backend.Calls);
        }

        [Test]
        public void Stop_DefaultFadeAndToken_AreForwarded()
        {
            Assert.AreSame(_backend.Result, _audio.StopMusicAsync());
            Assert.AreEqual(0f, _backend.FadeDuration);
            Assert.AreEqual(default(CancellationToken), _backend.Token);
        }

        [TestCase("music")]
        [TestCase("sfx")]
        [TestCase("stop")]
        public void Playback_BackendSynchronousException_IsPreserved(string operation)
        {
            InvalidOperationException failure = new InvalidOperationException("Backend failure");
            _backend.Failure = failure;
            Assert.AreSame(failure, Assert.Throws<InvalidOperationException>(() => InvokePlayback(operation)));
            Assert.AreEqual(1, _backend.Calls);
        }

        [TestCase("music")]
        [TestCase("sfx")]
        [TestCase("stop")]
        public async Task Playback_BackendFaultedTask_IsPreserved(string operation)
        {
            InvalidOperationException failure = new InvalidOperationException("Backend failure");
            _backend.Result = Task.FromException(failure);
            Task task = InvokePlayback(operation);
            Assert.AreSame(_backend.Result, task);
            Exception observed = null;
            try
            {
                await task;
            }
            catch (Exception exception)
            {
                observed = exception;
            }

            Assert.AreSame(failure, observed);
            Assert.AreEqual(1, _backend.Calls);
        }

        [TestCase("music")]
        [TestCase("sfx")]
        [TestCase("stop")]
        public void Playback_BackendCanceledTask_IsPreserved(string operation)
        {
            using (CancellationTokenSource source = new CancellationTokenSource())
            {
                source.Cancel();
                _backend.Result = Task.FromCanceled(source.Token);
                Task task = InvokePlayback(operation);
                Assert.AreSame(_backend.Result, task);
                Assert.IsTrue(task.IsCanceled);
                Assert.AreEqual(1, _backend.Calls);
            }
        }

        private Task InvokePlayback(string operation)
        {
            switch (operation)
            {
                case "music":
                    return _audio.PlayMusicAsync("music");
                case "sfx":
                    return _audio.PlaySfxAsync("sfx");
                case "stop":
                    return _audio.StopMusicAsync();
                default:
                    throw new ArgumentOutOfRangeException(nameof(operation));
            }
        }

        private sealed class EmptyProvider : IServiceProvider
        {
            public object GetService(Type serviceType) => null;
        }

        private sealed class FakeAudioBackend : IAudioBackend
        {
            public int Calls { get; private set; }
            public string Key { get; private set; }
            public MusicPlayOptions MusicOptions { get; private set; }
            public SfxPlayOptions SfxOptions { get; private set; }
            public CancellationToken Token { get; private set; }
            public float FadeDuration { get; private set; }
            public AudioChannel Channel { get; private set; }
            public float Volume { get; private set; }
            public bool Muted { get; private set; }
            public Task Result { get; set; } = Task.CompletedTask;
            public Exception Failure { get; set; }
            public string CurrentMusicKey { get; set; }

            public Task PlayMusicAsync(string key, MusicPlayOptions options, CancellationToken cancellationToken = default)
            {
                Calls++;
                Key = key;
                MusicOptions = options;
                Token = cancellationToken;
                return GetPlaybackResult();
            }

            public Task StopMusicAsync(float fadeDuration, CancellationToken cancellationToken = default)
            {
                Calls++;
                FadeDuration = fadeDuration;
                Token = cancellationToken;
                return GetPlaybackResult();
            }

            public Task StopMusicAsync(string key, float fadeDuration, CancellationToken cancellationToken = default)
            {
                Key = key;
                return StopMusicAsync(fadeDuration, cancellationToken);
            }

            public Task PlaySfxAsync(string key, SfxPlayOptions options, CancellationToken cancellationToken = default)
            {
                Calls++;
                Key = key;
                SfxOptions = options;
                Token = cancellationToken;
                return GetPlaybackResult();
            }

            public float GetVolume(AudioChannel channel)
            {
                Calls++;
                Channel = channel;
                return Volume;
            }

            public void SetVolume(AudioChannel channel, float volume)
            {
                Calls++;
                Channel = channel;
                Volume = volume;
            }

            public bool IsMuted(AudioChannel channel)
            {
                Calls++;
                Channel = channel;
                return Muted;
            }

            public void SetMuted(AudioChannel channel, bool muted)
            {
                Calls++;
                Channel = channel;
                Muted = muted;
            }

            private Task GetPlaybackResult()
            {
                if (Failure != null)
                {
                    throw Failure;
                }

                return Result;
            }
        }
    }
}
