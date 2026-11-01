using System;
using System.Collections.Generic;
using System.Linq;
using TroopCompositionPlanner.Core.Classification;
using TroopCompositionPlanner.Core.Models;

namespace TroopCompositionPlanner.Core.Presentation
{
    // No quantities: a moved or recreated native row can borrow identity without borrowing counts.
    public sealed class TroopIdentity
    {
        public TroopClassification Classification { get; }
        public bool HasPositiveRatio { get; }
        public TroopStatus Status => Classification.Status;
        public bool IsVisible(bool prisoner) => Status != TroopStatus.Hero && (!prisoner || Status != TroopStatus.NonTarget);
        internal TroopIdentity(TroopClassification classification, bool positive)
        { Classification = classification; HasPositiveRatio = positive; }
        internal bool Matches(TroopClassification classification, bool positive) => HasPositiveRatio == positive &&
            Status == classification.Status && Classification.ReachableTargetIds.SequenceEqual(classification.ReachableTargetIds, StringComparer.Ordinal);
    }

    // Bounded to IDs in the last published two-sided snapshot. Rebuilt only on publication.
    public sealed class RosterIdentityCache
    {
        private readonly Dictionary<string, TroopIdentity> identities = new Dictionary<string, TroopIdentity>(StringComparer.Ordinal);
        public int Count => identities.Count;
        public TroopIdentity Find(string id) { TroopIdentity value; return id != null && identities.TryGetValue(id, out value) ? value : null; }
        public RosterIdentityCache(CompositionResult player, TransferRosterResult transfer, RosterIdentityCache previous = null)
        {
            if (player == null) throw new ArgumentNullException(nameof(player));
            var positive = new HashSet<string>(player.Targets.Where(t => t.Percentage > 0).Select(t => t.TroopId), StringComparer.Ordinal);
            foreach (var row in player.Members.Concat(player.Prisoners.Entries))
                Add(row.Entry, row.Classification, positive, previous);
            if (transfer != null) foreach (var row in transfer.IdentitySources)
                Add(row.Entry, row.Classification, positive, previous);
        }
        private void Add(RosterEntry entry, TroopClassification classification, HashSet<string> positive, RosterIdentityCache previous)
        {
            if (entry.IsHero || classification.Status == TroopStatus.Hero || entry.Count <= 0 || identities.ContainsKey(entry.TroopId)) return;
            bool weighted = classification.ReachableTargetIds.Any(positive.Contains);
            var old = previous?.Find(entry.TroopId);
            identities.Add(entry.TroopId, old != null && old.Matches(classification, weighted) ? old : new TroopIdentity(classification, weighted));
        }
    }
}
