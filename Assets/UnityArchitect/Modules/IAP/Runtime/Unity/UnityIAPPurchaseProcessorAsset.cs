using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityArchitect.Systems.IAP;

namespace UnityArchitect.Platforms.Unity.IAP
{
    public abstract class UnityIAPPurchaseProcessorAsset :
        ScriptableObject,
        IIAPPurchaseProcessor
    {
        public abstract Task<IAPPurchaseProcessingResult> ProcessAsync(
            IAPPurchaseOrder order,
            CancellationToken cancellationToken = default);

        public virtual void Validate()
        {
        }
    }
}
