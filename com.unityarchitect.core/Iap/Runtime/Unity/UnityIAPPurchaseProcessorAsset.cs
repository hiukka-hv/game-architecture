using System;
using System.Threading;
using System.Threading.Tasks;
using UnityArchitect.Systems.IAP;

namespace UnityArchitect.Platforms.Unity.IAP
{
    /// <summary>
    /// Asset base for the purchase processor used by the project.
    /// </summary>
    public abstract class UnityIAPPurchaseProcessorAsset :
        UnityIAPPurchaseProcessorFactoryAsset,
        IIAPPurchaseProcessor
    {
        public sealed override IIAPPurchaseProcessor CreateProcessor(IServiceProvider services)
        {
            if (services == null)
            {
                throw new ArgumentNullException(nameof(services));
            }

            return this;
        }

        public abstract Task<IAPPurchaseProcessingResult> ProcessAsync(
            IAPPurchaseOrder order,
            CancellationToken cancellationToken = default);
    }
}
