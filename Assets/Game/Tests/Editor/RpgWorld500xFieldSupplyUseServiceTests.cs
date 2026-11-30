using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Soundwell;

namespace Rpg.Tests.Editor
{
    public sealed class RpgWorld500xFieldSupplyUseServiceTests
    {
        [Test]
        public void TryConsumeSupply_DecrementsStockTriggersHealStacksTimedBuffsAndExpiresCleanly()
        {
            var store = new Dictionary<string, int>(StringComparer.Ordinal);
            Func<string, int> read = k => store.TryGetValue(k, out int v) ? v : 0;
            Action<string, int> write = (k, v) => store[k] = v;

            // Purchase supplies via shared FieldBountyAndSupplyService so stock keys match 100%.
            var shop = new RpgWorld500xFieldBountyAndSupplyService(read, write);
            shop.AddSaltSilver(300);
            Assert.AreEqual(RpgCampSupplyPurchaseStatus.Succeeded, shop.TryPurchaseSupply("gauze", 1));
            Assert.AreEqual(RpgCampSupplyPurchaseStatus.Succeeded, shop.TryPurchaseSupply("damp_cloth", 2));
            Assert.AreEqual(RpgCampSupplyPurchaseStatus.Succeeded, shop.TryPurchaseSupply("lamp_oil", 1));

            int healedTotal = 0;
            var useSvc = new RpgWorld500xFieldSupplyUseService(read, write, (_, pct) => healedTotal += pct);

            // Reject invalid inputs and unowned items.
            Assert.AreEqual(RpgFieldSupplyUseStatus.UnknownItem, useSvc.TryConsumeSupply("unknown", 10f).Status);
            Assert.AreEqual(RpgFieldSupplyUseStatus.NotOwned, useSvc.TryConsumeSupply("flare", 10f).Status);
            Assert.AreEqual(RpgFieldSupplyUseStatus.InvalidTimestamp, useSvc.TryConsumeSupply("gauze", float.NaN).Status);

            // Consume gauze -> heals 25%, stock drops to 0.
            RpgWorld500xFieldSupplyUseResult gauzeRes = useSvc.TryConsumeSupply("gauze", 10f);
            Assert.IsTrue(gauzeRes.Succeeded);
            Assert.AreEqual(0, gauzeRes.RemainingOwnedCount);
            Assert.AreEqual(25, healedTotal);
            Assert.AreEqual(0, shop.GetOwnedSupplyCount("gauze"));

            // Consume damp_cloth (60s) + lamp_oil (90s) at t=10s -> active buffs apply modifiers.
            Assert.IsTrue(useSvc.TryConsumeSupply("damp_cloth", 10f).Succeeded);
            Assert.IsTrue(useSvc.TryConsumeSupply("lamp_oil", 10f).Succeeded);
            RpgWorld500xActiveSupplyBuffModifiers active = useSvc.EvaluateActiveModifiers(20f);
            Assert.AreEqual(2, active.ActiveBuffCount);
            Assert.Less(active.PatrolNoiseMultiplier, 0.70f);
            Assert.Greater(active.LanternHaloMultiplier, 1.30f);
            Assert.IsTrue(active.ActiveBuffSummaryZh.Contains("湿布消声"));
            Assert.IsTrue(active.ActiveBuffSummaryZh.Contains("灯油照明"));

            // Consuming a second damp_cloth extends remaining duration from expiry (70s -> 130s).
            Assert.IsTrue(useSvc.TryConsumeSupply("damp_cloth", 20f).Succeeded);
            Assert.AreEqual(110f, useSvc.GetRemainingBuffSeconds("damp_cloth", 20f), 0.01f);

            // After all buffs expire (t=200s), modifiers return to Neutral.
            RpgWorld500xActiveSupplyBuffModifiers expired = useSvc.EvaluateActiveModifiers(200f);
            Assert.AreEqual(0, expired.ActiveBuffCount);
            Assert.AreEqual(1f, expired.PatrolNoiseMultiplier, 0.001f);
            Assert.AreEqual(1f, expired.LanternHaloMultiplier, 0.001f);
        }

