using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Purchasing;
using UnityEngine.TestTools;

namespace kinatraa.InAppPurchase.Tests
{
    /// <summary>
    /// Runs the real Unity IAP backend against Unity IAP's fake store (used in the Editor). The fake store needs no
    /// dialog with the IAP_FAKE_STORE_DEFAULT scripting define; without it these tests are skipped.
    /// </summary>
    public class UnityIapFakeStoreTests
    {
        private const float TimeoutSeconds = 20f;

        [SetUp]
        public void SetUp() => Store.ResetStatics();

        [TearDown]
        public void TearDown() => Store.ResetStatics();

        [UnityTest]
        public IEnumerator FakeStore_InitBuyAndGrant()
        {
#if !IAP_FAKE_STORE_DEFAULT
            Assert.Ignore("Needs the IAP_FAKE_STORE_DEFAULT scripting define (fake store without a dialog).");
#endif
            var granted = new List<StorePurchase>();
            Store.Purchased += p => granted.Add(p);
            bool? ready = null;

            Store.Init(new[]
            {
                new StoreProduct("com.kinatraa.test.coins", ProductType.Consumable),
                new StoreProduct("com.kinatraa.test.noads", ProductType.NonConsumable),
            }, r => ready = r);

            float end = Time.realtimeSinceStartup + TimeoutSeconds;
            yield return new WaitUntil(() => ready.HasValue || Time.realtimeSinceStartup > end);
            Assert.AreEqual(true, ready, "Store.Init did not succeed on the fake store.");
            Assert.IsNotNull(Store.GetProduct("com.kinatraa.test.coins"));

            PurchaseResult? coins = null;
            Store.Buy("com.kinatraa.test.coins", r => coins = r);
            yield return new WaitUntil(() => coins.HasValue || Time.realtimeSinceStartup > end);

            PurchaseResult? noAds = null;
            Store.Buy("com.kinatraa.test.noads", r => noAds = r);
            yield return new WaitUntil(() => noAds.HasValue || Time.realtimeSinceStartup > end);

            Assert.AreEqual(PurchaseResult.Succeeded, coins);
            Assert.AreEqual(PurchaseResult.Succeeded, noAds);
            CollectionAssert.AreEquivalent(new[] { "com.kinatraa.test.coins", "com.kinatraa.test.noads" },
                granted.ConvertAll(p => p.ProductId));
            Assert.IsTrue(Store.IsOwned("com.kinatraa.test.noads"));
            Assert.IsFalse(Store.IsOwned("com.kinatraa.test.coins"));
        }
    }
}
