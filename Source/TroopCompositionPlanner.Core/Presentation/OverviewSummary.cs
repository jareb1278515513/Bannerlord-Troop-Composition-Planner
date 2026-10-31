using System;
using System.Linq;
using TroopCompositionPlanner.Core.Models;

namespace TroopCompositionPlanner.Core.Presentation
{
    // Pure numeric projection; localized strings and game ViewModels belong to the UI layer.
    public sealed class OverviewSummary
    {
        public int PlannedCapacity { get; }
        public int GameLimit { get; }
        public int Heroes { get; }
        public int Soldiers { get; }
        public int Wounded { get; }
        public int Members { get; }
        public int SoldierCapacity { get; }
        public int NonTarget { get; }
        public decimal FreePercentage { get; }
        public int TargetCount { get; }
        public int? Active { get; }
        public int? Training { get; }
        public int? Deficit { get; }
        public int? FinalTroopDeficit { get; }
        public int? Excess { get; }
        public int FreeSlots { get; }
        public int FreeOccupation { get; }
        public int FreeOverflow { get; }
        public int Unassigned { get; }
        public int Unresolved { get; }
        public int Prisoners { get; }
        public int PotentialReinforcements { get; }
        public int PrisonerTargets { get; }
        public int PrisonerPredecessors { get; }
        public int PrisonerAmbiguous { get; }
        public int PrisonerNonTarget { get; }
        public int PrisonerUnresolved { get; }
        public int PrisonerHeroes { get; }
        public int? PrisonerRecruitable { get; }
        public bool IsComplete { get; }

        public OverviewSummary(CompositionResult result)
        {
            if (result == null) throw new ArgumentNullException(nameof(result));
            PlannedCapacity = result.Capacity.PlannedCapacity; GameLimit = result.Capacity.GameLimit;
            Heroes = result.Capacity.HeroCount; Soldiers = result.MemberCount - Heroes; Wounded = result.WoundedMemberCount;
            Members = result.MemberCount; SoldierCapacity = result.Capacity.SoldierCapacity;
            NonTarget = result.NonTargetCount; FreePercentage = result.Quotas.FreePercentage;
            TargetCount = result.Targets.Count;
            // Incomplete target catalogs must never look like a verified zero total.
            if (result.Targets.All(t => t.IsAvailable))
            {
                Active = result.Targets.Sum(t => t.ActiveCount.Value);
                Training = result.Targets.Sum(t => t.TrainingCount.Value);
                Deficit = result.Targets.Sum(t => t.Deficit.Value);
                FinalTroopDeficit = result.Targets.Sum(t => t.FinalTroopDeficit.Value);
                Excess = result.Targets.Sum(t => t.Excess.Value);
            }
            FreeSlots = result.Quotas.FreeSlots; FreeOccupation = result.FreeOccupation; FreeOverflow = result.FreeOverflow;
            Unassigned = result.UnassignedAmbiguousCount; Unresolved = result.UnresolvedMemberCount;
            Prisoners = result.Prisoners.Entries.Sum(e => e.Entry.Count);
            PotentialReinforcements = result.Prisoners.PotentialReinforcements; IsComplete = result.IsComplete;
            PrisonerTargets = result.Prisoners.TargetCount; PrisonerPredecessors = result.Prisoners.TrainingCount;
            PrisonerAmbiguous = result.Prisoners.AmbiguousCount; PrisonerNonTarget = result.Prisoners.NonTargetCount;
            PrisonerUnresolved = result.Prisoners.UnresolvedCount; PrisonerHeroes = result.Prisoners.HeroCount;
            PrisonerRecruitable = result.Prisoners.CurrentlyRecruitableCount;
        }
    }
}