        [Test]
        public void TryConsumeSupply_RejectsUnpersistableStackWithoutDebitingAndRoundTripsAtLimit()
        {
            var store = new Dictionary<string, int>(StringComparer.Ordinal);
            Func<string, int> read = k => store.TryGetValue(k, out int v) ? v : 0;
            Action<string, int> write = (k, v) => store[k] = v;
            var shop = new RpgWorld500xFieldBountyAndSupplyService(read, write);
            shop.AddSaltSilver(1000);
            var service = new RpgWorld500xFieldSupplyUseService(read, write);

            // Five ordinary restocks of eight 90-second lamp oils reach the
            // existing save restore limit exactly, without injecting inventory.
            for (int batch = 0; batch < 5; batch++)
            {
                Assert.AreEqual(RpgCampSupplyPurchaseStatus.Succeeded, shop.TryPurchaseSupply("lamp_oil", 8));
                for (int i = 0; i < 8; i++)
                    Assert.IsTrue(service.TryConsumeSupply("lamp_oil", 10f).Succeeded);
            }
            Assert.AreEqual(3600f, service.GetRemainingBuffSeconds("lamp_oil", 10f), 0.01f);
            Assert.AreEqual(RpgCampSupplyPurchaseStatus.Succeeded, shop.TryPurchaseSupply("lamp_oil", 1));

            var rejected = service.TryConsumeSupply("lamp_oil", 10f);
            Assert.AreEqual(RpgFieldSupplyUseStatus.TimedBuffLimitReached, rejected.Status);
            Assert.IsFalse(rejected.Succeeded);
            Assert.AreEqual(1, rejected.RemainingOwnedCount);
            Assert.AreEqual(1, shop.GetOwnedSupplyCount("lamp_oil"));
            Assert.AreEqual(3600f, service.GetRemainingBuffSeconds("lamp_oil", 10f), 0.01f);
            StringAssert.Contains("未消耗补给", rejected.FeedbackBannerZh);

            var saved = service.ExportRemainingBuffSeconds(10f);
            var restored = new RpgWorld500xFieldSupplyUseService(read, write);
            Assert.AreEqual(1, restored.RestoreRemainingBuffSeconds(saved, 500f));
            Assert.AreEqual(3600f, restored.GetRemainingBuffSeconds("lamp_oil", 500f), 0.01f);
            Assert.IsTrue(restored.TryConsumeSupply("lamp_oil", 590f).Succeeded);
            Assert.AreEqual(0, shop.GetOwnedSupplyCount("lamp_oil"));
            Assert.AreEqual(3600f, restored.GetRemainingBuffSeconds("lamp_oil", 590f), 0.01f);
        }

