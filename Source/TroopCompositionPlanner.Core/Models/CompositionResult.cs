using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using TroopCompositionPlanner.Core.Calculations;
using TroopCompositionPlanner.Core.Classification;

namespace TroopCompositionPlanner.Core.Models
{
    public sealed class TargetResult
    {
        public string TroopId { get; }
        public int Quota { get; }
        public decimal Percentage { get; }
        public bool IsAvailable { get; }
        public int? ActiveCount { get; }
        public int? TrainingCount { get; }
        public int? EffectiveCount { get; }
        public int? Deficit { get; }
        public int? FinalTroopDeficit { get; }
        public int? Excess { get; }

        internal TargetResult(string troopId, decimal percentage, int quota, bool available, int active, int training)
        {
            TroopId = troopId; Percentage = percentage; Quota = quota; IsAvailable = available;
            if (!available) return;
            ActiveCount = active; TrainingCount = training;
            EffectiveCount = checked(active + training);
            Deficit = Math.Max(0, quota - EffectiveCount.Value);
            FinalTroopDeficit = Math.Max(0, quota - active);
            Excess = Math.Max(0, EffectiveCount.Value - quota);
        }
    }

    public sealed class ClassifiedRosterEntry
    {
        public RosterEntry Entry { get; }
        public TroopClassification Classification { get; }
        internal ClassifiedRosterEntry(RosterEntry entry, TroopClassification classification)
        {
            Entry = entry; Classification = classification;
        }
    }

    public sealed class PrisonerResult
    {
        public int TargetCount { get; }
        public int TrainingCount { get; }
        public int AmbiguousCount { get; }
        public int NonTargetCount { get; }
        public int UnresolvedCount { get; }
        public int HeroCount { get; }
        public int PotentialReinforcements => TargetCount + TrainingCount + AmbiguousCount;
        // Readiness is not derivable from an upgrade graph. No game adapter has verified it yet.
        public int? CurrentlyRecruitableCount => null;
        public ReadOnlyCollection<ClassifiedRosterEntry> Entries { get; }

        internal PrisonerResult(List<ClassifiedRosterEntry> entries)
        {
            Entries = entries.AsReadOnly();
            foreach (var item in entries)
            {
                int count = item.Entry.Count;
                switch (item.Classification.Status)
                {
                    case TroopStatus.Target: TargetCount += count; break;
                    case TroopStatus.Training: TrainingCount += count; break;
                    case TroopStatus.Ambiguous: AmbiguousCount += count; break;
                    case TroopStatus.NonTarget: NonTargetCount += count; break;
                    case TroopStatus.Unresolved: UnresolvedCount += count; break;
                    case TroopStatus.Hero: HeroCount += count; break;
                }
            }
        }
    }

    public sealed class CompositionResult
    {
        public CapacityResult Capacity { get; }
        public QuotaResult Quotas { get; }
        public ReadOnlyCollection<TargetResult> Targets { get; }
        public ReadOnlyCollection<ClassifiedRosterEntry> Members { get; }
        public PrisonerResult Prisoners { get; }
        public TrainingAllocationResult TrainingAllocation { get; }
        public ReadOnlyCollection<GraphDiagnostic> GraphDiagnostics { get; }
        public int MemberCount { get; }
        public int WoundedMemberCount { get; }
        public int NonTargetCount { get; }
        public int UnassignedAmbiguousCount { get; }
        public int UnresolvedMemberCount { get; }
        public int FreeOccupation { get; }
        public int RemainingFreeSlots => Math.Max(0, Quotas.FreeSlots - FreeOccupation);
        public int FreeOverflow => Math.Max(0, FreeOccupation - Quotas.FreeSlots);
        public int PlannedCapacityOverflow => Math.Max(0, MemberCount - Capacity.PlannedCapacity);
        public int GameLimitOverflow => Math.Max(0, MemberCount - Capacity.GameLimit);
        public int ResolvedTargetDeficit => Targets.Sum(t => t.Deficit ?? 0);
        public bool IsComplete => UnresolvedMemberCount == 0 && Targets.All(t => t.IsAvailable);

        internal CompositionResult(CapacityResult capacity, QuotaResult quotas, List<TargetResult> targets,
            List<ClassifiedRosterEntry> members, PrisonerResult prisoners, TrainingAllocationResult allocation,
            RosterSnapshot roster, int nonTargetCount, int unassignedAmbiguous, int unresolved,
            ReadOnlyCollection<GraphDiagnostic> diagnostics)
        {
            Capacity = capacity; Quotas = quotas; Targets = targets.AsReadOnly(); Members = members.AsReadOnly();
            Prisoners = prisoners; TrainingAllocation = allocation; GraphDiagnostics = diagnostics;
            MemberCount = roster.TotalCount; WoundedMemberCount = roster.WoundedCount;
            NonTargetCount = nonTargetCount; UnassignedAmbiguousCount = unassignedAmbiguous;
            UnresolvedMemberCount = unresolved;
            FreeOccupation = checked(nonTargetCount + unassignedAmbiguous + unresolved + targets.Sum(t => t.Excess ?? 0));
        }
    }
}
