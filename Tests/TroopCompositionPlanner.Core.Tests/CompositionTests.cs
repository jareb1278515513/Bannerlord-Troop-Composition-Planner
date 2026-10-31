using System;
using System.Linq;
using TroopCompositionPlanner.Core.Calculations;
using TroopCompositionPlanner.Core.Models;

namespace TroopCompositionPlanner.Core.Tests
{
    internal static partial class Program
    {
        private static RosterEntry Member(string id, int count, int wounded = 0, bool hero = false) => new RosterEntry(id, count, wounded, hero);
        private static RosterSnapshot Roster(params RosterEntry[] entries) => new RosterSnapshot(entries);
        private static CompositionResult Calculate(CompositionPreset preset, RosterSnapshot members,
            RosterSnapshot prisoners = null, int limit = 100) => CompositionCalculator.Calculate(preset, limit, members,
                prisoners ?? Roster(), StandardGraph());
        private static CompositionPreset Assigned(params TrainingAllocation[] allocations) =>
            new CompositionPreset("test", "Test", new[] { Target("a", 50), Target("b", 50) }, trainingAllocations: allocations);

        private static void RegisterCompositionTests()
        {
            Test("T07 active training deficits kept distinct", () => {
                var result = Calculate(Preset(Target("a", 100)), Roster(Member("a", 60), Member("low_a", 20)));
                Equal(60, result.Targets[0].ActiveCount.Value); Equal(20, result.Targets[0].TrainingCount.Value);
                Equal(20, result.Targets[0].Deficit.Value); Equal(40, result.Targets[0].FinalTroopDeficit.Value);
            });
            Test("T08 shared troops reduce deficits automatically", () => {
                var result = Calculate(Preset(Target("a", 50), Target("b", 50)), Roster(Member("shared", 20)));
                Equal(80, result.ResolvedTargetDeficit); Equal(0, result.UnassignedAmbiguousCount);
            });
            Test("T09 legacy directions ignored and automatic shares counted once", () => {
                var result = Calculate(Assigned(new TrainingAllocation("shared", "a", 12), new TrainingAllocation("shared", "b", 8)), Roster(Member("shared", 20)));
                Equal(10, result.Targets[0].TrainingCount.Value); Equal(10, result.Targets[1].TrainingCount.Value);
                Equal(0, result.UnassignedAmbiguousCount); Equal(80, result.ResolvedTargetDeficit);
            });
            Test("B08 automatic directions shrink and grow with current roster", () => {
                var result = Calculate(Assigned(new TrainingAllocation("shared", "a", 12), new TrainingAllocation("shared", "b", 8)), Roster(Member("shared", 10)));
                Equal(5, result.Targets[0].TrainingCount.Value); Equal(5, result.Targets[1].TrainingCount.Value);
                Equal(0, result.TrainingAllocation.Adjustments.Count);
                var persisted = Assigned(result.TrainingAllocation.Allocations.ToArray());
                var grown = Calculate(persisted, Roster(Member("shared", 20)));
                Equal(0, grown.UnassignedAmbiguousCount); Equal(10, grown.Targets[0].TrainingCount.Value);
            });
            Test("legacy invalid runtime directions cannot influence automatic shares", () => {
                var result = Calculate(Assigned(new TrainingAllocation("shared", "a", 6), new TrainingAllocation("shared", "unavailable", 100)), Roster(Member("shared", 10)));
                Equal(5, result.Targets[0].TrainingCount.Value); Equal(0, result.UnassignedAmbiguousCount);
                Equal(0, result.TrainingAllocation.Adjustments.Count);
            });
            Test("allocation rejects negative and duplicate pairs", () => {
                Throws<ArgumentException>(() => Calculate(Assigned(new TrainingAllocation("shared", "a", -1)), Roster()));
                Throws<ArgumentException>(() => Calculate(Assigned(new TrainingAllocation("shared", "a", 1), new TrainingAllocation("shared", "a", 2)), Roster()));
            });
            Test("allocation huge requests avoid integer overflow", () => {
                var result = Calculate(Assigned(new TrainingAllocation("shared", "a", int.MaxValue), new TrainingAllocation("shared", "b", int.MaxValue)), Roster(Member("shared", 1)));
                Equal(1, result.Targets[0].TrainingCount.Value); Equal(0, result.Targets[1].TrainingCount.Value);
            });
            Test("T10 non targets do not fill target deficits", () => {
                var result = Calculate(Preset(Target("a", 100)), Roster(Member("other", 30)));
                Equal(100, result.Targets[0].Deficit.Value); Equal(30, result.NonTargetCount);
            });
            Test("B09 target excess consumes free slots", () => {
                var result = Calculate(Preset(Target("a", 90)), Roster(Member("a", 100), Member("other", 5)));
                Equal(10, result.Targets[0].Excess.Value); Equal(15, result.FreeOccupation); Equal(5, result.FreeOverflow);
                Equal(5, result.GameLimitOverflow);
            });
            Test("T11 B10 non targets inside freedom produce no overflow", () => {
                var result = Calculate(Preset(Target("a", 90)), Roster(Member("a", 80), Member("other", 8)));
                Equal(10, result.Targets[0].Deficit.Value); Equal(0, result.FreeOverflow); Equal(2, result.RemainingFreeSlots);
            });
            Test("B11 allocated shared troops leave only unknown and non targets in freedom", () => {
                var result = Calculate(Preset(Target("a", 45), Target("b", 45)), Roster(Member("shared", 8), Member("unknown", 2), Member("other", 1)));
                Equal(3, result.FreeOccupation); Equal(0, result.FreeOverflow); True(!result.IsComplete);
            });
            Test("T12 T13 T14 prisoners isolated from member counts", () => {
                var preset = Preset(Target("a", 50), Target("b", 50));
                var prisoners = Roster(Member("a", 10), Member("low_a", 20), Member("shared", 30), Member("other", 4), Member("unknown", 2), Member("hero", 1));
                var result = Calculate(preset, Roster(), prisoners);
                Equal(100, result.Capacity.SoldierCapacity); Equal(100, result.ResolvedTargetDeficit);
                Equal(0, result.FreeOccupation); Equal(0, result.MemberCount);
                Equal(10, result.Prisoners.TargetCount); Equal(20, result.Prisoners.TrainingCount);
                Equal(30, result.Prisoners.AmbiguousCount); Equal(60, result.Prisoners.PotentialReinforcements);
                Equal(1, result.Prisoners.HeroCount); True(!result.Prisoners.CurrentlyRecruitableCount.HasValue);
            });
            Test("T16 missing target retains quota and unknown statistics", () => {
                var result = Calculate(Preset(Target("missing", 40), Target("a", 50)), Roster(Member("a", 20)));
                Equal(40, result.Targets[0].Quota); True(!result.Targets[0].IsAvailable);
                True(!result.Targets[0].Deficit.HasValue); Equal(10, result.Quotas.FreeSlots);
                Equal(30, result.ResolvedTargetDeficit); True(!result.IsComplete);
            });
            Test("B04 wounded included once and roster duplicates merged", () => {
                var result = Calculate(Preset(Target("a", 100)), Roster(Member("a", 7, 3), Member("a", 3, 1), Member("hero", 1, 1)));
                Equal(11, result.MemberCount); Equal(5, result.WoundedMemberCount);
                Equal(10, result.Targets[0].ActiveCount.Value); Equal(99, result.Capacity.SoldierCapacity);
            });
            Test("B05 target precursor not counted a second time", () => {
                var result = CompositionCalculator.Calculate(Preset(Target("a", 50), Target("b", 50)), 100,
                    Roster(Member("a", 20)), Roster(), Graph(Troop("a", "b"), Troop("b")));
                Equal(20, result.Targets[0].ActiveCount.Value); Equal(0, result.Targets[1].TrainingCount.Value);
            });
            Test("zero percentage target remains identifiable and excess", () => {
                var result = Calculate(Preset(Target("a", 0)), Roster(Member("a", 10)));
                Equal(0, result.Targets[0].Quota); Equal(10, result.Targets[0].Excess.Value);
                Equal(100, result.Quotas.FreeSlots); Equal(0, result.FreeOverflow);
            });
            Test("manual and game capacity overflow remain separate", () => {
                var preset = new CompositionPreset("test", "Test", new[] { Target("a", 100) }, CapacityMode.Manual, 150);
                var result = Calculate(preset, Roster(Member("a", 120)));
                Equal(0, result.PlannedCapacityOverflow); Equal(20, result.GameLimitOverflow);
            });
            Test("roster validates wounded and conflicting hero flags", () => {
                Throws<ArgumentOutOfRangeException>(() => Member("a", 2, 3));
                Throws<ArgumentOutOfRangeException>(() => Member("a", -1));
                Throws<ArgumentException>(() => Roster(Member("a", 1), Member("a", 1, hero: true)));
                Throws<OverflowException>(() => Roster(Member("a", int.MaxValue), Member("b", 1)));
            });
            Test("empty or removed source loses effective allocations safely", () => {
                var result = Calculate(Assigned(new TrainingAllocation("shared", "a", 20)), Roster());
                Equal(0, result.TrainingAllocation.Allocations.Count); Equal(100, result.ResolvedTargetDeficit);
                Equal(20, Assigned(new TrainingAllocation("shared", "a", 20)).TrainingAllocations[0].Count);
            });
            Test("hero overflow survives zero ordinary capacity", () => {
                var result = Calculate(Preset(Target("a", 100)), Roster(Member("hero", 2)), limit: 1);
                Equal(1, result.Capacity.HeroOverflow); Equal(0, result.Capacity.SoldierCapacity);
                Equal(1, result.GameLimitOverflow); Equal(0, result.NonTargetCount);
            });
            Test("2000 random rosters conserve members and isolate prisoners", () => {
                var random = new Random(20261031);
                for (int i = 0; i < 2000; i++) {
                    int a = random.Next(100), b = random.Next(100), lowA = random.Next(50), lowB = random.Next(50);
                    int shared = random.Next(60), other = random.Next(40), unknown = random.Next(10), heroes = random.Next(5);
                    var preset = Assigned(new TrainingAllocation("shared", "a", random.Next(80)), new TrainingAllocation("shared", "b", random.Next(80)));
                    var members = Roster(Member("a", a), Member("b", b), Member("low_a", lowA), Member("low_b", lowB),
                        Member("shared", shared), Member("other", other), Member("unknown", unknown), Member("hero", heroes));
                    var result = Calculate(preset, members, Roster(Member("a", random.Next(1000))));
                    int effective = result.Targets.Sum(t => t.EffectiveCount.Value);
                    Equal(members.TotalCount, heroes + effective + result.UnassignedAmbiguousCount + other + unknown);
                    True(result.TrainingAllocation.Allocations.Sum(t => t.Count) <= shared);
                    Equal(result.Capacity.SoldierCapacity, result.Targets.Sum(t => t.Quota) + result.Quotas.FreeSlots);
                    Equal(Math.Max(0, result.FreeOccupation - result.Quotas.FreeSlots), result.FreeOverflow);
                }
            });
        }
    }
}