        [Test]
        public void TryConsumeSupply_RejectsChangedStockBeforeDebitAndAllowsCleanRetry()
        {
            foreach (string itemId in new[] { "gauze", "lamp_oil" })
            foreach (int changedStock in new[] { 0, 3 })
            {
                var store = new Dictionary<string, int>(StringComparer.Ordinal);
                string stockKey = "rpg.return.world.supply.item." + itemId;
                store[stockKey] = 2;
                int reads = 0, writes = 0, healed = 0;
                bool inject = true;
                var service = new RpgWorld500xFieldSupplyUseService(
                    key =>
                    {
                        if (inject && key == stockKey && ++reads == 2)
                            store[key] = changedStock;
                        return store.TryGetValue(key, out int value) ? value : 0;
                    },
                    (key, value) => { writes++; store[key] = value; },
                    (_, percent) => healed += percent);

                var rejected = service.TryConsumeSupply(itemId, 10f);
                Assert.AreEqual(RpgFieldSupplyUseStatus.InventoryChanged, rejected.Status);
                Assert.IsFalse(rejected.Succeeded);
                Assert.AreEqual(changedStock, rejected.RemainingOwnedCount);
                Assert.AreEqual(changedStock, store[stockKey]);
                Assert.AreEqual(0, writes);
                Assert.AreEqual(0, healed);
                Assert.AreEqual(0f, service.GetRemainingBuffSeconds(itemId, 10f));
                StringAssert.Contains("未消耗补给", rejected.FeedbackBannerZh);

                inject = false;
                if (changedStock == 0)
                {
                    Assert.AreEqual(RpgFieldSupplyUseStatus.NotOwned,
                        service.TryConsumeSupply(itemId, 11f).Status);
                    Assert.AreEqual(0, writes);
                    store[stockKey] = 1;
                }

                int beforeRetry = store[stockKey];
                Assert.IsTrue(service.TryConsumeSupply(itemId, 12f).Succeeded);
                Assert.AreEqual(beforeRetry - 1, store[stockKey]);
                Assert.AreEqual(1, writes);
                Assert.AreEqual(itemId == "gauze" ? 25 : 0, healed);
                Assert.AreEqual(itemId == "lamp_oil" ? 90f : 0f,
                    service.GetRemainingBuffSeconds(itemId, 12f), 0.01f);
            }
        }

        [Test]
        public void TryConsumeSupply_RequiresConfirmedDebitBeforeHealingOrTimedEffects()
        {
            var store = new Dictionary<string, int>(StringComparer.Ordinal);
            Func<string, int> read = k => store.TryGetValue(k, out int v) ? v : 0;
            Action<string, int> write = (k, v) => store[k] = v;
            var shop = new RpgWorld500xFieldBountyAndSupplyService(read, write);
            shop.AddSaltSilver(300);
            Assert.AreEqual(RpgCampSupplyPurchaseStatus.Succeeded, shop.TryPurchaseSupply("gauze", 1));
            Assert.AreEqual(RpgCampSupplyPurchaseStatus.Succeeded, shop.TryPurchaseSupply("lamp_oil", 2));

            int healed = 0;
            var readOnly = new RpgWorld500xFieldSupplyUseService(
                getInt: read, onPartyHealPercent: (_, pct) => healed += pct);
            var rejected = readOnly.TryConsumeSupply("gauze", 10f);
            Assert.AreEqual(RpgFieldSupplyUseStatus.InventoryWriteFailed, rejected.Status);
            Assert.IsFalse(rejected.Succeeded);
            Assert.AreEqual(1, rejected.RemainingOwnedCount);
            Assert.AreEqual(0, rejected.PartyHealPercent);
            Assert.AreEqual(0, healed);
            Assert.AreEqual(1, shop.GetOwnedSupplyCount("gauze"));

            bool allowWrites = true;
            var service = new RpgWorld500xFieldSupplyUseService(read,
                (k, v) => { if (allowWrites) write(k, v); });
            Assert.IsTrue(service.TryConsumeSupply("lamp_oil", 10f).Succeeded);
            allowWrites = false;
            var rejectedBuff = service.TryConsumeSupply("lamp_oil", 20f);
            Assert.AreEqual(RpgFieldSupplyUseStatus.InventoryWriteFailed, rejectedBuff.Status);
            Assert.AreEqual(1, rejectedBuff.RemainingOwnedCount);
            Assert.AreEqual(0f, rejectedBuff.BuffDurationSeconds);
            Assert.AreEqual(80f, service.GetRemainingBuffSeconds("lamp_oil", 20f), 0.01f);
            Assert.AreEqual(1, shop.GetOwnedSupplyCount("lamp_oil"));

            allowWrites = true;
            Assert.IsTrue(service.TryConsumeSupply("lamp_oil", 20f).Succeeded);
            Assert.AreEqual(0, shop.GetOwnedSupplyCount("lamp_oil"));
            Assert.AreEqual(170f, service.GetRemainingBuffSeconds("lamp_oil", 20f), 0.01f);
        }

