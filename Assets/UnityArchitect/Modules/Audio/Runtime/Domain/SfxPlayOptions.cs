namespace UnityArchitect.Systems.Audio
{
    /// <summary>Options for playing a sound effect.</summary>
    public sealed class SfxPlayOptions
    {
        public float Volume { get; }

        public float Pitch { get; }

        public SfxPlayOptions(float volume = 1f, float pitch = 1f)
        {
            AudioOptionValidation.ValidateVolume(volume);
            AudioOptionValidation.ValidatePitch(pitch);
            Volume = volume;
            Pitch = pitch;
        }
    }
}
