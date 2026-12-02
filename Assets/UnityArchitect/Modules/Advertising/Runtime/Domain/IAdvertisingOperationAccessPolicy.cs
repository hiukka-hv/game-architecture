
namespace UnityArchitect.Systems.Advertising
{
    /// <summary>
    /// Decides whether an operation may run, using the full operation context.
    /// </summary>
    public interface IAdvertisingOperationAccessPolicy
    {
        /// <summary>Returns the decision for the operation context.</summary>
        AdvertisingAccessDecision Evaluate(AdvertisingAccessContext context);
    }
}
