using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace TroopCompositionPlanner.Core.Models
{
    public sealed class TroopDefinition
    {
        public string Id { get; }
        public bool IsHero { get; }
        public bool UpgradeDataReliable { get; }
        public ReadOnlyCollection<string> UpgradeTargetIds { get; }

        // Null upgrades mean unavailable data; an empty list is a valid terminal troop.
        public TroopDefinition(string id, IEnumerable<string> upgradeTargetIds, bool isHero = false,
            bool upgradeDataReliable = true)
        {
            if (string.IsNullOrWhiteSpace(id)) throw new ArgumentException("Troop ID required.", nameof(id));
            Id = id;
            IsHero = isHero;
            UpgradeDataReliable = upgradeDataReliable && upgradeTargetIds != null;
            UpgradeTargetIds = Array.AsReadOnly((upgradeTargetIds ?? Enumerable.Empty<string>()).ToArray());
        }
    }

    public sealed class RosterEntry
    {
        public string TroopId { get; }
        public int Count { get; }
        public int WoundedCount { get; }
        public bool IsHero { get; }

        // Count already includes wounded soldiers. Prisoners must use a separate snapshot.
        public RosterEntry(string troopId, int count, int woundedCount = 0, bool isHero = false)
        {
            if (string.IsNullOrWhiteSpace(troopId)) throw new ArgumentException("Troop ID required.", nameof(troopId));
            if (count < 0) throw new ArgumentOutOfRangeException(nameof(count));
            if (woundedCount < 0 || woundedCount > count) throw new ArgumentOutOfRangeException(nameof(woundedCount));
            TroopId = troopId;
            Count = count;
            WoundedCount = woundedCount;
            IsHero = isHero;
        }
    }

    public sealed class RosterSnapshot
    {
        public ReadOnlyCollection<RosterEntry> Entries { get; }
        public int TotalCount { get; }
        public int WoundedCount { get; }

        public RosterSnapshot(IEnumerable<RosterEntry> entries)
        {
            if (entries == null) throw new ArgumentNullException(nameof(entries));
            var merged = new Dictionary<string, RosterEntry>(StringComparer.Ordinal);
            int total = 0, wounded = 0;
            foreach (var entry in entries)
            {
                if (entry == null) throw new ArgumentException("Null roster entry.", nameof(entries));
                if (entry.Count == 0) continue;
                RosterEntry previous;
                if (merged.TryGetValue(entry.TroopId, out previous))
                {
                    if (previous.IsHero != entry.IsHero) throw new ArgumentException("Conflicting hero flags.", nameof(entries));
                    merged[entry.TroopId] = new RosterEntry(entry.TroopId, checked(previous.Count + entry.Count),
                        checked(previous.WoundedCount + entry.WoundedCount), entry.IsHero);
                }
                else merged.Add(entry.TroopId, entry);
                total = checked(total + entry.Count);
                wounded = checked(wounded + entry.WoundedCount);
            }
            Entries = Array.AsReadOnly(merged.Values.OrderBy(e => e.TroopId, StringComparer.Ordinal).ToArray());
            TotalCount = total;
            WoundedCount = wounded;
        }
    }
}
