using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Purchasing;

namespace kinatraa.InAppPurchase
{
    /// <summary>
    /// In-app purchases through Unity IAP 5 on Google Play and the App Store (the fake store in the Editor).
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item><description>Subscribe to <see cref="Purchased"/> before <see cref="Init"/> and grant the content there.
    /// A purchase is confirmed to the store only after every handler returned without throwing, so a crash or an
    /// exception never loses a paid purchase: the store delivers it again on the next launch.</description></item>
    /// <item><description>Every callback is invoked once; exceptions thrown by callbacks are logged.</description></item>
    /// <item><description>Main thread only. Static state is reset at the start of every play session.</description></item>
    /// </list>
    /// </remarks>
    public static class Store
    {
        internal const string LogPrefix = "[kinatraa.InAppPurchase] ";

        private static readonly Dictionary<string, StoreProduct> _sCatalog = new Dictionary<string, StoreProduct>();
        private static readonly Dictionary<string, Action<PurchaseResult>> _sBuys = new Dictionary<string, Action<PurchaseResult>>();
        private static readonly Dictionary<string, List<Action<bool>>> _sEntitlementChecks = new Dictionary<string, List<Action<bool>>>();
        private static readonly HashSet<string> _sOwned = new HashSet<string>();
        private static readonly Events _sEvents = new Events();
        private static IStoreBackend _sBackend;
        private static Action<bool> _sPendingInit;
        private static bool _sStarted;
        private static bool _sReady;

        /// <summary>Creates the backend; replaced by tests.</summary>
        internal static Func<IStoreBackend> BackendFactory = () => new UnityIapBackend();

        /// <summary>
        /// Raised for every paid purchase to grant: a new purchase, a restored one, or one that completes after an
        /// interruption or a deferral (possibly in a later session). Grant the content here; throw if you could not
        /// (the purchase then stays unconfirmed and is delivered again). Subscribe before <see cref="Init"/>.
        /// </summary>
        public static event Action<StorePurchase> Purchased;

        /// <summary>True while the store is connected and the products are fetched.</summary>
        public static bool IsInitialized => _sReady;

        /// <summary>
        /// Connects to the store and fetches <paramref name="products"/>. <paramref name="onReady"/> receives false when
        /// the store is unavailable (no billing, not signed in); call Init again to retry.
        /// </summary>
        /// <exception cref="ArgumentException">The catalog is empty or has a duplicate id.</exception>
        public static void Init(IEnumerable<StoreProduct> products, Action<bool> onReady = null)
        {
            List<StoreProduct> catalog = products?.Where(p => p != null).ToList() ?? new List<StoreProduct>();

            if (catalog.Count == 0)
            {
                throw new ArgumentException("The catalog must contain at least one product.", nameof(products));
            }

            string duplicate = catalog.GroupBy(p => p.Id).FirstOrDefault(g => g.Count() > 1)?.Key;

            if (duplicate != null)
            {
                throw new ArgumentException($"Product '{duplicate}' is in the catalog twice.", nameof(products));
            }

            if (_sReady)
            {
                SafeInvoke(onReady, true);
                return;
            }

            _sPendingInit += onReady;

            if (_sStarted)
            {
                return;
            }

            _sStarted = true;
            _sCatalog.Clear();

            foreach (StoreProduct product in catalog)
            {
                _sCatalog[product.Id] = product;
            }

            _sBackend ??= BackendFactory();

            try
            {
                _sBackend.Start(catalog, _sEvents);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                _sEvents.OnReady(false, exception.Message);
            }
        }

