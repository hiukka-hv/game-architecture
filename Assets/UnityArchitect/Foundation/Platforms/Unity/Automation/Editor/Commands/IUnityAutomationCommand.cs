namespace UnityArchitect.Platforms.Unity.Automation.Editor
{
    /// <summary>
    /// An Editor operation an agent may run through <c>unity_automation.py command</c>. A command is a top-level
    /// class (nested types are ignored, so tests can declare fakes); the bridge creates it with its public
    /// parameterless constructor and calls <see cref="Execute"/> on the main thread after the request's
    /// source compiled. A command validates its arguments and the project rules it owns before writing anything, leaves
    /// nothing half written when it fails, and reports each rule it checked in its output.
    /// </summary>
    public interface IUnityAutomationCommand
    {
        /// <summary>Lowercase dotted name, unique in the project, such as <c>prefab.render</c>.</summary>
        string Name { get; }

        /// <summary>Runs the command with its JSON arguments; throws only for a defect in the command itself.</summary>
        UnityAutomationCommandResult Execute(string argumentsJson);
    }
}
