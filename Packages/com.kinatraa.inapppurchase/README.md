# kinatraa In-App Purchase

A small, safe API over [Unity IAP 5](https://docs.unity3d.com/Packages/com.unity.purchasing@latest) for Google Play and
the App Store.

- Product catalog in code, one `Buy` call with one result callback.
- A `Purchased` event where you grant the content. The purchase is confirmed to the store only after your handlers
  returned without throwing, so a crash or a failed save never loses a paid purchase: the store delivers it again.
- Restore, ownership (`IsOwned`) and entitlement checks (`CheckEntitlement`, for subscriptions), localized prices.
- Built on Unity IAP's `PurchasingController` (5.5+), following Unity's documented flow: every success and failure
  event subscribed before connecting, products fetched on connection, existing purchases fetched after the products,
  deferred purchases (Ask to Buy) handled.

Package: `com.kinatraa.inapppurchase`. Namespace: `kinatraa.InAppPurchase`. Unity 2022.3 or newer.

## Requirements and tested versions

| | Version |
|---|---|
| Unity | 2022.3 or newer. Tested on 6000.3.13f1 and 2022.3.62f2 (Android, iOS, Editor). |
| Unity IAP | `com.unity.purchasing` 5.5.0 or newer, installed automatically as a dependency. Tested with 5.5.0 and 5.6.0. |

## Install

Package Manager > **+** > *Add package from git URL*:

```
https://github.com/kinatraa/com.kinatraa.inapppurchase.git#0.1.0
```

or in `Packages/manifest.json`:

```json
"com.kinatraa.inapppurchase": "https://github.com/kinatraa/com.kinatraa.inapppurchase.git#0.1.0"
```

Then create the products in Google Play Console and App Store Connect, with the same ids or per-store ids (below).

## Quick start

```csharp
using kinatraa.InAppPurchase;
using UnityEngine;
using UnityEngine.Purchasing;

public sealed class Shop : MonoBehaviour
{
    private void Awake()
    {
        Store.Purchased += purchase =>
        {
            // Grant and save here. Throw if saving failed: the purchase stays unconfirmed and comes back.
            if (purchase.ProductId == "coins_100") { /* add coins */ }
            if (purchase.ProductId == "remove_ads") { /* remove ads */ }
        };

        Store.Init(new[]
        {
            new StoreProduct("coins_100", ProductType.Consumable),
            new StoreProduct("remove_ads", ProductType.NonConsumable),
            new StoreProduct("vip_monthly", ProductType.Subscription, googlePlayId: "vip", appleId: "vip.monthly"),
        }, ready => Debug.Log("Store ready: " + ready));
    }

    public void BuyCoins() => Store.Buy("coins_100", result => Debug.Log(result));
    public string CoinsPrice => Store.GetPrice("coins_100");          // "$0.99", "25.000 ₫"
    public bool AdsRemoved => Store.IsOwned("remove_ads");
    public void RestoreButton() => Store.Restore();                    // required on iOS for non-consumables
}
```

## API

All members are static on `Store`. Main thread only.

| Member | Notes |
|---|---|
| `Init(IEnumerable<StoreProduct> products, Action<bool> onReady = null)` | Connects and fetches the products. `false` when the store is unavailable (no billing, not signed in); call again to retry. |
| `Purchased` (`StorePurchase`) | Grant the content here. Raised for new purchases, restored ones, and ones completed later (deferred, or interrupted by a crash). Subscribe before `Init`. |
| `Buy(productId, Action<PurchaseResult> onComplete = null)` | `Succeeded` (after `Purchased`), `Cancelled`, `Deferred`, `Failed`, `NotInitialized`, `UnknownProduct`, `AlreadyInProgress`. |
| `Restore(Action<bool> onComplete = null)` | Each restored purchase raises `Purchased`. |
| `IsOwned(productId)` | Non-consumables and subscriptions reported by the store at `Init`, or bought or restored since. |
| `CheckEntitlement(productId, Action<bool>)` | Asks the store now: an expired subscription returns `false` and is no longer owned. |
| `GetProduct(productId)` / `GetPrice(productId)` / `Products` | Localized price, price, currency, title, description, availability. |
| `IsInitialized` | Connected and products fetched. |

`StoreProduct(id, type, googlePlayId = null, appleId = null)`: `id` is the id your code uses and the store id unless a
per-store id is given.

`StorePurchase`: `ProductId`, `Type`, `TransactionId`, `Receipt`.

### What "never loses a purchase" means

1. The store reports a paid order (`OnPurchasePending` in Unity IAP).
2. `Store` raises `Purchased` for each product of the order.
3. Only if every handler returned normally, it confirms the order (`ConfirmPurchase`). If one threw, or nothing is
   subscribed, the order stays pending and Unity IAP delivers it again, at the latest on the next launch.

If the confirmation itself fails, the store also delivers the order again, after your content was granted: keep the
`TransactionId`s you granted if granting a consumable twice is a problem for your game.

## Testing in the Editor

Unity IAP uses its fake store in the Editor: any product id exists, prices are placeholders, and a dialog asks whether
the purchase succeeds. Add the `IAP_FAKE_STORE_DEFAULT` scripting define to skip the dialog (purchases succeed).

The package's Play Mode test runs the whole flow on the fake store when that define is set.

## Not included

- Receipt validation: `StorePurchase.Receipt` is there for your server; Unity IAP's `CrossPlatformValidator` can be used
  directly.
- Remote catalogs, payment providers (IAP D2C), promotional and introductory offers: use Unity IAP directly.

## Tests

Add the package to `testables` in `Packages/manifest.json`:

```json
"testables": [ "com.kinatraa.inapppurchase" ]
```

Edit Mode tests cover the purchase flow through a fake backend; a Play Mode test runs it on Unity IAP's fake store.

## What is not verified

See [Documentation~/Unverified.md](Documentation~/Unverified.md): purchases on real Google Play and App Store accounts
were not made.

## License

[MIT](LICENSE). Unity IAP keeps its own license.
