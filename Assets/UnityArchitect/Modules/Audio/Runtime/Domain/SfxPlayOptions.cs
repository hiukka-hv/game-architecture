namespace UnityArchitect.Systems.Audio
{
    /// <summary>Options for playing a sound effect.</summary>
    public sealed class SfxPlayOptions
    {
        public float Volume { get; }

        public SfxPlayOptions(float volume = 1f)
        {
            AudioOptionValidation.ValidateVolume(volume);
            Volume = volume;
        }
    }
}
