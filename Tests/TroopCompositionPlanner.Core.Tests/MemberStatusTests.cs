using System;
using System.Linq;
using TroopCompositionPlanner.Core.Calculations;
using TroopCompositionPlanner.Core.Models;
using TroopCompositionPlanner.Core.Presentation;

namespace TroopCompositionPlanner.Core.Tests
{
    internal static partial class Program
    {
        private static MemberStatusIndex MemberIndex(CompositionResult result)
        { var index = new MemberStatusIndex(); index.SetResult(result); return index; }

        private static void RegisterMemberStatusTests()
        {
            Test("M01 six member classes remain distinct and heroes have no badge", () => {
                var index = MemberIndex(Calculate(Preset(Target("a", 50), Target("b", 50)),
                    Roster(Member("a", 4), Member("low_a", 3), Member("shared", 2), Member("other", 1), Member("unknown", 1), Member("hero", 1))));
                Equal(6, index.Count); Equal(TroopStatus.Target, index.Find("a").Status);
                Equal(TroopStatus.Training, index.Find("low_a").Status); Equal(TroopStatus.Ambiguous, index.Find("shared").Status);
                Equal(TroopStatus.NonTarget, index.Find("other").Status); Equal(TroopStatus.Unresolved, index.Find("unknown").Status);
                Equal(TroopStatus.Hero, index.Find("hero").Status); True(!index.Find("hero").IsVisible);
                True(index.Find("a").IsVisible && index.Find("unknown").IsVisible);
            });
            Test("M02 prisoner-only troops never acquire a member marker", () => {
                var index = MemberIndex(Calculate(Preset(Target("a", 100)), Roster(Member("low_a", 3)),
                    Roster(Member("a", 90), Member("low_b", 7))));
                Equal(1, index.Count); True(index.Find("a") == null && index.Find("low_b") == null);
                Equal(3, index.Find("low_a").Entry.Count); Equal(97, index.FindTarget("a").Deficit.Value);
            });
            Test("M03 non-target identity remains visible within free allowance", () => {
                var row = MemberIndex(Calculate(Preset(Target("a", 90)), Roster(Member("other", 8)))).Find("other");
                True(row.IsVisible); Equal(TroopStatus.NonTarget, row.Status); Equal(10, row.FreeSlots);
                Equal(8, row.FreeOccupation); Equal(0, row.FreeOverflow);
            });
            Test("M04 overflow includes target excess rather than blaming non-target row alone", () => {
                var row = MemberIndex(Calculate(Preset(Target("a", 90)), Roster(Member("a", 100), Member("other", 5)))).Find("other");
                Equal(5, row.Entry.Count); Equal(15, row.FreeOccupation); Equal(5, row.FreeOverflow);
            });
            Test("M05 partially allocated branches preserve explicit assigned and pending counts", () => {
                var index = MemberIndex(Calculate(Assigned(new TrainingAllocation("shared", "a", 6)), Roster(Member("shared", 10))));
                var row = index.Find("shared"); Equal(TroopStatus.Ambiguous, row.Status);
                Equal(6, row.AssignedCount); Equal(4, row.UnassignedCount);
                Equal(6, index.FindAssignedCount("shared", "a")); Equal(0, index.FindAssignedCount("shared", "b"));
                Equal(6, index.FindTarget("a").TrainingCount.Value); Equal(0, index.FindTarget("b").TrainingCount.Value);
            });
            Test("M06 fully assigned branches retain ambiguous identity without pending members", () => {
                var index = MemberIndex(Calculate(Assigned(new TrainingAllocation("shared", "a", 6), new TrainingAllocation("shared", "b", 4)), Roster(Member("shared", 10))));
                Equal(TroopStatus.Ambiguous, index.Find("shared").Status); Equal(10, index.Find("shared").AssignedCount);
                Equal(0, index.Find("shared").UnassignedCount); Equal(4, index.FindAssignedCount("shared", "b"));
            });
            Test("M07 reduced assignments are indexed from reconciled results", () => {
                var index = MemberIndex(Calculate(Assigned(new TrainingAllocation("shared", "a", 12), new TrainingAllocation("shared", "b", 8)), Roster(Member("shared", 10))));
                Equal(6, index.FindAssignedCount("shared", "a")); Equal(4, index.FindAssignedCount("shared", "b"));
                Equal(10, index.Find("shared").AssignedCount);
            });
            Test("M08 wounded members are included once and a wounded change invalidates the row", () => {
                var p = Preset(Target("a", 100)); var index = MemberIndex(Calculate(p, Roster(Member("a", 10, 3))));
                var row = index.Find("a"); Equal(10, row.Entry.Count); Equal(3, row.Entry.WoundedCount);
                index.SetResult(Calculate(p, Roster(Member("a", 10, 4))));
                True(!ReferenceEquals(row, index.Find("a"))); Equal(4, index.Find("a").Entry.WoundedCount);
                Equal(10, index.FindTarget("a").ActiveCount.Value);
            });
            Test("M09 stable snapshot updates reuse every row and target reference", () => {
                var result = Calculate(Preset(Target("a", 100)), Roster(Member("a", 9), Member("low_a", 3)));
                var index = MemberIndex(result); var row = index.Find("a"); var target = index.FindTarget("a");
                for (int i = 0; i < 6000; i++) True(!index.SetResult(result));
                True(ReferenceEquals(row, index.Find("a"))); True(ReferenceEquals(target, index.FindTarget("a")));
            });
            Test("M10 unrelated prisoner changes preserve member projections", () => {
                var p = Preset(Target("a", 100)); var m = Roster(Member("a", 9), Member("low_a", 3));
                var index = MemberIndex(Calculate(p, m)); var active = index.Find("a"); var training = index.Find("low_a");
                long revision = index.Revision;
                True(!index.SetResult(Calculate(p, m, Roster(Member("a", 50))))); Equal(revision, index.Revision);
                True(ReferenceEquals(active, index.Find("a"))); True(ReferenceEquals(training, index.Find("low_a")));
            });
            Test("M11 replacing a troop at the same total removes its old identity", () => {
                var p = Preset(Target("a", 100)); var index = MemberIndex(Calculate(p, Roster(Member("low_a", 10))));
                index.SetResult(Calculate(p, Roster(Member("a", 10))));
                True(index.Find("low_a") == null); Equal(1, index.Count); Equal(TroopStatus.Target, index.Find("a").Status);
            });
            Test("M12 unavailable snapshots clear stale rows targets and allocation directions", () => {
                var index = MemberIndex(Calculate(Assigned(new TrainingAllocation("shared", "a", 5)), Roster(Member("shared", 10))));
                True(index.SetResult(null)); Equal(0, index.Count); True(index.Result == null);
                True(index.Find("shared") == null && index.FindTarget("a") == null); Equal(0, index.FindAssignedCount("shared", "a"));
                True(!index.SetResult(null));
            });
            Test("M13 clearing one screen does not change another index", () => {
                var result = Calculate(Preset(Target("a", 100)), Roster(Member("a", 5)));
                var first = MemberIndex(result); var second = MemberIndex(result); var row = second.Find("a");
                first.Clear(); Equal(0, first.Count); True(ReferenceEquals(row, second.Find("a"))); Equal(1, second.Count);
                first.SetResult(result); Equal(1, first.Count);
            });
            Test("M14 same member count can change classification after scheme replacement", () => {
                var roster = Roster(Member("shared", 10)); var index = MemberIndex(Calculate(Preset(Target("a", 100)), roster));
                Equal(TroopStatus.Training, index.Find("shared").Status);
                index.SetResult(Calculate(Preset(Target("a", 50), Target("b", 50)), roster));
                Equal(TroopStatus.Ambiguous, index.Find("shared").Status); Equal(10, index.Find("shared").UnassignedCount);
            });
            Test("M15 missing target quotas stay known while counts stay nullable", () => {
                var index = MemberIndex(Calculate(Preset(Target("missing", 30), Target("a", 70)), Roster(Member("a", 10))));
                var target = index.FindTarget("missing"); Equal(30, target.Quota);
                True(target.ActiveCount == null && target.Deficit == null); True(index.Find("a").IsIncomplete);
                True(index.Find("missing") == null);
            });
            Test("M16 zero count and explicit heroes do not create visible badges", () => {
                var index = MemberIndex(Calculate(Preset(Target("a", 100)), Roster(Member("a", 0), Member("new_hero", 1, hero: true))));
                True(index.Find("a") == null); True(!index.Find("new_hero").IsVisible);
            });
            Test("M17 invalid lookups return absent without fabricating a classification", () => {
                var index = new MemberStatusIndex();
                True(index.Find(null) == null && index.Find("") == null && index.FindTarget(null) == null);
                Equal(0, index.FindAssignedCount(null, "a")); Equal(0, index.FindAssignedCount("x", null));
            });
            Test("M18 thousands of indexed member rows preserve exact IDs and constant snapshot reuse", () => {
                var ids = Enumerable.Range(0, 2000).Select(i => "unit" + i).ToArray();
                var graph = Graph(ids.Select(id => Troop(id)).ToArray());
                var result = CompositionCalculator.Calculate(Preset(Target("unit0", 100)), 3000,
                    Roster(ids.Select(id => Member(id, 1)).ToArray()), Roster(), graph);
                var index = MemberIndex(result); Equal(2000, index.Count);
                foreach (string id in ids) Equal(id, index.Find(id).Entry.TroopId);
                var row = index.Find("unit1999"); True(!index.SetResult(result)); True(ReferenceEquals(row, index.Find("unit1999")));
            });
            Test("M19 changing assignments replaces direction counts rather than retaining removed directions", () => {
                var roster = Roster(Member("shared", 10));
                var index = MemberIndex(Calculate(Assigned(new TrainingAllocation("shared", "a", 6)), roster));
                index.SetResult(Calculate(Assigned(new TrainingAllocation("shared", "b", 4)), roster));
                Equal(0, index.FindAssignedCount("shared", "a")); Equal(4, index.FindAssignedCount("shared", "b"));
                Equal(4, index.Find("shared").AssignedCount); Equal(6, index.Find("shared").UnassignedCount);
            });
            Test("M20 unchanged membership with new quotas exposes current target snapshot to hover", () => {
                var roster = Roster(Member("a", 10)); var index = MemberIndex(Calculate(Preset(Target("a", 25)), roster));
                var row = index.Find("a"); var old = index.FindTarget("a");
                index.SetResult(Calculate(Preset(Target("a", 75)), roster));
                True(ReferenceEquals(row, index.Find("a"))); Equal(75, index.FindTarget("a").Quota); Equal(25, old.Quota);
            });
            Test("M21 changing direction with equal assigned total still invalidates hover details", () => {
                var roster = Roster(Member("shared", 10));
                var index = MemberIndex(Calculate(Assigned(new TrainingAllocation("shared", "a", 6)), roster));
                long revision = index.Revision; var row = index.Find("shared");
                True(index.SetResult(Calculate(Assigned(new TrainingAllocation("shared", "b", 6)), roster)));
                True(index.Revision > revision); True(ReferenceEquals(row, index.Find("shared")));
                Equal(0, index.FindAssignedCount("shared", "a")); Equal(6, index.FindAssignedCount("shared", "b"));
            });
            Test("M22 latest snapshot advances without a false change and clear invalidates its revision", () => {
                var p = Preset(Target("a", 100)); var members = Roster(Member("a", 5));
                var index = MemberIndex(Calculate(p, members)); long revision = index.Revision;
                var latest = Calculate(p, members, Roster(Member("other", 3)));
                True(!index.SetResult(latest)); True(ReferenceEquals(latest, index.Result)); Equal(revision, index.Revision);
                index.Clear(); True(index.Revision > revision); Equal(0, index.Count);
            });
        }
    }
}
