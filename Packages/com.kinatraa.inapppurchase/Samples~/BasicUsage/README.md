# Basic Usage sample

`StoreExample`: IMGUI buttons for every `Store` feature, so it needs no UI package.

| Button / moment | Shows |
|---|---|
| Awake | `Store.Purchased` subscribed before `Store.Init` with a consumable, a non-consumable and a subscription |
| Buy 100 coins / Remove ads / VIP monthly | `Store.Buy` with the localized price from `Store.GetPrice` |
| Check VIP is active | `Store.CheckEntitlement` |
| Restore purchases | `Store.Restore` |
| Labels | `Store.IsOwned` |

## Run it

Add `StoreExample` to an empty GameObject and press Play. In the Editor, Unity IAP's fake store sells any id and
shows a purchase dialog; add the `IAP_FAKE_STORE_DEFAULT` scripting define to approve purchases without it.

On a device, replace `coins_100`, `remove_ads` and `vip_monthly` with your products from Google Play Console or App
Store Connect.
