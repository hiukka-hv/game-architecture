namespace UnityArchitect.Core.Diagnostics
{
    public interface IDebugPageProvider
    {
        string Id { get; }

        string DisplayName { get; }

        int Order { get; }

        DebugPage CreatePage();
    }
}
