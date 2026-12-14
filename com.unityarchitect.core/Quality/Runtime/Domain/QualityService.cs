using System;
using System.Collections.Generic;

namespace UnityArchitect.Systems.Quality
{
    internal sealed class QualityService : IQualityService
    {
        private readonly IQualityProvider _provider;

        public string DefaultPresetId => _provider.DefaultPresetId;
        public string CurrentPresetId => _provider.CurrentPresetId;
        public IReadOnlyList<QualityPreset> Presets => _provider.Presets;

        public QualityService(IQualityProvider provider)
        {
            _provider = provider
                ?? throw new ArgumentNullException(nameof(provider));
        }

        public QualityApplyResult TryApply(string presetId)
        {
            string validPresetId =
                QualityPresetIdValidator.Normalize(presetId);
            return _provider.TryApply(validPresetId);
        }
    }
}