        /// <summary>
        /// Buys <paramref name="productId"/>. <paramref name="onComplete"/> runs once, after <see cref="Purchased"/>
        /// when the purchase succeeded.
        /// </summary>
        public static void Buy(string productId, Action<PurchaseResult> onComplete = null)
        {
            if (!_sReady)
            {
                Debug.LogWarning(LogPrefix + $"Buy('{productId}') before Store.Init completed.");
                SafeInvoke(onComplete, PurchaseResult.NotInitialized);
                return;
            }

            StoreProductInfo info = productId != null && _sCatalog.ContainsKey(productId) ? GetProduct(productId) : null;

            if (info == null || !info.Available)
            {
                Debug.LogWarning(LogPrefix + $"Buy('{productId}'): not in the catalog or not sold by the store.");
                SafeInvoke(onComplete, PurchaseResult.UnknownProduct);
                return;
            }

            if (_sBuys.ContainsKey(productId))
            {
                SafeInvoke(onComplete, PurchaseResult.AlreadyInProgress);
                return;
            }

            _sBuys[productId] = onComplete ?? (_ => { });

            try
            {
                _sBackend.Purchase(productId);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                Complete(productId, PurchaseResult.Failed);
            }
        }

        /// <summary>
        /// Restores purchases (required by the App Store for non-consumables and subscriptions; Google Play restores by
        /// itself at <see cref="Init"/>). Each restored purchase raises <see cref="Purchased"/>.
        /// </summary>
        public static void Restore(Action<bool> onComplete = null)
        {
            if (!_sReady)
            {
                SafeInvoke(onComplete, false);
                return;
            }

            bool done = false;

            try
            {
                _sBackend.Restore(success =>
                {
                    if (!done)
                    {
                        done = true;
                        SafeInvoke(onComplete, success);
                    }
                });
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);

                if (!done)
                {
                    done = true;
                    SafeInvoke(onComplete, false);
                }
            }
        }

        /// <summary>
        /// True when the player owns the non-consumable or subscription <paramref name="productId"/>: reported by the
        /// store at <see cref="Init"/>, or bought or restored since. A subscription's expiry is only seen by
        /// <see cref="CheckEntitlement"/>.
        /// </summary>
        public static bool IsOwned(string productId) => productId != null && _sOwned.Contains(productId);

        /// <summary>Asks the store whether the player is entitled to <paramref name="productId"/> now (subscriptions:
        /// active).</summary>
        /// <exception cref="ArgumentNullException"><paramref name="onComplete"/> is null.</exception>
        public static void CheckEntitlement(string productId, Action<bool> onComplete)
        {
            if (onComplete == null)
            {
                throw new ArgumentNullException(nameof(onComplete));
            }

            if (!_sReady || productId == null || !_sCatalog.ContainsKey(productId))
            {
                SafeInvoke(onComplete, false);
                return;
            }

            if (!_sEntitlementChecks.TryGetValue(productId, out List<Action<bool>> callbacks))
            {
                callbacks = new List<Action<bool>>();
                _sEntitlementChecks[productId] = callbacks;
            }

            callbacks.Add(onComplete);

            if (callbacks.Count > 1)
            {
                return;
            }

            try
            {
                _sBackend.CheckEntitlement(productId);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                _sEvents.OnEntitlement(productId, false);
            }
        }

        /// <summary>The product as the store reports it (price, title), or null before <see cref="Init"/> completed or
        /// for an id the store did not return.</summary>
        public static StoreProductInfo GetProduct(string productId)
        {
            if (!_sReady || productId == null || !_sCatalog.ContainsKey(productId))
            {
                return null;
            }

            try
            {
                return _sBackend.GetInfo(productId);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                return null;
            }
        }

        /// <summary>The localized price ("$0.99"), or an empty string when unknown.</summary>
        public static string GetPrice(string productId) => GetProduct(productId)?.PriceString ?? string.Empty;

        /// <summary>The catalog products the store returned.</summary>
        public static IReadOnlyList<StoreProductInfo> Products =>
            _sCatalog.Keys.Select(GetProduct).Where(p => p != null).ToList();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        internal static void ResetStatics()
        {
            _sCatalog.Clear();
            _sBuys.Clear();
            _sEntitlementChecks.Clear();
            _sOwned.Clear();
            _sBackend = null;
            _sPendingInit = null;
            _sStarted = false;
            _sReady = false;
            Purchased = null;
            BackendFactory = () => new UnityIapBackend();
        }