        [Test]
        public void TryConsumeSupply_CompensatesPartialDebitWithoutHealingOrExtendingBuff()
        {
            foreach (string itemId in new[] { "gauze", "lamp_oil" })
            {
                var store = new Dictionary<string, int>(StringComparer.Ordinal);
                Func<string, int> read = k => store.TryGetValue(k, out int v) ? v : 0;
                var shop = new RpgWorld500xFieldBountyAndSupplyService(read, (k, v) => store[k] = v);
                shop.AddSaltSilver(300);
                Assert.AreEqual(RpgCampSupplyPurchaseStatus.Succeeded, shop.TryPurchaseSupply(itemId, 2));

                int healed = 0;
                bool damageDebit = false;
                bool rejectRecovery = false;
                var service = new RpgWorld500xFieldSupplyUseService(read,
                    (k, v) =>
                    {
                        int current = read(k);
                        if (damageDebit && v < current)
                            store[k] = v - 1;
                        else if (!rejectRecovery)
                            store[k] = v;
                    }, (_, pct) => healed += pct);

                // First use is ordinary; a faulty final-item debit writes -1
                // rather than zero. The existing effect must not be extended.
                Assert.IsTrue(service.TryConsumeSupply(itemId, 10f).Succeeded);
                Assert.AreEqual(1, shop.GetOwnedSupplyCount(itemId));
                int healedBefore = healed;
                float buffBefore = service.GetRemainingBuffSeconds(itemId, 20f);
                damageDebit = true;
                var rejected = service.TryConsumeSupply(itemId, 20f);
                Assert.AreEqual(RpgFieldSupplyUseStatus.InventoryWriteFailed, rejected.Status);
                Assert.AreEqual(1, rejected.RemainingOwnedCount);
                Assert.AreEqual(1, shop.GetOwnedSupplyCount(itemId));
                Assert.AreEqual(healedBefore, healed);
                Assert.AreEqual(buffBefore, service.GetRemainingBuffSeconds(itemId, 20f));
                StringAssert.Contains("未生效", rejected.FeedbackBannerZh);

                rejectRecovery = true;
                var uncertain = service.TryConsumeSupply(itemId, 20f);
                Assert.AreEqual(RpgFieldSupplyUseStatus.InventoryWriteFailed, uncertain.Status);
                Assert.AreEqual(0, uncertain.RemainingOwnedCount);
                StringAssert.Contains("库存恢复未确认", uncertain.FeedbackBannerZh);
                Assert.AreEqual(healedBefore, healed);
                Assert.AreEqual(buffBefore, service.GetRemainingBuffSeconds(itemId, 20f));

                // A subsequent legitimate purchase and consumption still work.
                damageDebit = false;
                rejectRecovery = false;
                foreach (var item in RpgWorld500xBountyAndSupplyCatalog.GetCampSupplies())
                    if (item.Id == itemId)
                        store[item.OwnedCountKey] = 0;
                Assert.AreEqual(RpgCampSupplyPurchaseStatus.Succeeded, shop.TryPurchaseSupply(itemId, 1));
                Assert.IsTrue(service.TryConsumeSupply(itemId, 21f).Succeeded);
                Assert.AreEqual(0, shop.GetOwnedSupplyCount(itemId));
            }
        }

