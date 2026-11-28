using System;
using System.Collections.Generic;
using UnityEngine.Purchasing;

namespace kinatraa.InAppPurchase
{
    /// <summary>The store behind <see cref="Store"/>: Unity IAP in the game, a fake in tests.</summary>
    internal interface IStoreBackend
    {
        /// <summary>Connects, fetches the products, then the existing purchases. Reports through
        /// <paramref name="events"/>.</summary>
        void Start(IReadOnlyList<StoreProduct> products, IStoreBackendEvents events);

        void Purchase(string productId);

        /// <summary>Confirms the order received with <see cref="IStoreBackendEvents.OnPending"/>.</summary>
        void Confirm(object order);

        void Restore(Action<bool> onComplete);

        void CheckEntitlement(string productId);

        /// <summary>Null when the store did not return the product.</summary>
        StoreProductInfo GetInfo(string productId);
    }

    internal interface IStoreBackendEvents
    {
        void OnReady(bool success, string error);

        /// <summary>A paid order waiting for confirmation: a new purchase, a restored one, or one delivered again
        /// after an interruption.</summary>
        void OnPending(object order, IReadOnlyList<StorePurchase> purchases);

        void OnFailed(IReadOnlyList<string> productIds, PurchaseFailureReason reason, string details);

        void OnDeferred(IReadOnlyList<string> productIds);

        /// <summary>Products the player already owns (confirmed orders reported by the store).</summary>
        void OnOwned(IEnumerable<string> productIds);

        void OnEntitlement(string productId, bool entitled);
    }
}
