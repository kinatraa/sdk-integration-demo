# Changelog

All notable changes to this package are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the package uses [Semantic Versioning](https://semver.org/).

## [0.1.0] - 2026-11-28

### Added
- `Store`: `Init` with a code catalog (`StoreProduct`, per-store ids), `Buy` with a `PurchaseResult`, `Restore`,
  `IsOwned`, `CheckEntitlement`, `GetProduct` / `GetPrice` / `Products`, `IsInitialized`.
- `Store.Purchased`: grant content before the purchase is confirmed; a purchase is confirmed only after every handler
  returned without throwing, otherwise the store delivers it again.
- Built on Unity IAP 5's `PurchasingController` (5.5+) on the platform's default store.
- Edit Mode tests through a fake backend, a Play Mode test on Unity IAP's fake store, and a Basic Usage sample.

[0.1.0]: https://github.com/kinatraa/com.kinatraa.inapppurchase/releases/tag/0.1.0
