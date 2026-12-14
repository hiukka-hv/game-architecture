namespace UnityArchitect.Core.Application
{
    /// <summary>Checks one part of the application composition after it is built, before startup.</summary>
    /// <remarks>Implementations throw when the composition is invalid. Bootstrap runs every registered validator once.</remarks>
    public interface IApplicationCompositionValidator
    {
        /// <summary>Throws when the composition is invalid.</summary>
        void Validate();
    }
}
