namespace UnityArchitect.Systems.Audio
{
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
