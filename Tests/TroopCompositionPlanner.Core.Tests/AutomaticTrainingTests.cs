using System;
using System.Linq;
using TroopCompositionPlanner.Core.Calculations;
using TroopCompositionPlanner.Core.Models;
using TroopCompositionPlanner.Core.Persistence;

namespace TroopCompositionPlanner.Core.Tests
{
    internal static partial class Program
    {
        private static void RegisterAutomaticTrainingTests()
        {
            Test("AB01 target over quota is excess even when global free slots remain", () => {
                var r = Calculate(Preset(Target("a", 50)), Roster(Member("a", 51), Member("other", 1)));
                var index = MemberIndex(r); Equal(0, r.FreeOverflow); True(index.Find("a").IsOverTarget); True(!index.Find("other").IsOverTarget);
            });
            Test("AB02 non targets never become target excess when global free allowance is exceeded", () => {
                var r = Calculate(Preset(Target("a", 100)), Roster(Member("other", 10)));
                var row = MemberIndex(r).Find("other"); Equal(10, r.FreeOverflow); Equal(TroopStatus.NonTarget, row.Status); True(!row.IsOverTarget);
            });
            Test("AB03 exact quota including unique lower tiers is not excess", () => {
                var index = MemberIndex(Calculate(Preset(Target("a", 10)), Roster(Member("a", 3), Member("low_a", 7))));
                True(!index.Find("a").IsOverTarget); True(!index.Find("low_a").IsOverTarget);
            });
            Test("AB04 unique lower tiers and direct target share the same over-quota state", () => {
                var index = MemberIndex(Calculate(Preset(Target("a", 10)), Roster(Member("a", 3), Member("low_a", 8))));
                True(index.Find("a").IsOverTarget); True(index.Find("low_a").IsOverTarget);
            });
            Test("AB05 shared troops only inherit excess from a direction receiving a positive share", () => {
                var p = Preset(Target("a", 10), Target("b", 90));
                var index = MemberIndex(Calculate(p, Roster(Member("a", 20), Member("shared", 1))));
                True(index.Find("a").IsOverTarget); True(!index.Find("shared").IsOverTarget); Equal(0, index.FindAssignedCount("shared", "a"));
                index.SetResult(Calculate(p, Roster(Member("a", 20), Member("shared", 10)))); True(index.Find("shared").IsOverTarget);
            });
            Test("AB06 quota-only changes invalidate excess badge rows and clear the old warning", () => {
                var roster = Roster(Member("a", 11)); var index = MemberIndex(Calculate(Preset(Target("a", 10)), roster));
                var old = index.Find("a"); True(old.IsOverTarget);
                True(index.SetResult(Calculate(Preset(Target("a", 20)), roster))); True(!index.Find("a").IsOverTarget); True(!ReferenceEquals(old, index.Find("a")));
            });
            Test("AT01 relative target ratios split twenty shared troops into twelve and eight", () => {
                var r = Calculate(Preset(Target("a", 30), Target("b", 20)), Roster(Member("shared", 20)));
                Equal(12, r.Targets[0].TrainingCount.Value); Equal(8, r.Targets[1].TrainingCount.Value);
                Equal(0, r.UnassignedAmbiguousCount);
            });
            Test("AT02 largest remainder conserves indivisible troops with stable id ties", () => {
                var r = Calculate(Preset(Target("b", 25), Target("a", 25)), Roster(Member("shared", 3)));
                Equal(2, r.Targets.Single(t => t.TroopId == "a").TrainingCount.Value);
                Equal(1, r.Targets.Single(t => t.TroopId == "b").TrainingCount.Value);
                Equal(3, r.TrainingAllocation.Allocations.Sum(a => a.Count));
            });
            Test("AT03 unreachable targets and free percentage cannot steal a source share", () => {
                var r = Calculate(Preset(Target("a", 15), Target("b", 10), Target("other", 50)), Roster(Member("shared", 20)));
                Equal(12, r.Targets[0].TrainingCount.Value); Equal(8, r.Targets[1].TrainingCount.Value); Equal(0, r.Targets[2].TrainingCount.Value);
            });
            Test("AT04 zero weight branches receive no troops", () => {
                var r = Calculate(Preset(Target("a", 0), Target("b", 1)), Roster(Member("shared", 17)));
                Equal(0, r.Targets[0].TrainingCount.Value); Equal(17, r.Targets[1].TrainingCount.Value); Equal(0, r.UnassignedAmbiguousCount);
            });
            Test("AT05 all zero reachable weights remain unassigned without division by zero", () => {
                var r = Calculate(Preset(Target("a", 0), Target("b", 0)), Roster(Member("shared", 17)));
                Equal(0, r.TrainingAllocation.Allocations.Count); Equal(17, r.UnassignedAmbiguousCount); Equal(17, r.FreeOccupation);
            });
            Test("AT06 exact tiny decimal weights retain their relative ratio", () => {
                var r = Calculate(Preset(Target("a", 0.0000000000000000000000000001m), Target("b", 0.0000000000000000000000000002m)), Roster(Member("shared", 3)));
                Equal(1, r.Targets[0].TrainingCount.Value); Equal(2, r.Targets[1].TrainingCount.Value);
            });
            Test("AT07 zero and maximum integer source counts remain bounded", () => {
                foreach (int n in new[] { 0, int.MaxValue }) {
                    var r = Calculate(Preset(Target("a", 50), Target("b", 50)), Roster(Member("shared", n)));
                    Equal((long)n, r.Targets.Sum(t => (long)t.TrainingCount.Value));
                    Equal(0, r.UnassignedAmbiguousCount);
                }
            });
            Test("AT08 unique and direct targets retain precedence while prisoners and heroes are isolated", () => {
                var r = Calculate(Preset(Target("a", 30), Target("b", 20)),
                    Roster(Member("shared", 20, 5), Member("low_a", 7), Member("a", 4), Member("hero", 1, hero: true)), Roster(Member("shared", 100)));
                Equal(4, r.Targets[0].ActiveCount.Value); Equal(19, r.Targets[0].TrainingCount.Value); Equal(8, r.Targets[1].TrainingCount.Value);
                Equal(100, r.Prisoners.PotentialReinforcements); Equal(1, r.Capacity.HeroCount);
            });
            Test("AT09 same source count changes split when only ratios change", () => {
                var p = new PreparedComposition(Preset(Target("a", 30), Target("b", 20)), StandardGraph());
                var members = Roster(Member("shared", 20)); Equal(12, p.Calculate(100, members, Roster()).Targets[0].TrainingCount.Value);
                var next = p.WithPreset(Preset(Target("a", 10), Target("b", 40)));
                Equal(4, next.Calculate(100, members, Roster()).Targets[0].TrainingCount.Value);
                Equal(12, p.Calculate(100, members, Roster()).Targets[0].TrainingCount.Value);
            });
            Test("AT10 unknown graph data never becomes guessed automatic training", () => {
                var graph = Graph(Troop("shared", "a", "b", "missing"), Troop("a"), Troop("b"));
                var r = CompositionCalculator.Calculate(Preset(Target("a", 50), Target("b", 50)), 100, Roster(Member("shared", 20)), Roster(), graph);
                Equal(0, r.TrainingAllocation.Allocations.Count); Equal(20, r.UnresolvedMemberCount);
            });
            Test("AT11 old schema manual counts survive roundtrip but never override automatic ratios", () => {
                var config = new PlannerConfiguration(new[] { Assigned(new TrainingAllocation("shared", "a", 20)) }, "test");
                string payload, issue; True(ConfigurationCodec.TryEncode(config, out payload, out issue));
                PlannerConfiguration restored; True(ConfigurationCodec.TryDecode(payload, out restored, out issue));
                var before = restored.ActivePreset; var r = Calculate(before, Roster(Member("shared", 20)));
                Equal(10, r.Targets[0].TrainingCount.Value); Equal(10, r.Targets[1].TrainingCount.Value);
                Equal(20, before.TrainingAllocations[0].Count);
            });
            Test("AT12 automatic shares use proportions even when one target already exceeds its quota", () => {
                var r = Calculate(Preset(Target("a", 30), Target("b", 20)), Roster(Member("a", 40), Member("shared", 20)));
                Equal(12, r.Targets[0].TrainingCount.Value); Equal(8, r.Targets[1].TrainingCount.Value);
            });
            Test("AT13 random multi-source splits conserve counts and remain independent of order", () => {
                var random = new Random(47138);
                var graph = Graph(Troop("s1", "a", "b"), Troop("s2", "b", "c"), Troop("a"), Troop("b"), Troop("c"));
                for (int i = 0; i < 1000; i++) {
                    var targets = new[] { Target("a", random.Next(1, 30)), Target("b", random.Next(1, 30)), Target("c", random.Next(1, 30)) };
                    int x = random.Next(10000), y = random.Next(10000);
                    var members = Roster(Member("s1", x), Member("s2", y));
                    var r = CompositionCalculator.Calculate(Preset(targets), 20000, members, Roster(), graph);
                    var reverse = CompositionCalculator.Calculate(Preset(targets.Reverse().ToArray()), 20000, Roster(Member("s2", y), Member("s1", x)), Roster(), graph);
                    Equal(x + y, r.Targets.Sum(t => t.TrainingCount.Value)); Equal(0, r.UnassignedAmbiguousCount);
                    foreach (var t in r.Targets) Equal(t.TrainingCount, reverse.Targets.Single(v => v.TroopId == t.TroopId).TrainingCount);
                    foreach (var a in r.TrainingAllocation.Allocations) {
                        True((a.SourceTroopId == "s1" && a.TargetTroopId != "c") || (a.SourceTroopId == "s2" && a.TargetTroopId != "a"));
                    }
                }
            });
            Test("AT14 three-way diamond paths are deduplicated before proportional splitting", () => {
                var graph = Graph(Troop("root", "left", "right", "b", "c"), Troop("left", "a"), Troop("right", "a"), Troop("a"), Troop("b"), Troop("c"));
                var r = CompositionCalculator.Calculate(Preset(Target("a", 10), Target("b", 20), Target("c", 30)), 100, Roster(Member("root", 7)), Roster(), graph);
                Equal(1, r.Targets[0].TrainingCount.Value); Equal(2, r.Targets[1].TrainingCount.Value); Equal(4, r.Targets[2].TrainingCount.Value);
                Equal(7, r.TrainingAllocation.Allocations.Sum(a => a.Count));
            });
        }
    }
}
