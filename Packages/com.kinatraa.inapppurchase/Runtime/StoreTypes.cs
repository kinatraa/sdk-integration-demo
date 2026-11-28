using System;
using UnityEngine.Purchasing;

namespace kinatraa.InAppPurchase
{
    /// <summary>A product of the game's catalog, passed to <see cref="Store.Init"/>.</summary>
    public sealed class StoreProduct
    {
        /// <param name="id">The id the game uses, and the store id unless <paramref name="googlePlayId"/> or
        /// <paramref name="appleId"/> say otherwise.</param>
        /// <param name="type">Consumable (coins), NonConsumable (remove ads) or Subscription.</param>
        /// <param name="googlePlayId">Product id in Google Play Console, when it differs from <paramref name="id"/>.</param>
        /// <param name="appleId">Product id in App Store Connect, when it differs from <paramref name="id"/>.</param>
        /// <exception cref="ArgumentException"><paramref name="id"/> is null or empty.</exception>
        public StoreProduct(string id, ProductType type, string googlePlayId = null, string appleId = null)
        {
            if (string.IsNullOrEmpty(id))
            {
                throw new ArgumentException("Product id must not be empty.", nameof(id));
            }

            Id = id;
            Type = type;
            GooglePlayId = string.IsNullOrEmpty(googlePlayId) ? id : googlePlayId;
            AppleId = string.IsNullOrEmpty(appleId) ? id : appleId;
        }

        public string Id { get; }
        public ProductType Type { get; }
        public string GooglePlayId { get; }
        public string AppleId { get; }
    }

    /// <summary>Outcome of <see cref="Store.Buy"/>.</summary>
    public enum PurchaseResult
    {
        /// <summary>Paid, <see cref="Store.Purchased"/> was raised and the purchase was confirmed.</summary>
        Succeeded,

        /// <summary>The player cancelled.</summary>
        Cancelled,

        /// <summary>Waiting for approval (Ask to Buy, pending payment). <see cref="Store.Purchased"/> is raised later,
        /// possibly in another session, when it completes.</summary>
        Deferred,

        /// <summary>The store refused or failed the purchase; see the log.</summary>
        Failed,

        /// <summary><see cref="Store.Init"/> has not completed successfully.</summary>
        NotInitialized,

        /// <summary>The id is not in the catalog, or the store does not sell it.</summary>
        UnknownProduct,

        /// <summary>A purchase of this product is already in progress.</summary>
        AlreadyInProgress,
    }

    /// <summary>A purchase to grant, raised by <see cref="Store.Purchased"/>.</summary>
    public readonly struct StorePurchase
    {
        public StorePurchase(string productId, ProductType type, string transactionId, string receipt)
        {
            ProductId = productId;
            Type = type;
            TransactionId = transactionId ?? string.Empty;
            Receipt = receipt ?? string.Empty;
        }

        /// <summary>The catalog id (<see cref="StoreProduct.Id"/>).</summary>
        public string ProductId { get; }

        public ProductType Type { get; }

        /// <summary>The store's transaction id. If a confirmation fails, the store delivers the purchase again: keep
        /// the ids you granted to never grant one twice.</summary>
        public string TransactionId { get; }

        /// <summary>The store receipt, for server-side validation.</summary>
        public string Receipt { get; }
    }

    /// <summary>A product as the store reports it.</summary>
    public sealed class StoreProductInfo
    {
        internal StoreProductInfo(string id, ProductType type, bool available, string priceString, decimal price,
            string currencyCode, string title, string description)
        {
            Id = id;
            Type = type;
            Available = available;
            PriceString = priceString ?? string.Empty;
            Price = price;
            CurrencyCode = currencyCode ?? string.Empty;
            Title = title ?? string.Empty;
            Description = description ?? string.Empty;
        }

        public string Id { get; }
        public ProductType Type { get; }

        /// <summary>False when the store knows the id but does not sell it now.</summary>
        public bool Available { get; }

        /// <summary>Localized price with currency, for example "$0.99" or "25.000 ₫".</summary>
        public string PriceString { get; }

        public decimal Price { get; }

        /// <summary>ISO 4217 code, for example "USD".</summary>
        public string CurrencyCode { get; }

        public string Title { get; }
        public string Description { get; }
    }
}
