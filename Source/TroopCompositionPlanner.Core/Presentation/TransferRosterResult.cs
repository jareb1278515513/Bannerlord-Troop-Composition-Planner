using System;
using System.Collections.Generic;
using System.Linq;
using TroopCompositionPlanner.Core.Classification;
using TroopCompositionPlanner.Core.Models;

namespace TroopCompositionPlanner.Core.Presentation
{
    // Identity only: never computes quotas or assigns outside troops to the player's composition.
    public sealed class TransferStatusRow
    {
        public RosterEntry Entry { get; }
        public TroopClassification Classification { get; }
        public bool HasPositiveRatio { get; }
        public bool IsVisible(bool prisoner) => Entry.Count > 0 && Classification.Status != TroopStatus.Hero &&
            (!prisoner || Classification.Status != TroopStatus.NonTarget);
        internal TransferStatusRow(RosterEntry entry, TroopClassification classification, bool positive)
        { Entry = entry; Classification = classification; HasPositiveRatio = positive; }
        internal bool Matches(RosterEntry entry, TroopClassification classification, bool positive) =>
            Entry.Count == entry.Count && Entry.WoundedCount == entry.WoundedCount && Entry.IsHero == entry.IsHero &&
            Classification.Status == classification.Status && HasPositiveRatio == positive &&
            Classification.ReachableTargetIds.SequenceEqual(classification.ReachableTargetIds, StringComparer.Ordinal);
    }

    public sealed class TransferRosterResult
    {
        private readonly Dictionary<string, TransferStatusRow> members, prisoners;
        public long MemberRevision { get; }
        public long PrisonerRevision { get; }
        public bool HasPrisoners => prisoners.Count > 0;
        public IEnumerable<TransferStatusRow> IdentitySources => members.Values.Concat(prisoners.Values);
        public bool HasSameMembers(TransferRosterResult other) => other != null && ReferenceEquals(members, other.members);
        public bool HasSamePrisoners(TransferRosterResult other) => other != null && ReferenceEquals(prisoners, other.prisoners);
        public TransferStatusRow Find(string id, bool prisoner)
        { TransferStatusRow row; return id != null && (prisoner ? prisoners : members).TryGetValue(id, out row) ? row : null; }
        internal TransferRosterResult(CompositionPreset preset, TroopClassifier classifier, RosterSnapshot members,
            RosterSnapshot prisoners, TransferRosterResult previous)
        {
            if (members == null || prisoners == null) throw new ArgumentNullException(nameof(members));
            var positive = new HashSet<string>(preset.Targets.Where(t => t.Percentage > 0).Select(t => t.TroopId), StringComparer.Ordinal);
            this.members = Build(members, classifier, positive, previous?.members);
            this.prisoners = Build(prisoners, classifier, positive, previous?.prisoners);
            MemberRevision = (previous?.MemberRevision ?? 0) + (ReferenceEquals(this.members, previous?.members) ? 0 : 1);
            PrisonerRevision = (previous?.PrisonerRevision ?? 0) + (ReferenceEquals(this.prisoners, previous?.prisoners) ? 0 : 1);
        }
        private static Dictionary<string, TransferStatusRow> Build(RosterSnapshot snapshot, TroopClassifier classifier,
            HashSet<string> positive, Dictionary<string, TransferStatusRow> previous)
        {
            var rows = new Dictionary<string, TransferStatusRow>(StringComparer.Ordinal);
            foreach (var entry in snapshot.Entries)
            {
                var classification = classifier.Classify(entry.TroopId, entry.IsHero);
                bool weighted = classification.ReachableTargetIds.Any(positive.Contains);
                TransferStatusRow old = null;
                previous?.TryGetValue(entry.TroopId, out old);
                rows.Add(entry.TroopId, old != null && old.Matches(entry, classification, weighted)
                    ? old : new TransferStatusRow(entry, classification, weighted));
            }
            return previous != null && rows.Count == previous.Count && rows.All(p =>
                previous.ContainsKey(p.Key) && ReferenceEquals(previous[p.Key], p.Value)) ? previous : rows;
        }
    }
}