        [Test]
        public void TryConsumeSupply_RejectsNestedReadAndWriteCallbacksWithoutDoubleHealing()
        {
            var store = new Dictionary<string, int>(StringComparer.Ordinal);
            Func<string, int> read = k => store.TryGetValue(k, out int v) ? v : 0;
            Action<string, int> write = (k, v) => store[k] = v;
            var shop = new RpgWorld500xFieldBountyAndSupplyService(read, write);
            shop.AddSaltSilver(300);
            Assert.AreEqual(RpgCampSupplyPurchaseStatus.Succeeded, shop.TryPurchaseSupply("gauze", 2));

            RpgWorld500xFieldSupplyUseService service = null;
            RpgWorld500xFieldSupplyUseResult nestedRead = default;
            RpgWorld500xFieldSupplyUseResult nestedWrite = default;
            bool attemptRead = true;
            bool attemptWrite = true;
            int debits = 0;
            int healed = 0;
            service = new RpgWorld500xFieldSupplyUseService(
                k =>
                {
                    int value = read(k);
                    if (attemptRead)
                    {
                        attemptRead = false;
                        nestedRead = service.TryConsumeSupply("gauze", 10f);
                    }
                    return value;
                },
                (k, v) =>
                {
                    if (attemptWrite)
                    {
                        attemptWrite = false;
                        nestedWrite = service.TryConsumeSupply("gauze", 10f);
                    }
                    debits++;
                    write(k, v);
                },
                (_, pct) => healed += pct);

            Assert.IsTrue(service.TryConsumeSupply("gauze", 10f).Succeeded);
            Assert.AreEqual(RpgFieldSupplyUseStatus.ConsumptionInProgress, nestedRead.Status);
            Assert.AreEqual(RpgFieldSupplyUseStatus.ConsumptionInProgress, nestedWrite.Status);
            Assert.AreEqual(1, debits);
            Assert.AreEqual(25, healed);
            Assert.AreEqual(1, shop.GetOwnedSupplyCount("gauze"));
            Assert.IsTrue(service.TryConsumeSupply("gauze", 11f).Succeeded);
            Assert.AreEqual(2, debits);
            Assert.AreEqual(50, healed);
            Assert.AreEqual(0, shop.GetOwnedSupplyCount("gauze"));
        }

        [Test]
        public void AllFourRegions_FieldSupplyRejectsNestedConsumptionAcrossInstancesAndRecovers()
        {
            Assert.AreEqual(4, RpgExpandedWorldScale.AllSpecs.Count);
            foreach (var spec in RpgExpandedWorldScale.AllSpecs)
            {
                var store = new Dictionary<string, int>(StringComparer.Ordinal);
                Func<string, int> read = k => store.TryGetValue(k, out int v) ? v : 0;
                Action<string, int> write = (k, v) => store[k] = v;
                var shop = new RpgWorld500xFieldBountyAndSupplyService(read, write);
                shop.AddSaltSilver(300);
                var camp = new RpgWorld500xCampHavenService(read, write);
                Assert.AreEqual(RpgCampSupplyPurchaseStatus.Succeeded,
                    camp.TryPurchaseDiscountedSupply(spec.MapId, "gauze", 2, out _));
                Assert.AreEqual(RpgCampSupplyPurchaseStatus.Succeeded,
                    camp.TryPurchaseDiscountedSupply(spec.MapId, "lamp_oil", 1, out _));

                int nestedReads = 0;
                int nestedWrites = 0;
                int nestedHealing = 0;
                var other = new RpgWorld500xFieldSupplyUseService(
                    k => { nestedReads++; return read(k); },
                    (k, v) => { nestedWrites++; write(k, v); },
                    (_, pct) => nestedHealing += pct);
                bool attemptRead = true;
                bool attemptWrite = true;
                int debits = 0;
                int healed = 0;
                RpgWorld500xFieldSupplyUseResult nestedRead = default;
                RpgWorld500xFieldSupplyUseResult nestedWrite = default;
                RpgWorld500xFieldSupplyUseResult nestedEffect = default;
                var outer = new RpgWorld500xFieldSupplyUseService(
                    k =>
                    {
                        int value = read(k);
                        if (attemptRead)
                        {
                            attemptRead = false;
                            nestedRead = other.TryConsumeSupply("gauze", 10f);
                        }
                        return value;
                    },
                    (k, v) =>
                    {
                        if (attemptWrite)
                        {
                            attemptWrite = false;
                            nestedWrite = other.TryConsumeSupply("gauze", 10f);
                        }
                        debits++;
                        write(k, v);
                    },
                    (_, pct) =>
                    {
                        healed += pct;
                        nestedEffect = other.TryConsumeSupply("lamp_oil", 10f);
                    });

                Assert.IsTrue(outer.TryConsumeSupply("gauze", 10f).Succeeded);
                Assert.AreEqual(RpgFieldSupplyUseStatus.ConsumptionInProgress, nestedRead.Status);
                Assert.AreEqual(RpgFieldSupplyUseStatus.ConsumptionInProgress, nestedWrite.Status);
                Assert.AreEqual(RpgFieldSupplyUseStatus.ConsumptionInProgress, nestedEffect.Status);
                Assert.AreEqual(0, nestedReads);
                Assert.AreEqual(0, nestedWrites);
                Assert.AreEqual(0, nestedHealing);
                Assert.AreEqual(1, debits);
                Assert.AreEqual(25, healed);
                Assert.AreEqual(1, shop.GetOwnedSupplyCount("gauze"));
                Assert.AreEqual(1, shop.GetOwnedSupplyCount("lamp_oil"));
                Assert.AreEqual(0f, other.GetRemainingBuffSeconds("lamp_oil", 10f));

                // The other instance can legitimately consume after the
                // transaction releases its reservation.
                Assert.IsTrue(other.TryConsumeSupply("gauze", 11f).Succeeded);
                Assert.AreEqual(25, nestedHealing);
                Assert.AreEqual(0, shop.GetOwnedSupplyCount("gauze"));
                Assert.IsTrue(other.TryConsumeSupply("lamp_oil", 12f).Succeeded);
                Assert.AreEqual(90f, other.GetRemainingBuffSeconds("lamp_oil", 12f));
                Assert.AreEqual(0, shop.GetOwnedSupplyCount("lamp_oil"));
                Assert.AreEqual(2, nestedWrites);
            }
        }

