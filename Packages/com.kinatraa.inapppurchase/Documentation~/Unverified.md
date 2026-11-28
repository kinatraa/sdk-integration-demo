# What is verified and what is not

Every Unity IAP call was checked against the installed package's source and the API notes it ships with (Unity IAP
5.6.0; 5.5.0 on Unity 2022.3). There are no TODO markers in the code.

## Verified

- Edit Mode tests pass (purchase flow through a fake backend) on Unity 6000.3.13f1 (Editor, Android and iOS targets)
  and 2022.3.62f2 (Android target) with Unity IAP 5.5.0.
- A Play Mode test runs the real backend on Unity IAP's fake store: `Init`, two purchases, `Purchased` raised, orders
  confirmed, the non-consumable owned and the consumable not.
- An Android player (IL2CPP, Unity IAP's Gradle step) builds with the Basic Usage sample, and an iOS Xcode project is generated (not compiled in Xcode: no Mac was used).

## Not verified

| Area | What is not verified | Why |
|---|---|---|
| Stores | Purchases on Google Play and the App Store with real products and test accounts. | No store account or device was used. |
| Deferred purchases | Ask to Buy and pending payments completing later. | Only reachable on real stores; covered by tests with a fake backend. |
| Restore | `Restore` on the App Store. | Same. |
| Subscriptions | `CheckEntitlement` with an expired subscription. | Same. |
| Account change | Re-fetching products after `OnAuthAccountChanged`. | Same. |
