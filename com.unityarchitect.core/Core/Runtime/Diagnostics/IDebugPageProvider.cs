namespace UnityArchitect.Core.Diagnostics
{
    /// <summary>Contributes one page to the runtime debug hub; pages are listed by <see cref="Order"/>.</summary>
    public interface IDebugPageProvider
    {
        string Id { get; }

        string DisplayName { get; }

        int Order { get; }

        DebugPage CreatePage();
    }
}
