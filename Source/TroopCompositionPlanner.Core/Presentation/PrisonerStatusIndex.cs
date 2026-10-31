using System;
using System.Collections.Generic;
using System.Linq;
using TroopCompositionPlanner.Core.Classification;
using TroopCompositionPlanner.Core.Models;

namespace TroopCompositionPlanner.Core.Presentation
{
    public sealed class PrisonerStatusRow
    {
        public RosterEntry Entry { get; }
        public TroopClassification Classification { get; }
        public TroopStatus Status => Classification.Status;
        // Non-target prisoners stay visually neutral. Heroes never receive a composition badge.
        public bool IsVisible => Entry.Count > 0 && Status != TroopStatus.Hero && Status != TroopStatus.NonTarget;
        public bool IsPotentialReinforcement => Status == TroopStatus.Target || Status == TroopStatus.Training || Status == TroopStatus.Ambiguous;
        public int? CurrentlyRecruitableCount => null;

        internal PrisonerStatusRow(ClassifiedRosterEntry prisoner)
        { Entry = prisoner.Entry; Classification = prisoner.Classification; }
        internal bool Matches(ClassifiedRosterEntry other) => Entry.Count == other.Entry.Count &&
            Entry.WoundedCount == other.Entry.WoundedCount && Status == other.Classification.Status &&
            Classification.ReachableTargetIds.SequenceEqual(other.Classification.ReachableTargetIds, StringComparer.Ordinal);
    }

    // Prisoner-only projection: no member quotas, deficits, assignment counts or roster operations.
    public sealed class PrisonerStatusIndex
    {
        private Dictionary<string, PrisonerStatusRow> rows = new Dictionary<string, PrisonerStatusRow>(StringComparer.Ordinal);
        public PrisonerResult Result { get; private set; }
        public long Revision { get; private set; }
        public int Count => rows.Count;

        // A new parent composition/member result need not invalidate unchanged prisoner badges.
        public bool SetResult(PrisonerResult result)
        {
            if (ReferenceEquals(Result, result)) return false;
            if (result == null) { Clear(); return true; }
            bool changed = Result == null || rows.Count != result.Entries.Count;
            var next = new Dictionary<string, PrisonerStatusRow>(StringComparer.Ordinal);
            foreach (var prisoner in result.Entries)
            {
                PrisonerStatusRow old;
                var row = rows.TryGetValue(prisoner.Entry.TroopId, out old) && old.Matches(prisoner)
                    ? old : new PrisonerStatusRow(prisoner);
                if (!ReferenceEquals(row, old)) changed = true;
                next.Add(prisoner.Entry.TroopId, row);
            }
            rows = next; Result = result;
            if (changed) Revision++;
            return changed;
        }

        public PrisonerStatusRow Find(string troopId)
        { PrisonerStatusRow row; return troopId != null && rows.TryGetValue(troopId, out row) ? row : null; }
        public void Clear() { if (Result != null) Revision++; rows.Clear(); Result = null; }
    }
}