        [Test]
        public void TryConsumeSupply_ReleasesReservationAfterStorageException()
        {
            var store = new Dictionary<string, int>(StringComparer.Ordinal);
            Func<string, int> read = k => store.TryGetValue(k, out int v) ? v : 0;
            Action<string, int> write = (k, v) => store[k] = v;
            var shop = new RpgWorld500xFieldBountyAndSupplyService(read, write);
            shop.AddSaltSilver(300);
            Assert.AreEqual(RpgCampSupplyPurchaseStatus.Succeeded, shop.TryPurchaseSupply("lamp_oil", 1));

            bool fail = true;
            var service = new RpgWorld500xFieldSupplyUseService(read,
                (k, v) =>
                {
                    if (fail) throw new InvalidOperationException("storage unavailable");
                    write(k, v);
                });

            Assert.Throws<InvalidOperationException>(() => service.TryConsumeSupply("lamp_oil", 10f));
            Assert.AreEqual(1, shop.GetOwnedSupplyCount("lamp_oil"));
            Assert.AreEqual(0f, service.GetRemainingBuffSeconds("lamp_oil", 10f));
            fail = false;
            Assert.IsTrue(service.TryConsumeSupply("lamp_oil", 11f).Succeeded);
            Assert.AreEqual(0, shop.GetOwnedSupplyCount("lamp_oil"));
            Assert.AreEqual(90f, service.GetRemainingBuffSeconds("lamp_oil", 11f), 0.01f);
        }

