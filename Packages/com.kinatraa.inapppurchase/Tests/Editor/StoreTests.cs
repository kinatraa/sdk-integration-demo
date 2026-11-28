using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Purchasing;
using UnityEngine.TestTools;

namespace kinatraa.InAppPurchase.Tests
{
    public class StoreTests
    {
        private sealed class FakeBackend : IStoreBackend
        {
            public IStoreBackendEvents Events;
            public readonly List<string> Calls = new List<string>();
            public readonly List<object> Confirmed = new List<object>();
            public readonly HashSet<string> Unavailable = new HashSet<string>();
            public Action<bool> RestoreCallback;
            public int Starts;

            public void Start(IReadOnlyList<StoreProduct> products, IStoreBackendEvents events)
            {
                Starts++;
                Events = events;
            }

            public void Purchase(string productId) => Calls.Add("Purchase " + productId);
            public void Confirm(object order) => Confirmed.Add(order);
            public void Restore(Action<bool> onComplete) => RestoreCallback = onComplete;
            public void CheckEntitlement(string productId) => Calls.Add("Entitlement " + productId);

            public StoreProductInfo GetInfo(string productId) =>
                new StoreProductInfo(productId, ProductType.Consumable, !Unavailable.Contains(productId), "$0.99", 0.99m,
                    "USD", "Title", "Description");

            public void Pay(string id, ProductType type, object order = null) =>
                Events.OnPending(order ?? new object(), new[] { new StorePurchase(id, type, "tx-" + id, "receipt") });
        }

        private static readonly StoreProduct[] Catalog =
        {
            new StoreProduct("coins", ProductType.Consumable),
            new StoreProduct("no_ads", ProductType.NonConsumable, "noads_android", "noads_ios"),
            new StoreProduct("vip", ProductType.Subscription),
        };

        private FakeBackend _backend;
        private List<StorePurchase> _granted;

        [SetUp]
        public void SetUp()
        {
            Store.ResetStatics();
            _backend = new FakeBackend();
            Store.BackendFactory = () => _backend;
            _granted = new List<StorePurchase>();
            Store.Purchased += p => _granted.Add(p);
        }

        [TearDown]
        public void TearDown() => Store.ResetStatics();

        private void InitReady()
        {
            Store.Init(Catalog);
            _backend.Events.OnReady(true, null);
        }

        [Test]
        public void StoreProduct_UsesTheIdForStoresWithoutTheirOwn()
        {
            var product = new StoreProduct("coins", ProductType.Consumable, appleId: "coins_ios");

            Assert.AreEqual("coins", product.GooglePlayId);
            Assert.AreEqual("coins_ios", product.AppleId);
            Assert.Throws<ArgumentException>(() => new StoreProduct("", ProductType.Consumable));
        }

        [Test]
        public void Init_RejectsEmptyAndDuplicateCatalogs()
        {
            Assert.Throws<ArgumentException>(() => Store.Init(new StoreProduct[0]));
            Assert.Throws<ArgumentException>(() => Store.Init(new[]
            {
                new StoreProduct("a", ProductType.Consumable), new StoreProduct("a", ProductType.NonConsumable),
            }));
        }

        [Test]
        public void Init_ReportsReadyOnce_ToEveryCaller()
        {
            var results = new List<bool>();
            Store.Init(Catalog, r => results.Add(r));
            Store.Init(Catalog, r => results.Add(r));

            _backend.Events.OnReady(true, null);
            Store.Init(Catalog, r => results.Add(r));

            CollectionAssert.AreEqual(new[] { true, true, true }, results);
            Assert.AreEqual(1, _backend.Starts);
            Assert.IsTrue(Store.IsInitialized);
        }

        [Test]
        public void Init_AfterAFailure_CanBeRetried()
        {
            bool? first = null;
            LogAssert.Expect(LogType.Warning, new Regex("Store not available"));
            Store.Init(Catalog, r => first = r);
            _backend.Events.OnReady(false, "no billing");

            Store.Init(Catalog);

            Assert.AreEqual(false, first);
            Assert.AreEqual(2, _backend.Starts);
        }

        [Test]
        public void Buy_BeforeInit_OrUnknown_OrUnavailable_DoesNotReachTheStore()
        {
            var results = new List<PurchaseResult>();
            LogAssert.Expect(LogType.Warning, new Regex("before Store.Init"));
            Store.Buy("coins", r => results.Add(r));
            InitReady();
            _backend.Unavailable.Add("vip");
            LogAssert.Expect(LogType.Warning, new Regex("not in the catalog"));
            Store.Buy("gems", r => results.Add(r));
            LogAssert.Expect(LogType.Warning, new Regex("not in the catalog"));
            Store.Buy("vip", r => results.Add(r));

            CollectionAssert.AreEqual(new[]
            {
                PurchaseResult.NotInitialized, PurchaseResult.UnknownProduct, PurchaseResult.UnknownProduct,
            }, results);
            CollectionAssert.IsEmpty(_backend.Calls);
        }

        [Test]
        public void Buy_Succeeded_GrantsBeforeConfirmingAndCompleting()
        {
            InitReady();
            var order = new object();
            PurchaseResult? result = null;
            Store.Purchased += _ => Assert.IsEmpty(_backend.Confirmed, "Granted before the confirmation.");

            Store.Buy("coins", r => result = r);
            _backend.Pay("coins", ProductType.Consumable, order);

            Assert.AreEqual(PurchaseResult.Succeeded, result);
            Assert.AreEqual("coins", _granted[0].ProductId);
            Assert.AreEqual("tx-coins", _granted[0].TransactionId);
            CollectionAssert.AreEqual(new[] { order }, _backend.Confirmed);
            Assert.IsFalse(Store.IsOwned("coins"), "Consumables are never owned.");
        }

