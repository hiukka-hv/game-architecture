using System;
using System.Collections.Generic;
using Game.Debugging;
using UnityArchitect.Systems.PlayerProgress;
using UnityArchitect.Systems.Save;

namespace Game.Persistent
{
    // One typed declaration also supplies the Diagnostics editor. No per-section adapter classes.
    internal sealed class GamePlayerProgressCatalog
    {
        private readonly List<Func<PlayerProgressSnapshot, string>> _validators =
            new List<Func<PlayerProgressSnapshot, string>>();
        private readonly List<Func<GamePlayerProgressService, PlayerProgressSession, IDebugDataEditor>>
            _editors = new List<Func<GamePlayerProgressService, PlayerProgressSession, IDebugDataEditor>>();

        public GamePlayerProgressCatalog(ISaveSerializer serializer, int maximumPayloadBytes)
            : this(serializer, maximumPayloadBytes, PlayerProgressStorageConfig.DefaultMaximumEnvelopeBytes)
        {
        }

        public GamePlayerProgressCatalog(ISaveSerializer serializer, int maximumPayloadBytes, int maximumEnvelopeBytes)
        {
            if (maximumEnvelopeBytes < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(maximumEnvelopeBytes));
            }
            MaximumEnvelopeBytes = maximumEnvelopeBytes;
            Registry = new PlayerProgressRegistry(serializer, maximumPayloadBytes, Validate);
        }

        internal PlayerProgressRegistry Registry { get; }
        internal int MaximumEnvelopeBytes { get; }

        public void Register<TData>(PlayerProgressDataDefinition<TData> definition, bool editable = true)
            where TData : class
        {
            Registry.Register(definition);
            _editors.Add((owner, session) =>
                new PlayerProgressDebugDataEditor<TData>(owner, session, definition, editable));
        }

        public void AddValidation(Func<PlayerProgressSnapshot, string> validate)
        {
            if (Registry.IsSealed)
            {
                throw new InvalidOperationException("Progress registration is sealed.");
            }
            _validators.Add(validate ?? throw new ArgumentNullException(nameof(validate)));
        }

        internal IDebugDataEditor[] CreateEditors(GamePlayerProgressService owner, PlayerProgressSession session)
        {
            IDebugDataEditor[] editors = new IDebugDataEditor[_editors.Count];
            for (int index = 0; index < editors.Length; index++)
            {
                editors[index] = _editors[index](owner, session);
            }
            return editors;
        }

        private string Validate(PlayerProgressSnapshot snapshot)
        {
            foreach (Func<PlayerProgressSnapshot, string> validate in _validators)
            {
                string error = validate(snapshot);
                if (!string.IsNullOrEmpty(error))
                {
                    return error;
                }
            }
            return null;
        }
    }
}