        [Test]
        public void BuildInventorySnapshotAndHasUsableSupply_AreReadOnlyAndTrackStockAndBuffs()
        {
            var store = new Dictionary<string, int>(StringComparer.Ordinal);
            Func<string, int> read = k => store.TryGetValue(k, out int v) ? v : 0;
            Action<string, int> write = (k, v) => store[k] = v;

            var shop = new RpgWorld500xFieldBountyAndSupplyService(read, write);
            shop.AddSaltSilver(300);
            Assert.AreEqual(RpgCampSupplyPurchaseStatus.Succeeded, shop.TryPurchaseSupply("gauze", 2));
            Assert.AreEqual(RpgCampSupplyPurchaseStatus.Succeeded, shop.TryPurchaseSupply("lamp_oil", 1));

            var useSvc = new RpgWorld500xFieldSupplyUseService(read, write);
            Assert.IsTrue(useSvc.HasUsableSupply("gauze"));
            Assert.IsFalse(useSvc.HasUsableSupply("flare"));
            Assert.IsFalse(useSvc.HasUsableSupply("unknown"));

            RpgWorld500xFieldSupplyInventorySummary before = useSvc.BuildInventorySnapshot(10f);
            Assert.AreEqual(3, before.TotalOwnedItems);
            Assert.AreEqual(2, before.DistinctOwnedKinds);
            Assert.AreEqual(0, before.ActiveBuffCount);
            Assert.AreEqual(6, before.Slots.Count);
            Assert.That(before.SummaryZh, Does.Contain("【随身补给】共 3 件（2/6 类）"));
            Assert.That(before.SummaryZh, Does.Contain("当前无生效增益"));

            // Consume lamp_oil at t=10s -> owned drops to 2 (1 distinct), 1 active buff for 90s.
            Assert.IsTrue(useSvc.TryConsumeSupply("lamp_oil", 10f).Succeeded);
            RpgWorld500xFieldSupplyInventorySummary after = useSvc.BuildInventorySnapshot(25f);
            Assert.AreEqual(2, after.TotalOwnedItems);
            Assert.AreEqual(1, after.DistinctOwnedKinds);
            Assert.AreEqual(1, after.ActiveBuffCount);
            Assert.That(after.SummaryZh, Does.Contain("生效增益 1 项"));

            bool foundLamp = false;
            for (int i = 0; i < after.Slots.Count; i++)
            {
                if (after.Slots[i].ItemId == "lamp_oil")
                {
                    foundLamp = true;
                    Assert.AreEqual(0, after.Slots[i].OwnedCount);
                    Assert.IsFalse(after.Slots[i].CanUseNow);
                    Assert.IsTrue(after.Slots[i].IsBuffActive);
                    Assert.AreEqual(75f, after.Slots[i].RemainingBuffSeconds, 0.01f);
                }
            }

            Assert.IsTrue(foundLamp);

            // Non-finite clock still returns safe read-only summary with 0 active buffs.
            RpgWorld500xFieldSupplyInventorySummary nanSummary = useSvc.BuildInventorySnapshot(float.NaN);
            Assert.AreEqual(2, nanSummary.TotalOwnedItems);
            Assert.AreEqual(0, nanSummary.ActiveBuffCount);
            Assert.AreEqual(2, useSvc.GetOwnedCount("gauze"));

            // Invalid restore/read clocks cannot clear or extend a live timed effect.
            Assert.AreEqual(0, useSvc.RestoreRemainingBuffSeconds(null, -1f));
            var negativeSummary = useSvc.BuildInventorySnapshot(-1f);
            Assert.AreEqual(2, negativeSummary.TotalOwnedItems);
            Assert.AreEqual(0, negativeSummary.ActiveBuffCount);
            for (int i = 0; i < negativeSummary.Slots.Count; i++)
                Assert.IsFalse(negativeSummary.Slots[i].IsBuffActive);
            Assert.AreEqual(1, useSvc.BuildInventorySnapshot(25f).ActiveBuffCount);
            Assert.AreEqual(75f, useSvc.GetRemainingBuffSeconds("lamp_oil", 25f), 0.01f);
        }

