using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace Rpg.Runtime
{
    public enum RpgFieldSupplyUseStatus : byte
    {
        Succeeded = 0,
        UnknownItem = 1,
        NotOwned = 2,
        InvalidTimestamp = 3,
        InventoryWriteFailed = 4,
        ConsumptionInProgress = 5,
        TimedBuffLimitReached = 6,
        InventoryChanged = 7
    }

    public readonly struct RpgMapFieldSupplySlotReadout
    {
        public RpgMapFieldSupplySlotReadout(
            string itemId,
            string displayNameZh,
            int ownedCount,
            int maxStock,
            float remainingBuffSeconds)
        {
            ItemId = itemId ?? string.Empty;
            DisplayNameZh = displayNameZh ?? string.Empty;
            OwnedCount = ownedCount;
            MaxStock = maxStock;
            RemainingBuffSeconds = remainingBuffSeconds;
        }

        public string ItemId { get; }
        public string DisplayNameZh { get; }
        public int OwnedCount { get; }
        public int MaxStock { get; }
        public float RemainingBuffSeconds { get; }
        public bool IsBuffActive => RemainingBuffSeconds > 0f;
        public bool CanUseNow => OwnedCount > 0;
    }

    public readonly struct RpgMapFieldSupplyInventorySummary
    {
        public RpgMapFieldSupplyInventorySummary(
            int totalOwnedItems,
            int distinctOwnedKinds,
            int activeBuffCount,
            string activeBuffSummaryZh,
            IReadOnlyList<RpgMapFieldSupplySlotReadout> slots,
            string summaryZh)
        {
            TotalOwnedItems = totalOwnedItems;
            DistinctOwnedKinds = distinctOwnedKinds;
            ActiveBuffCount = activeBuffCount;
            ActiveBuffSummaryZh = activeBuffSummaryZh ?? string.Empty;
            Slots = slots ?? Array.Empty<RpgMapFieldSupplySlotReadout>();
            SummaryZh = summaryZh ?? string.Empty;
        }

        public int TotalOwnedItems { get; }
        public int DistinctOwnedKinds { get; }
        public int ActiveBuffCount { get; }
        public string ActiveBuffSummaryZh { get; }
        public IReadOnlyList<RpgMapFieldSupplySlotReadout> Slots { get; }
        public string SummaryZh { get; }
    }

    public readonly struct RpgMapActiveSupplyBuffModifiers
    {
        public RpgMapActiveSupplyBuffModifiers(
            float lanternHaloMultiplier,
            float patrolNoiseMultiplier,
            float patrolDetectionMultiplier,
            float shortcutRepairSpeedMultiplier,
            int activeBuffCount,
            string activeBuffSummaryZh)
        {
            LanternHaloMultiplier = lanternHaloMultiplier;
            PatrolNoiseMultiplier = patrolNoiseMultiplier;
            PatrolDetectionMultiplier = patrolDetectionMultiplier;
            ShortcutRepairSpeedMultiplier = shortcutRepairSpeedMultiplier;
            ActiveBuffCount = activeBuffCount;
            ActiveBuffSummaryZh = activeBuffSummaryZh ?? string.Empty;
        }

        public float LanternHaloMultiplier { get; }
        public float PatrolNoiseMultiplier { get; }
        public float PatrolDetectionMultiplier { get; }
        public float ShortcutRepairSpeedMultiplier { get; }
        public int ActiveBuffCount { get; }
        public string ActiveBuffSummaryZh { get; }

        public static RpgMapActiveSupplyBuffModifiers Neutral =>
            new RpgMapActiveSupplyBuffModifiers(1f, 1f, 1f, 1f, 0, string.Empty);
    }

    public readonly struct RpgMapFieldSupplyUseResult
    {
        public RpgMapFieldSupplyUseResult(
            RpgFieldSupplyUseStatus status,
            string itemId,
            string itemNameZh,
            int remainingOwnedCount,
            float buffDurationSeconds,
            int partyHealPercent,
            string feedbackBannerZh)
        {
            Status = status;
            ItemId = itemId ?? string.Empty;
            ItemNameZh = itemNameZh ?? string.Empty;
            RemainingOwnedCount = remainingOwnedCount;
            BuffDurationSeconds = buffDurationSeconds;
            PartyHealPercent = partyHealPercent;
            FeedbackBannerZh = feedbackBannerZh ?? string.Empty;
        }

        public RpgFieldSupplyUseStatus Status { get; }
        public string ItemId { get; }
        public string ItemNameZh { get; }
        public int RemainingOwnedCount { get; }
        public float BuffDurationSeconds { get; }
        public int PartyHealPercent { get; }
        public string FeedbackBannerZh { get; }
        public bool Succeeded => Status == RpgFieldSupplyUseStatus.Succeeded;
    }

    /// <summary>
    /// Consumes owned camp supplies (gauze, rations, lamp_oil, damp_cloth, flare,
    /// iron_clamps) in the world-map field, decrementing persisted OwnedCountKey stock
    /// and activating deterministic timed exploration buffs or party recovery.
    /// </summary>
    public sealed class RpgMapFieldSupplyUseService
    {
        private const float MaxPersistableBuffSeconds = 3600f;
        // Multiple field supply services can share one persisted inventory.
        // Reserve before synchronous callbacks across instances, just as the
        // existing purchase and milestone settlement guards do.
        [ThreadStatic] private static bool _consumeInProgress;

        private readonly Func<string, int> _getInt;
        private readonly Action<string, int> _setInt;
        private readonly Action<string, int> _onPartyHealPercent;
        private readonly Dictionary<string, RpgMapCampSupplyItemDef> _itemsById =
            new Dictionary<string, RpgMapCampSupplyItemDef>(StringComparer.Ordinal);
        private readonly Dictionary<string, float> _buffExpiryByItemId =
            new Dictionary<string, float>(StringComparer.Ordinal);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            _consumeInProgress = false;
        }

        public RpgMapFieldSupplyUseService(
            Func<string, int> getInt = null,
            Action<string, int> setInt = null,
            Action<string, int> onPartyHealPercent = null)
        {
            _getInt = getInt ?? (_ => 0);
            _setInt = setInt ?? ((_, __) => { });
            _onPartyHealPercent = onPartyHealPercent;

            IReadOnlyList<RpgMapCampSupplyItemDef> supplies =
                RpgMapBountyAndSupplyCatalog.GetCampSupplies();
            for (int i = 0; i < supplies.Count; i++)
            {
                _itemsById[supplies[i].Id] = supplies[i];
            }
        }

        public int GetOwnedCount(string itemId)
        {
            if (string.IsNullOrEmpty(itemId) || !_itemsById.TryGetValue(itemId, out RpgMapCampSupplyItemDef item))
            {
                return 0;
            }

            return Math.Max(0, _getInt(item.OwnedCountKey));
        }

        public bool HasUsableSupply(string itemId)
        {
            return GetOwnedCount(itemId) > 0;
        }

        public float GetRemainingBuffSeconds(string itemId, float nowSeconds)
        {
            if (string.IsNullOrEmpty(itemId) || !IsFinite(nowSeconds) || nowSeconds < 0f ||
                !_buffExpiryByItemId.TryGetValue(itemId, out float expiry))
            {
                return 0f;
            }

            return Mathf.Max(0f, expiry - nowSeconds);
        }

        public RpgMapFieldSupplyInventorySummary BuildInventorySnapshot(float nowSeconds)
        {
            IReadOnlyList<RpgMapCampSupplyItemDef> supplies =
                RpgMapBountyAndSupplyCatalog.GetCampSupplies();
            var slots = new List<RpgMapFieldSupplySlotReadout>(supplies.Count);
            // Imported inventory counts can individually reach int.MaxValue.
            // Keep the existing public int total without overflowing the aggregate.
            long totalOwnedCount = 0;
            int distinctOwned = 0;

            for (int i = 0; i < supplies.Count; i++)
            {
                RpgMapCampSupplyItemDef item = supplies[i];
                int owned = Math.Max(0, _getInt(item.OwnedCountKey));
                if (owned > 0)
                {
                    totalOwnedCount += owned;
                    distinctOwned++;
                }

                float remaining = GetRemainingBuffSeconds(item.Id, nowSeconds);
                slots.Add(new RpgMapFieldSupplySlotReadout(
                    item.Id,
                    item.DisplayNameZh,
                    owned,
                    item.MaxStock,
                    remaining));
            }

            RpgMapActiveSupplyBuffModifiers mods = EvaluateActiveModifiers(nowSeconds);
            string buffSegment = mods.ActiveBuffCount > 0
                ? string.Format(RpgUiLocalization.Get("map.field.supply.inventory.buffs", RpgUiLocalization.Chinese),
                    mods.ActiveBuffCount, mods.ActiveBuffSummaryZh)
                : RpgUiLocalization.Get("map.field.supply.inventory.no_buffs", RpgUiLocalization.Chinese);
            int totalOwned = (int)Math.Min(int.MaxValue, totalOwnedCount);
            string totalOwnedZh = totalOwnedCount > int.MaxValue
                ? totalOwned + "+" : totalOwned.ToString();
            string summaryZh = string.Format(RpgUiLocalization.Get("map.field.supply.inventory.summary", RpgUiLocalization.Chinese),
                totalOwnedZh, distinctOwned, supplies.Count, buffSegment);

            return new RpgMapFieldSupplyInventorySummary(
                totalOwned,
                distinctOwned,
                mods.ActiveBuffCount,
                mods.ActiveBuffSummaryZh,
                slots,
                summaryZh);
        }

        public RpgMapFieldSupplyUseResult TryConsumeSupply(string itemId, float nowSeconds)
        {
            if (!IsFinite(nowSeconds) || nowSeconds < 0f)
            {
                return new RpgMapFieldSupplyUseResult(
                    RpgFieldSupplyUseStatus.InvalidTimestamp, itemId, string.Empty, 0, 0f, 0,
                    RpgUiLocalization.Get("map.field.supply.use.invalid_timestamp", RpgUiLocalization.Chinese));
            }

            if (string.IsNullOrEmpty(itemId) || !_itemsById.TryGetValue(itemId, out RpgMapCampSupplyItemDef item))
            {
                return new RpgMapFieldSupplyUseResult(
                    RpgFieldSupplyUseStatus.UnknownItem, itemId, string.Empty, 0, 0f, 0,
                    RpgUiLocalization.Get("map.field.supply.use.unknown_item", RpgUiLocalization.Chinese));
            }

            // A synchronous storage or effect callback must not start another
            // consumption while this transaction owns the inventory debit.
            if (_consumeInProgress)
            {
                return new RpgMapFieldSupplyUseResult(
                    RpgFieldSupplyUseStatus.ConsumptionInProgress, item.Id, item.DisplayNameZh,
                    0, 0f, 0, RpgUiLocalization.Get("map.field.supply.use.in_progress", RpgUiLocalization.Chinese));
            }

            _consumeInProgress = true;
            try
            {
                int owned = GetOwnedCount(itemId);
                if (owned <= 0)
                {
                    return new RpgMapFieldSupplyUseResult(
                        RpgFieldSupplyUseStatus.NotOwned, item.Id, item.DisplayNameZh, 0, 0f, 0,
                        string.Format(RpgUiLocalization.Get("map.field.supply.use.not_owned", RpgUiLocalization.Chinese), item.DisplayNameZh));
                }

                ResolveEffect(item.Id, out float durationSeconds, out int healPercent, out string effectCaptionZh);
                float nextExpiry = 0f;
                if (durationSeconds > 0f)
                {
                    float baseStart = _buffExpiryByItemId.TryGetValue(item.Id, out float prevExpiry) && prevExpiry > nowSeconds
                        ? prevExpiry
                        : nowSeconds;
                    nextExpiry = baseStart + durationSeconds;
                    // Do not charge for a timed effect that cannot be represented by
                    // the clock or fully preserved by the existing save restore cap.
                    if (!IsFinite(nextExpiry) || nextExpiry <= baseStart)
                    {
                        return new RpgMapFieldSupplyUseResult(
                            RpgFieldSupplyUseStatus.InvalidTimestamp, item.Id, item.DisplayNameZh,
                            owned, 0f, 0, RpgUiLocalization.Get("map.field.supply.use.clock_unavailable", RpgUiLocalization.Chinese));
                    }

                    if (nextExpiry - nowSeconds > MaxPersistableBuffSeconds)
                    {
                        return new RpgMapFieldSupplyUseResult(
                            RpgFieldSupplyUseStatus.TimedBuffLimitReached, item.Id, item.DisplayNameZh,
                            owned, 0f, 0, RpgUiLocalization.Get("map.field.supply.use.buff_limit", RpgUiLocalization.Chinese));
                    }
                }

                // A newer authoritative inventory sample invalidates the
                // debit calculated above. Preserve that stock and let the
                // player retry instead of overwriting an intervening change.
                int currentOwned = _getInt(item.OwnedCountKey);
                if (currentOwned != owned)
                {
                    return new RpgMapFieldSupplyUseResult(
                        RpgFieldSupplyUseStatus.InventoryChanged, item.Id, item.DisplayNameZh,
                        Math.Max(0, currentOwned), 0f, 0, RpgUiLocalization.Get("map.field.supply.use.inventory_changed", RpgUiLocalization.Chinese));
                }

                int remaining = owned - 1;
                _setInt(item.OwnedCountKey, remaining);
                // Only award effects after the authoritative inventory confirms
                // the debit. Read-only or disconnected adapters must fail closed.
                int confirmedRemaining = _getInt(item.OwnedCountKey);
                if (confirmedRemaining != remaining)
                {
                    // A rejected or partial debit must not silently consume stock
                    // without an effect. Compare raw values: a negative stored
                    // count is not a confirmed final-item debit to zero.
                    if (confirmedRemaining != owned)
                    {
                        _setInt(item.OwnedCountKey, owned);
                        confirmedRemaining = _getInt(item.OwnedCountKey);
                    }

                    string feedback = confirmedRemaining == owned
                        ? RpgUiLocalization.Get("map.field.supply.use.debit_unconfirmed", RpgUiLocalization.Chinese)
                        : RpgUiLocalization.Get("map.field.supply.use.restore_unconfirmed", RpgUiLocalization.Chinese);
                    return new RpgMapFieldSupplyUseResult(
                        RpgFieldSupplyUseStatus.InventoryWriteFailed, item.Id, item.DisplayNameZh,
                        Math.Max(0, confirmedRemaining), 0f, 0, feedback);
                }

                if (healPercent > 0)
                {
                    _onPartyHealPercent?.Invoke(item.Id, healPercent);
                }

                if (durationSeconds > 0f)
                {
                    _buffExpiryByItemId[item.Id] = nextExpiry;
                }

                string banner = string.Format(RpgUiLocalization.Get("map.field.supply.use.succeeded", RpgUiLocalization.Chinese),
                    item.DisplayNameZh, effectCaptionZh, remaining);

                return new RpgMapFieldSupplyUseResult(
                    RpgFieldSupplyUseStatus.Succeeded,
                    item.Id,
                    item.DisplayNameZh,
                    remaining,
                    durationSeconds,
                    healPercent,
                    banner);
            }
            finally
            {
                _consumeInProgress = false;
            }
        }

        public RpgMapActiveSupplyBuffModifiers EvaluateActiveModifiers(float nowSeconds)
        {
            if (!IsFinite(nowSeconds) || nowSeconds < 0f)
            {
                return RpgMapActiveSupplyBuffModifiers.Neutral;
            }

            float lantern = 1f;
            float noise = 1f;
            float detection = 1f;
            float repair = 1f;
            int activeCount = 0;
            var sb = new StringBuilder(96);

            if (GetRemainingBuffSeconds("lamp_oil", nowSeconds) > 0f)
            {
                lantern *= 1.35f;
                activeCount++;
                AppendTag(sb, RpgUiLocalization.Get("map.field.supply.buff.lamp_oil", RpgUiLocalization.Chinese), GetRemainingBuffSeconds("lamp_oil", nowSeconds));
            }

            if (GetRemainingBuffSeconds("damp_cloth", nowSeconds) > 0f)
            {
                noise *= 0.65f;
                activeCount++;
                AppendTag(sb, RpgUiLocalization.Get("map.field.supply.buff.damp_cloth", RpgUiLocalization.Chinese), GetRemainingBuffSeconds("damp_cloth", nowSeconds));
            }

            if (GetRemainingBuffSeconds("flare", nowSeconds) > 0f)
            {
                detection *= 0.78f;
                lantern *= 1.15f;
                activeCount++;
                AppendTag(sb, RpgUiLocalization.Get("map.field.supply.buff.flare", RpgUiLocalization.Chinese), GetRemainingBuffSeconds("flare", nowSeconds));
            }

            if (GetRemainingBuffSeconds("iron_clamps", nowSeconds) > 0f)
            {
                repair *= 1.50f;
                activeCount++;
                AppendTag(sb, RpgUiLocalization.Get("map.field.supply.buff.iron_clamps", RpgUiLocalization.Chinese), GetRemainingBuffSeconds("iron_clamps", nowSeconds));
            }

            return new RpgMapActiveSupplyBuffModifiers(
                Mathf.Clamp(lantern, 1f, 1.80f),
                Mathf.Clamp(noise, 0.50f, 1f),
                Mathf.Clamp(detection, 0.65f, 1f),
                Mathf.Clamp(repair, 1f, 2f),
                activeCount,
                sb.ToString());
        }

        public Dictionary<string, float> ExportRemainingBuffSeconds(float nowSeconds)
        {
            var snapshot = new Dictionary<string, float>(StringComparer.Ordinal);
            if (!IsFinite(nowSeconds) || nowSeconds < 0f)
            {
                return snapshot;
            }

            foreach (KeyValuePair<string, float> kv in _buffExpiryByItemId)
            {
                float remaining = kv.Value - nowSeconds;
                if (remaining > 0f && IsFinite(remaining))
                {
                    snapshot[kv.Key] = remaining;
                }
            }

            return snapshot;
        }

        public int RestoreRemainingBuffSeconds(
            IReadOnlyDictionary<string, float> remainingByItemId,
            float nowSeconds,
            bool clearExisting = true)
        {
            // Reject an invalid session clock before changing live buff state.
            if (!IsFinite(nowSeconds) || nowSeconds < 0f)
            {
                return 0;
            }

            if (clearExisting)
            {
                _buffExpiryByItemId.Clear();
            }

            if (remainingByItemId == null)
            {
                return 0;
            }

            int restored = 0;
            foreach (KeyValuePair<string, float> kv in remainingByItemId)
            {
                if (string.IsNullOrEmpty(kv.Key) || !_itemsById.ContainsKey(kv.Key))
                {
                    continue;
                }

                if (!IsFinite(kv.Value) || kv.Value <= 0f)
                {
                    continue;
                }

                // Immediate healing supplies never have a timed field effect.
                ResolveEffect(kv.Key, out float durationSeconds, out _, out _);
                if (durationSeconds <= 0f)
                {
                    continue;
                }

                float clamped = Mathf.Min(kv.Value, MaxPersistableBuffSeconds);
                _buffExpiryByItemId[kv.Key] = nowSeconds + clamped;
                restored++;
            }

            return restored;
        }

        public void ClearActiveBuffs()
        {
            _buffExpiryByItemId.Clear();
        }

        internal string PreviewEffectZh(string itemId)
        {
            if (string.IsNullOrEmpty(itemId) || !_itemsById.TryGetValue(itemId, out var item))
                return string.Empty;

            ResolveEffect(item.Id, out _, out _, out string caption);
            return string.Format(RpgUiLocalization.Get("map.field.supply.preview", RpgUiLocalization.Chinese), item.DisplayNameZh, caption);
        }

        internal static void ResolveEffect(
            string itemId,
            out float durationSeconds,
            out int healPercent,
            out string captionZh)
        {
            switch (itemId)
            {
                case "gauze":
                    durationSeconds = 0f;
                    healPercent = 25;
                    captionZh = string.Format(RpgUiLocalization.Get("map.field.supply.effect.gauze", RpgUiLocalization.Chinese), healPercent);
                    break;
                case "rations":
                    durationSeconds = 0f;
                    healPercent = 35;
                    captionZh = string.Format(RpgUiLocalization.Get("map.field.supply.effect.rations", RpgUiLocalization.Chinese), healPercent);
                    break;
                case "lamp_oil":
                    durationSeconds = 90f;
                    healPercent = 0;
                    captionZh = string.Format(RpgUiLocalization.Get("map.field.supply.effect.lamp_oil", RpgUiLocalization.Chinese), 90);
                    break;
                case "damp_cloth":
                    durationSeconds = 60f;
                    healPercent = 0;
                    captionZh = string.Format(RpgUiLocalization.Get("map.field.supply.effect.damp_cloth", RpgUiLocalization.Chinese), 60);
                    break;
                case "flare":
                    durationSeconds = 45f;
                    healPercent = 0;
                    captionZh = string.Format(RpgUiLocalization.Get("map.field.supply.effect.flare", RpgUiLocalization.Chinese), 45);
                    break;
                case "iron_clamps":
                    durationSeconds = 120f;
                    healPercent = 0;
                    captionZh = string.Format(RpgUiLocalization.Get("map.field.supply.effect.iron_clamps", RpgUiLocalization.Chinese), 120);
                    break;
                default:
                    durationSeconds = 0f;
                    healPercent = 0;
                    captionZh = RpgUiLocalization.Get("map.field.supply.effect.default", RpgUiLocalization.Chinese);
                    break;
            }
        }

        private static void AppendTag(StringBuilder sb, string label, float seconds)
        {
            if (sb.Length > 0)
            {
                sb.Append(RpgUiLocalization.Get("map.field.supply.buff.separator", RpgUiLocalization.Chinese));
            }

            sb.Append(label).Append(' ').Append(Mathf.CeilToInt(seconds)).Append('s');
        }

        private static bool IsFinite(float v) => !float.IsNaN(v) && !float.IsInfinity(v);
    }
}