        private static void Complete(string productId, PurchaseResult result)
        {
            if (productId != null && _sBuys.TryGetValue(productId, out Action<PurchaseResult> callback))
            {
                _sBuys.Remove(productId);
                SafeInvoke(callback, result);
            }
        }

        private static bool IsDurable(string productId)
        {
            return _sCatalog.TryGetValue(productId, out StoreProduct product) && product.Type != ProductType.Consumable;
        }

        private static void SafeInvoke<T>(Action<T> callback, T value)
        {
            if (callback == null)
            {
                return;
            }

            foreach (Delegate handler in callback.GetInvocationList())
            {
                try
                {
                    ((Action<T>)handler)(value);
                }
                catch (Exception exception)
                {
                    Debug.LogException(exception);
                }
            }
        }

        private sealed class Events : IStoreBackendEvents
        {
            public void OnReady(bool success, string error)
            {
                _sReady = success;

                if (!success)
                {
                    // Init can be called again to retry.
                    _sStarted = false;
                    Debug.LogWarning(LogPrefix + "Store not available: " + error);
                }

                Action<bool> pending = _sPendingInit;
                _sPendingInit = null;
                SafeInvoke(pending, success);
            }

            public void OnPending(object order, IReadOnlyList<StorePurchase> purchases)
            {
                bool granted = Purchased != null && purchases.Count > 0;

                if (Purchased == null)
                {
                    Debug.LogError(LogPrefix + "A purchase arrived but nothing handles Store.Purchased. It is not " +
                                   "confirmed and will be delivered again: subscribe before Store.Init.");
                }

                foreach (StorePurchase purchase in purchases)
                {
                    foreach (Delegate handler in Purchased?.GetInvocationList() ?? Array.Empty<Delegate>())
                    {
                        try
                        {
                            ((Action<StorePurchase>)handler)(purchase);
                        }
                        catch (Exception exception)
                        {
                            Debug.LogException(exception);
                            granted = false;
                        }
                    }
                }

                if (!granted)
                {
                    Debug.LogError(LogPrefix + "Purchase not confirmed: a Store.Purchased handler failed. The store " +
                                   "delivers it again on the next launch.");

                    foreach (StorePurchase purchase in purchases)
                    {
                        Complete(purchase.ProductId, PurchaseResult.Failed);
                    }

                    return;
                }

                try
                {
                    _sBackend.Confirm(order);
                }
                catch (Exception exception)
                {
                    Debug.LogException(exception);
                }

                foreach (StorePurchase purchase in purchases)
                {
                    if (IsDurable(purchase.ProductId))
                    {
                        _sOwned.Add(purchase.ProductId);
                    }

                    Complete(purchase.ProductId, PurchaseResult.Succeeded);
                }
            }

            public void OnFailed(IReadOnlyList<string> productIds, PurchaseFailureReason reason, string details)
            {
                bool cancelled = reason == PurchaseFailureReason.UserCancelled;

                if (!cancelled)
                {
                    Debug.LogWarning(LogPrefix + $"Purchase failed: {reason} - {details}");
                }

                foreach (string id in productIds)
                {
                    Complete(id, cancelled ? PurchaseResult.Cancelled : PurchaseResult.Failed);
                }
            }

            public void OnDeferred(IReadOnlyList<string> productIds)
            {
                foreach (string id in productIds)
                {
                    Complete(id, PurchaseResult.Deferred);
                }
            }

            public void OnOwned(IEnumerable<string> productIds)
            {
                foreach (string id in productIds.Where(IsDurable))
                {
                    _sOwned.Add(id);
                }
            }

            public void OnEntitlement(string productId, bool entitled)
            {
                if (IsDurable(productId))
                {
                    if (entitled)
                    {
                        _sOwned.Add(productId);
                    }
                    else
                    {
                        _sOwned.Remove(productId);
                    }
                }

                if (_sEntitlementChecks.TryGetValue(productId, out List<Action<bool>> callbacks))
                {
                    _sEntitlementChecks.Remove(productId);

                    foreach (Action<bool> callback in callbacks)
                    {
                        SafeInvoke(callback, entitled);
                    }
                }
            }
        }
    }
}
