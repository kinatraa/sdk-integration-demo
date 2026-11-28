# Getting started

## 1. Install

- Package Manager > **+** > *Add package from git URL*:
  `https://github.com/kinatraa/com.kinatraa.inapppurchase.git#0.1.0`. Unity IAP (`com.unity.purchasing` 5.5+) is
  installed with it.
- Create your products in Google Play Console (Monetize > Products) and App Store Connect (In-App Purchases,
  Subscriptions). Google Play only shows them to builds uploaded to a testing track.

## 2. Declare the catalog and grant purchases

```csharp
Store.Purchased += purchase => Grant(purchase.ProductId);   // before Init

Store.Init(new[]
{
    new StoreProduct("coins_100", ProductType.Consumable),
    new StoreProduct("remove_ads", ProductType.NonConsumable),
}, ready => { /* enable the shop */ });
```

Grant and save inside `Purchased`. Throw from it if you could not save: the purchase is then not confirmed and is
delivered again.

## 3. Sell

| When | Call |
|---|---|
| Show a price | `Store.GetPrice("coins_100")` |
| Buy button | `Store.Buy("coins_100", result => ...)` |
| Hide "remove ads" once bought | `Store.IsOwned("remove_ads")` |
| Is the subscription still active? | `Store.CheckEntitlement("vip_monthly", active => ...)` |
| Restore button (required on iOS) | `Store.Restore()` |

`Buy`'s callback says how the request ended; the content itself is always granted through `Purchased`, because some
purchases complete later (Ask to Buy, pending payments) or are restored.

## 4. Try it

Import the **Basic Usage** sample (Package Manager > kinatraa In-App Purchase > Samples), add `StoreExample` to a
GameObject and press Play. The Editor uses Unity IAP's fake store.
