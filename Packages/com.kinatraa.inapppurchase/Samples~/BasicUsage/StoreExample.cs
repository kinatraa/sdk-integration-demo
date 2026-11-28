using UnityEngine;
using UnityEngine.Purchasing;

namespace kinatraa.InAppPurchase.Samples
{
    /// <summary>
    /// Buttons for every Store feature. Replace the ids with your own products from Google Play Console / App Store
    /// Connect; in the Editor, Unity IAP's fake store accepts any id.
    /// </summary>
    public sealed class StoreExample : MonoBehaviour
    {
        private const string Coins = "coins_100";
        private const string NoAds = "remove_ads";
        private const string Vip = "vip_monthly";

        private int _coins;
        private bool _adsRemoved;
        private string _status = "Connecting...";

        private void Awake()
        {
            // Grant here, before Init: the purchase is confirmed to the store only after this returns.
            Store.Purchased += OnPurchased;

            Store.Init(new[]
            {
                new StoreProduct(Coins, ProductType.Consumable),
                new StoreProduct(NoAds, ProductType.NonConsumable),
                new StoreProduct(Vip, ProductType.Subscription),
            }, ready =>
            {
                _adsRemoved = Store.IsOwned(NoAds);
                _status = ready ? "Store ready." : "Store unavailable.";
            });
        }

        private void OnDestroy()
        {
            Store.Purchased -= OnPurchased;
        }

        private void OnPurchased(StorePurchase purchase)
        {
            // Save the progress here. Keep purchase.TransactionId if a duplicate delivery would be a problem.
            switch (purchase.ProductId)
            {
                case Coins:
                    _coins += 100;
                    break;
                case NoAds:
                    _adsRemoved = true;
                    break;
            }

            _status = "Granted " + purchase.ProductId;
        }

        private void OnGUI()
        {
            GUILayout.BeginArea(new Rect(10, 10, 420, Screen.height - 20));
            GUILayout.Label(_status);
            GUILayout.Label($"Coins: {_coins}   Ads removed: {_adsRemoved}   VIP: {Store.IsOwned(Vip)}");

            if (GUILayout.Button($"Buy 100 coins ({Store.GetPrice(Coins)})"))
            {
                Store.Buy(Coins, result => _status = "Coins: " + result);
            }

            if (GUILayout.Button($"Remove ads ({Store.GetPrice(NoAds)})"))
            {
                Store.Buy(NoAds, result => _status = "Remove ads: " + result);
            }

            if (GUILayout.Button($"VIP monthly ({Store.GetPrice(Vip)})"))
            {
                Store.Buy(Vip, result => _status = "VIP: " + result);
            }

            if (GUILayout.Button("Check VIP is active"))
            {
                Store.CheckEntitlement(Vip, active => _status = "VIP active: " + active);
            }

            if (GUILayout.Button("Restore purchases"))
            {
                Store.Restore(ok => _status = ok ? "Restored." : "Restore failed.");
            }

            GUILayout.EndArea();
        }
    }
}
