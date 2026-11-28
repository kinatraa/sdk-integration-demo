using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Purchasing;

namespace kinatraa.InAppPurchase
{
    /// <summary>
    /// <see cref="IStoreBackend"/> over Unity IAP 5's <see cref="PurchasingController"/> on the platform's default store
    /// (Google Play, App Store, or the fake store in the Editor). Follows Unity IAP's documented flow: every success
    /// and failure event subscribed before <c>Connect</c>, products fetched when the store connects, purchases fetched
    /// once the products are cached.
    /// </summary>
    internal sealed class UnityIapBackend : IStoreBackend
    {
        private readonly string _storeName = UnityIAPServices.GetDefaultStore();
        private PurchasingController _controller;
        private IStoreBackendEvents _events;
        private List<ProductDefinition> _definitions;
        private bool _productsFetched;

        public void Start(IReadOnlyList<StoreProduct> products, IStoreBackendEvents events)
        {
            _events = events;
            _definitions = products.Select(p => new ProductDefinition(p.Id, StoreIdOf(p), p.Type)).ToList();

            // A retry after a failure: two controllers would share the store's services and get every event twice.
            if (_controller != null)
            {
                if (_controller.GetConnectionState(_storeName) == ConnectionState.Connected)
                {
                    _controller.FetchProducts(_definitions, _storeName);
                }
                else
                {
                    _ = _controller.Connect(_storeName);
                }

                return;
            }

            _controller = new PurchasingController(_storeName);

            _controller.OnStoreConnected += _ => _controller.FetchProducts(_definitions, _storeName);
            _controller.OnStoreDisconnected += (_, failure) =>
            {
                Debug.LogWarning(Store.LogPrefix + "Store disconnected: " + failure.Message);
                _events.OnReady(false, failure.Message);
            };
            _controller.OnProductsFetched += (_, fetched) =>
            {
                _productsFetched = true;
                _events.OnReady(true, null);
                // After the products: StoreKit 1 matches purchases against the cached products.
                _controller.FetchPurchases(_storeName);
            };
            _controller.OnProductsFetchFailed += (_, failure) =>
            {
                string error = "Products fetch failed: " + failure.FailureReason;
                Debug.LogWarning(Store.LogPrefix + error);

                if (!_productsFetched)
                {
                    _events.OnReady(false, error);
                }
            };
            _controller.OnPurchasePending += (_, order) => _events.OnPending(order, PurchasesOf(order));
            _controller.OnPurchaseConfirmed += (_, order) =>
            {
                if (order is FailedOrder failed)
                {
                    // The store delivers the order again later; StorePurchase.TransactionId lets the game dedupe.
                    Debug.LogWarning(Store.LogPrefix + $"Confirmation failed: {failed.FailureReason} - {failed.Details}");
                }
            };
            _controller.OnPurchaseFailed += (_, failed) => _events.OnFailed(IdsOf(failed), failed.FailureReason, failed.Details);
            _controller.OnPurchaseDeferred += (_, deferred) => _events.OnDeferred(IdsOf(deferred));
            _controller.OnPurchasesFetched += (_, orders) =>
                _events.OnOwned(orders.ConfirmedOrders.SelectMany(IdsOf));
            _controller.OnPurchasesFetchFailed += (_, failure) =>
                Debug.LogWarning(Store.LogPrefix + "Purchases fetch failed: " + failure.Message);
            _controller.OnCheckEntitlement += (_, entitlement) =>
            {
                string id = entitlement.Product?.definition?.id;

                if (id != null)
                {
                    _events.OnEntitlement(id, entitlement.Status == EntitlementStatus.FullyEntitled ||
                                              entitlement.Status == EntitlementStatus.EntitledUntilConsumed ||
                                              entitlement.Status == EntitlementStatus.EntitledButNotFinished);
                }
            };
            _controller.OnAuthAccountChanged += _ =>
            {
                // Unity IAP cleared this store's products and purchases: fetch them again.
                _controller.FetchProducts(_definitions, _storeName);
            };

            _ = _controller.Connect(_storeName);
        }

        public void Purchase(string productId)
        {
            Product product = _controller.GetProductById(productId, _storeName);

            if (product == null)
            {
                _events.OnFailed(new[] { productId }, PurchaseFailureReason.ProductUnavailable, "Product not fetched.");
                return;
            }

            _controller.PurchaseProduct(product);
        }

        public void Confirm(object order)
        {
            _controller.ConfirmPurchase((PendingOrder)order);
        }

        public void Restore(Action<bool> onComplete)
        {
            _controller.RestoreTransactions((_, success, error) =>
            {
                if (!success)
                {
                    Debug.LogWarning(Store.LogPrefix + "Restore failed: " + error);
                }

                onComplete(success);
            }, _storeName);
        }

        public void CheckEntitlement(string productId)
        {
            Product product = _controller.GetProductById(productId, _storeName);

            if (product == null)
            {
                _events.OnEntitlement(productId, false);
                return;
            }

            _controller.CheckEntitlement(product);
        }

        public StoreProductInfo GetInfo(string productId)
        {
            Product product = _controller?.GetProductById(productId, _storeName);

            if (product == null)
            {
                return null;
            }

            ProductMetadata metadata = product.metadata;
            return new StoreProductInfo(productId, product.type, product.availableToPurchase,
                metadata?.localizedPriceString, metadata?.localizedPrice ?? 0m, metadata?.isoCurrencyCode,
                metadata?.localizedTitle, metadata?.localizedDescription);
        }

        private string StoreIdOf(StoreProduct product)
        {
            switch (_storeName)
            {
                case GooglePlay.Name:
                    return product.GooglePlayId;
                case AppleAppStore.Name:
                case MacAppStore.Name:
                    return product.AppleId;
                default:
                    return product.Id;
            }
        }

        private static IReadOnlyList<string> IdsOf(Order order)
        {
            return order.CartOrdered.Items()
                .Select(item => item.Product?.definition?.id)
                .Where(id => id != null)
                .ToList();
        }

        private static IReadOnlyList<StorePurchase> PurchasesOf(PendingOrder order)
        {
            return order.CartOrdered.Items()
                .Where(item => item.Product?.definition?.id != null)
                .Select(item => new StorePurchase(item.Product.definition.id, item.Product.type,
                    order.Info?.TransactionID, order.Info?.Receipt))
                .ToList();
        }
    }
}