        [Test]
        public void RestoreRemainingBuffSeconds_InvalidClockPreservesLiveBuffsAndInstantSuppliesAreNotTimed()
        {
            var service = new RpgWorld500xFieldSupplyUseService();
            var snapshot = new Dictionary<string, float>(StringComparer.Ordinal)
            {
                ["lamp_oil"] = 75f,
                ["gauze"] = 30f,
                ["rations"] = 40f
            };

            Assert.AreEqual(1, service.RestoreRemainingBuffSeconds(snapshot, 10f));
            Assert.AreEqual(0f, service.GetRemainingBuffSeconds("gauze", 10f));
            Assert.AreEqual(0f, service.GetRemainingBuffSeconds("rations", 10f));
            Assert.AreEqual(1, service.ExportRemainingBuffSeconds(10f).Count);

            Assert.AreEqual(0, service.RestoreRemainingBuffSeconds(null, float.NaN));
            Assert.AreEqual(0, service.RestoreRemainingBuffSeconds(snapshot, -1f));
            Assert.AreEqual(65f, service.GetRemainingBuffSeconds("lamp_oil", 20f), 0.01f);
            Assert.AreEqual(0f, service.GetRemainingBuffSeconds("lamp_oil", -1f));
            Assert.AreEqual(0, service.EvaluateActiveModifiers(-1f).ActiveBuffCount);
            Assert.IsEmpty(service.ExportRemainingBuffSeconds(-1f));

            // A valid empty restore still clears previous buffs, as before.
            Assert.AreEqual(0, service.RestoreRemainingBuffSeconds(null, 20f));
            Assert.AreEqual(0, service.EvaluateActiveModifiers(20f).ActiveBuffCount);
        }

        [Test]
        public void ExportAndRestoreRemainingBuffSeconds_PreservesActiveBuffsAcrossSessionClockAndFiltersInvalidEntries()
        {
            var store = new Dictionary<string, int>(StringComparer.Ordinal);
            Func<string, int> read = k => store.TryGetValue(k, out int v) ? v : 0;
            Action<string, int> write = (k, v) => store[k] = v;

            var shop = new RpgWorld500xFieldBountyAndSupplyService(read, write);
            shop.AddSaltSilver(300);
            Assert.AreEqual(RpgCampSupplyPurchaseStatus.Succeeded, shop.TryPurchaseSupply("lamp_oil", 1));
            Assert.AreEqual(RpgCampSupplyPurchaseStatus.Succeeded, shop.TryPurchaseSupply("flare", 1));

            var sourceSvc = new RpgWorld500xFieldSupplyUseService(read, write);
            Assert.IsTrue(sourceSvc.TryConsumeSupply("lamp_oil", 10f).Succeeded);
            Assert.IsTrue(sourceSvc.TryConsumeSupply("flare", 10f).Succeeded);

            // At t=25s, lamp_oil has 75s left and flare has 30s left.
            Dictionary<string, float> snapshot = sourceSvc.ExportRemainingBuffSeconds(25f);
            Assert.AreEqual(2, snapshot.Count);
            Assert.AreEqual(75f, snapshot["lamp_oil"], 0.01f);
            Assert.AreEqual(30f, snapshot["flare"], 0.01f);

            // Inject invalid entries and restore onto a fresh service at a new session clock t=500s.
            snapshot["unknown_item"] = 50f;
            snapshot["damp_cloth"] = -10f;
            snapshot["iron_clamps"] = float.NaN;

            var restoredSvc = new RpgWorld500xFieldSupplyUseService(read, write);
            int restoredCount = restoredSvc.RestoreRemainingBuffSeconds(snapshot, nowSeconds: 500f);
            Assert.AreEqual(2, restoredCount);
            Assert.AreEqual(75f, restoredSvc.GetRemainingBuffSeconds("lamp_oil", 500f), 0.01f);
            Assert.AreEqual(30f, restoredSvc.GetRemainingBuffSeconds("flare", 500f), 0.01f);
            Assert.AreEqual(0f, restoredSvc.GetRemainingBuffSeconds("damp_cloth", 500f), 0.01f);
            Assert.AreEqual(2, restoredSvc.EvaluateActiveModifiers(500f).ActiveBuffCount);
        }
    }
}
