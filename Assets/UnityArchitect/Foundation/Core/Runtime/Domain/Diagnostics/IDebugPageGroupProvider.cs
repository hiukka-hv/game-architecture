namespace UnityArchitect.Core.Diagnostics
{
    /// <summary>Optional on a page provider: places its page in a group other than the default.</summary>
    public interface IDebugPageGroupProvider
    {
        DebugPageGroup Group { get; }
    }
}