        [Test]
        public void Buy_Twice_ReportsAlreadyInProgress()
        {
            InitReady();
            PurchaseResult? second = null;

            Store.Buy("coins");
            Store.Buy("coins", r => second = r);

            Assert.AreEqual(PurchaseResult.AlreadyInProgress, second);
            Assert.AreEqual(1, _backend.Calls.Count);
        }

        [Test]
        public void Purchased_HandlerThatThrows_LeavesThePurchaseUnconfirmed()
        {
            InitReady();
            PurchaseResult? result = null;
            Store.Purchased += _ => throw new InvalidOperationException("save failed");
            LogAssert.Expect(LogType.Exception, new Regex("save failed"));
            LogAssert.Expect(LogType.Error, new Regex("not confirmed"));

            Store.Buy("no_ads", r => result = r);
            _backend.Pay("no_ads", ProductType.NonConsumable);

            Assert.AreEqual(PurchaseResult.Failed, result);
            CollectionAssert.IsEmpty(_backend.Confirmed);
            Assert.IsFalse(Store.IsOwned("no_ads"));
        }

        [Test]
        public void Purchased_WithoutHandlers_LeavesThePurchaseUnconfirmed()
        {
            Store.ResetStatics();
            Store.BackendFactory = () => _backend;
            InitReady();
            LogAssert.Expect(LogType.Error, new Regex("nothing handles Store.Purchased"));
            LogAssert.Expect(LogType.Error, new Regex("not confirmed"));

            _backend.Pay("coins", ProductType.Consumable);

            CollectionAssert.IsEmpty(_backend.Confirmed);
        }

        [Test]
        public void PendingOrderWithoutABuy_IsGrantedAndConfirmed_AndOwnedWhenDurable()
        {
            InitReady();

            _backend.Pay("no_ads", ProductType.NonConsumable);

            Assert.AreEqual(1, _granted.Count);
            Assert.AreEqual(1, _backend.Confirmed.Count);
            Assert.IsTrue(Store.IsOwned("no_ads"));
        }

        [TestCase(PurchaseFailureReason.UserCancelled, PurchaseResult.Cancelled)]
        [TestCase(PurchaseFailureReason.PaymentDeclined, PurchaseResult.Failed)]
        public void Buy_Failure_MapsTheReason(PurchaseFailureReason reason, PurchaseResult expected)
        {
            InitReady();
            PurchaseResult? result = null;

            if (expected == PurchaseResult.Failed)
            {
                LogAssert.Expect(LogType.Warning, new Regex("Purchase failed"));
            }

            Store.Buy("coins", r => result = r);
            _backend.Events.OnFailed(new[] { "coins" }, reason, "details");

            Assert.AreEqual(expected, result);
            CollectionAssert.IsEmpty(_granted);
        }

        [Test]
        public void Buy_Deferred_CompletesNow_AndGrantsWhenTheStoreDeliversIt()
        {
            InitReady();
            var results = new List<PurchaseResult>();

            Store.Buy("vip", r => results.Add(r));
            _backend.Events.OnDeferred(new[] { "vip" });
            _backend.Pay("vip", ProductType.Subscription);

            CollectionAssert.AreEqual(new[] { PurchaseResult.Deferred }, results);
            Assert.AreEqual(1, _granted.Count);
            Assert.IsTrue(Store.IsOwned("vip"));
        }

        [Test]
        public void OwnedPurchasesFromTheStore_CountOnlyDurableProducts()
        {
            InitReady();

            _backend.Events.OnOwned(new[] { "coins", "no_ads", "unknown" });

            Assert.IsFalse(Store.IsOwned("coins"));
            Assert.IsTrue(Store.IsOwned("no_ads"));
            Assert.IsFalse(Store.IsOwned("unknown"));
        }

        [Test]
        public void CheckEntitlement_SharesOneRequest_AndUpdatesOwnership()
        {
            InitReady();
            _backend.Events.OnOwned(new[] { "vip" });
            var results = new List<bool>();

            Store.CheckEntitlement("vip", r => results.Add(r));
            Store.CheckEntitlement("vip", r => results.Add(r));
            _backend.Events.OnEntitlement("vip", false);

            CollectionAssert.AreEqual(new[] { false, false }, results);
            Assert.AreEqual(1, _backend.Calls.Count);
            Assert.IsFalse(Store.IsOwned("vip"), "An expired subscription is no longer owned.");
        }

        [Test]
        public void Restore_ReportsOnce_AndFalseBeforeInit()
        {
            var results = new List<bool>();
            Store.Restore(r => results.Add(r));
            InitReady();

            Store.Restore(r => results.Add(r));
            _backend.RestoreCallback(true);
            _backend.RestoreCallback(true);

            CollectionAssert.AreEqual(new[] { false, true }, results);
        }

        [Test]
        public void GetProduct_AndPrice_ComeFromTheStoreOnceReady()
        {
            Assert.IsNull(Store.GetProduct("coins"));
            Assert.AreEqual(string.Empty, Store.GetPrice("coins"));
            InitReady();

            Assert.AreEqual("$0.99", Store.GetPrice("coins"));
            Assert.IsNull(Store.GetProduct("not_in_catalog"));
            Assert.AreEqual(3, Store.Products.Count);
        }

        [Test]
        public void CallbackExceptions_AreLogged_NotThrown()
        {
            InitReady();
            LogAssert.Expect(LogType.Exception, new Regex("boom"));

            Store.Buy("coins", _ => throw new InvalidOperationException("boom"));
            Assert.DoesNotThrow(() => _backend.Events.OnFailed(new[] { "coins" }, PurchaseFailureReason.UserCancelled, ""));
        }
    }
}
