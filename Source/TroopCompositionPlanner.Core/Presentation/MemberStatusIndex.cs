using System;
using System.Collections.Generic;
using System.Linq;
using TroopCompositionPlanner.Core.Classification;
using TroopCompositionPlanner.Core.Models;

namespace TroopCompositionPlanner.Core.Presentation
{
    public sealed class MemberStatusRow
    {
        public RosterEntry Entry { get; }
        public TroopClassification Classification { get; }
        public TroopStatus Status => Classification.Status;
        public bool IsVisible => Status != TroopStatus.Hero && Entry.Count > 0;
        public int AssignedCount { get; }
        public int UnassignedCount => Status == TroopStatus.Ambiguous ? Entry.Count - AssignedCount : 0;
        public int FreeSlots { get; }
        public int FreeOccupation { get; }
        public int FreeOverflow => Math.Max(0, FreeOccupation - FreeSlots);
        public bool IsIncomplete { get; }
        public bool IsOverTarget { get; }

        internal MemberStatusRow(ClassifiedRosterEntry member, int assignedCount, CompositionResult result, bool incomplete, bool isOverTarget)
        {
            Entry = member.Entry; Classification = member.Classification; AssignedCount = assignedCount;
            IsIncomplete = incomplete; IsOverTarget = isOverTarget;
            if (Status == TroopStatus.NonTarget) { FreeSlots = result.Quotas.FreeSlots; FreeOccupation = result.FreeOccupation; }
        }

        internal bool Matches(ClassifiedRosterEntry other, int assigned, CompositionResult result, bool incomplete, bool isOverTarget) =>
            Entry.Count == other.Entry.Count && Entry.WoundedCount == other.Entry.WoundedCount &&
            Status == other.Classification.Status && AssignedCount == assigned && IsIncomplete == incomplete && IsOverTarget == isOverTarget &&
            (Status != TroopStatus.NonTarget || (FreeSlots == result.Quotas.FreeSlots && FreeOccupation == result.FreeOccupation)) &&
            Classification.ReachableTargetIds.SequenceEqual(other.Classification.ReachableTargetIds, StringComparer.Ordinal);
    }

    // One index per calculated snapshot, never one catalog/roster scan per bound UI row.
    // Prisoner entries are deliberately excluded. Null data removes every stale member marker.
    public sealed class MemberStatusIndex
    {
        private Dictionary<string, MemberStatusRow> rows = new Dictionary<string, MemberStatusRow>(StringComparer.Ordinal);
        private Dictionary<string, TargetResult> targets = new Dictionary<string, TargetResult>(StringComparer.Ordinal);
        private Dictionary<string, Dictionary<string, int>> directions = new Dictionary<string, Dictionary<string, int>>(StringComparer.Ordinal);
        public CompositionResult Result { get; private set; }
        public long Revision { get; private set; }
        public int Count => rows.Count;

        // Always advances Result; returns true only when member badges/hints need publication.
        public bool SetResult(CompositionResult result)
        {
            if (ReferenceEquals(Result, result)) return false;
            if (result == null) { Clear(); return true; }
            bool changed = Result == null || rows.Count != result.Members.Count || targets.Count != result.Targets.Count;
            var assigned = new Dictionary<string, int>(StringComparer.Ordinal);
            var nextDirections = new Dictionary<string, Dictionary<string, int>>(StringComparer.Ordinal);
            foreach (var allocation in result.TrainingAllocation.Allocations)
            {
                int count; assigned.TryGetValue(allocation.SourceTroopId, out count);
                assigned[allocation.SourceTroopId] = checked(count + allocation.Count);
                Dictionary<string, int> source;
                if (FindAssignedCount(allocation.SourceTroopId, allocation.TargetTroopId) != allocation.Count) changed = true;
                if (!nextDirections.TryGetValue(allocation.SourceTroopId, out source))
                { source = new Dictionary<string, int>(StringComparer.Ordinal); nextDirections.Add(allocation.SourceTroopId, source); }
                source.Add(allocation.TargetTroopId, allocation.Count);
            }
            bool incomplete = !result.IsComplete;
            var overTargets = new HashSet<string>(result.Targets.Where(t => t.Excess > 0).Select(t => t.TroopId), StringComparer.Ordinal);
            var next = new Dictionary<string, MemberStatusRow>(StringComparer.Ordinal);
            foreach (var member in result.Members)
            {
                int count; assigned.TryGetValue(member.Entry.TroopId, out count);
                bool over = false;
                var status = member.Classification.Status;
                if (status == TroopStatus.Target || status == TroopStatus.Training)
                    over = overTargets.Contains(member.Classification.ReachableTargetIds[0]);
                else if (status == TroopStatus.Ambiguous) {
                    Dictionary<string, int> shares;
                    over = nextDirections.TryGetValue(member.Entry.TroopId, out shares) && shares.Keys.Any(overTargets.Contains);
                }
                MemberStatusRow old;
                var row = rows.TryGetValue(member.Entry.TroopId, out old) && old.Matches(member, count, result, incomplete, over)
                    ? old : new MemberStatusRow(member, count, result, incomplete, over);
                if (!ReferenceEquals(row, old)) changed = true;
                next.Add(member.Entry.TroopId, row);
            }
            var nextTargets = new Dictionary<string, TargetResult>(StringComparer.Ordinal);
            foreach (var target in result.Targets)
            {
                TargetResult old;
                if (!targets.TryGetValue(target.TroopId, out old) || !SameTarget(old, target)) changed = true;
                nextTargets.Add(target.TroopId, target);
            }
            rows = next; targets = nextTargets; directions = nextDirections; Result = result;
            if (changed) Revision++;
            return changed;
        }

        private static bool SameTarget(TargetResult a, TargetResult b) => a.Percentage == b.Percentage && a.Quota == b.Quota &&
            a.IsAvailable == b.IsAvailable && a.ActiveCount == b.ActiveCount && a.TrainingCount == b.TrainingCount &&
            a.Deficit == b.Deficit && a.FinalTroopDeficit == b.FinalTroopDeficit && a.Excess == b.Excess;

        public MemberStatusRow Find(string troopId)
        { MemberStatusRow row; return troopId != null && rows.TryGetValue(troopId, out row) ? row : null; }
        public TargetResult FindTarget(string troopId)
        { TargetResult target; return troopId != null && targets.TryGetValue(troopId, out target) ? target : null; }
        public int FindAssignedCount(string sourceId, string targetId)
        {
            Dictionary<string, int> source; int count;
            return sourceId != null && targetId != null && directions.TryGetValue(sourceId, out source) &&
                source.TryGetValue(targetId, out count) ? count : 0;
        }
        public void Clear()
        { if (Result != null) Revision++; rows.Clear(); targets.Clear(); directions.Clear(); Result = null; }
    }
}
