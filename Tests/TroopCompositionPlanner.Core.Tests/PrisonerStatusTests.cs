using System;
using System.Linq;
using TroopCompositionPlanner.Core.Calculations;
using TroopCompositionPlanner.Core.Models;
using TroopCompositionPlanner.Core.Presentation;

namespace TroopCompositionPlanner.Core.Tests
{
    internal static partial class Program
    {
        private static PrisonerStatusIndex CaptiveIndex(CompositionResult result)
        { var index = new PrisonerStatusIndex(); index.SetResult(result.Prisoners); return index; }
        private static void RegisterPrisonerStatusTests()
        {
            Test("C01 prisoner statuses are separate and non-targets and heroes stay neutral", () => {
                var index = CaptiveIndex(Calculate(Assigned(), Roster(), Roster(Member("a", 4), Member("low_a", 3),
                    Member("shared", 2), Member("other", 1), Member("unknown", 1), Member("hero", 1))));
                Equal(6, index.Count); Equal(TroopStatus.Target, index.Find("a").Status); Equal(TroopStatus.Training, index.Find("low_a").Status);
                Equal(TroopStatus.Ambiguous, index.Find("shared").Status); Equal(TroopStatus.NonTarget, index.Find("other").Status);
                Equal(TroopStatus.Unresolved, index.Find("unknown").Status); Equal(TroopStatus.Hero, index.Find("hero").Status);
                True(index.Find("a").IsVisible && index.Find("low_a").IsVisible && index.Find("shared").IsVisible && index.Find("unknown").IsVisible);
                True(!index.Find("other").IsVisible && !index.Find("hero").IsVisible);
            });
            Test("C02 prisoner overview categories and potential are counted once", () => {
                var s = new OverviewSummary(Calculate(Assigned(), Roster(), Roster(Member("a", 4), Member("low_a", 3),
                    Member("shared", 2), Member("other", 5), Member("unknown", 6), Member("hero", 1))));
                Equal(21, s.Prisoners); Equal(9, s.PotentialReinforcements); Equal(4, s.PrisonerTargets);
                Equal(3, s.PrisonerPredecessors); Equal(2, s.PrisonerAmbiguous); Equal(5, s.PrisonerNonTarget);
                Equal(6, s.PrisonerUnresolved); Equal(1, s.PrisonerHeroes); True(s.PrisonerRecruitable == null);
                Equal(0, s.Members); Equal(0, s.Heroes); Equal(100, s.SoldierCapacity);
            });
            Test("C03 members alone cannot create prisoner rows", () => {
                var index = CaptiveIndex(Calculate(Preset(Target("a", 100)), Roster(Member("a", 10)), Roster(Member("low_a", 2))));
                Equal(1, index.Count); True(index.Find("a") == null); Equal(2, index.Find("low_a").Entry.Count);
            });
            Test("C04 identical member and prisoner IDs retain separate counts and wounded totals", () => {
                var result = Calculate(Preset(Target("a", 100)), Roster(Member("a", 10, 3)), Roster(Member("a", 20, 4)));
                var members = MemberIndex(result); var prisoners = CaptiveIndex(result);
                Equal(10, members.Find("a").Entry.Count); Equal(20, prisoners.Find("a").Entry.Count);
                Equal(4, prisoners.Find("a").Entry.WoundedCount); Equal(20, result.Prisoners.PotentialReinforcements);
                Equal(10, result.Targets[0].ActiveCount.Value); Equal(90, result.Targets[0].Deficit.Value);
            });
            Test("C05 even many prisoners cannot change member capacity deficits or freedom", () => {
                var p = Preset(Target("a", 90)); var members = Roster(Member("a", 10), Member("hero", 1));
                var before = Calculate(p, members); var after = Calculate(p, members, Roster(Member("a", 1000), Member("low_a", 1000), Member("hero", 20)));
                Equal(before.Capacity.SoldierCapacity, after.Capacity.SoldierCapacity); Equal(before.Quotas.FreeSlots, after.Quotas.FreeSlots);
                Equal(before.Targets[0].Deficit, after.Targets[0].Deficit); Equal(before.FreeOccupation, after.FreeOccupation);
                Equal(1, after.Capacity.HeroCount); Equal(2000, after.Prisoners.PotentialReinforcements);
            });
            Test("C06 member training allocations do not allocate multi-target prisoners", () => {
                var result = Calculate(Assigned(new TrainingAllocation("shared", "a", 8)), Roster(Member("shared", 10)), Roster(Member("shared", 20)));
                var row = CaptiveIndex(result).Find("shared"); Equal(TroopStatus.Ambiguous, row.Status);
                True(row.IsPotentialReinforcement); Equal(20, result.Prisoners.PotentialReinforcements);
                Equal(8, result.Targets[0].TrainingCount.Value); Equal(0, result.Targets[1].TrainingCount.Value);
                True(row.CurrentlyRecruitableCount == null);
            });
            Test("C07 missing troop data is unresolved rather than a false non-target", () => {
                var index = CaptiveIndex(Calculate(Preset(Target("missing_target", 100)), Roster(), Roster(Member("unknown", 4), Member("other", 3))));
                Equal(TroopStatus.Unresolved, index.Find("unknown").Status); True(index.Find("unknown").IsVisible);
                True(!index.Find("unknown").IsPotentialReinforcement); Equal(0, index.Result.PotentialReinforcements);
                Equal(4, index.Result.UnresolvedCount); True(!index.Find("other").IsVisible);
            });
            Test("C08 unavailable prisoner results remove every stale row", () => {
                var index = CaptiveIndex(Calculate(Preset(Target("a", 100)), Roster(), Roster(Member("a", 4))));
                long revision = index.Revision; True(index.SetResult(null)); True(index.Revision > revision);
                Equal(0, index.Count); True(index.Result == null && index.Find("a") == null); True(!index.SetResult(null));
            });
            Test("C09 six thousand stable updates reuse prisoner rows and revision", () => {
                var result = Calculate(Preset(Target("a", 100)), Roster(), Roster(Member("a", 5))).Prisoners;
                var index = new PrisonerStatusIndex(); index.SetResult(result); long revision = index.Revision; var row = index.Find("a");
                for (int i = 0; i < 6000; i++) True(!index.SetResult(result));
                Equal(revision, index.Revision); True(ReferenceEquals(row, index.Find("a")));
            });
            Test("C10 member-only changes preserve prisoner projections and latest result", () => {
                var p = Preset(Target("a", 100)); var prisoners = Roster(Member("low_a", 8));
                var index = CaptiveIndex(Calculate(p, Roster(Member("a", 1)), prisoners));
                var row = index.Find("low_a"); long revision = index.Revision;
                var next = Calculate(p, Roster(Member("a", 30)), prisoners).Prisoners;
                True(!index.SetResult(next)); True(ReferenceEquals(next, index.Result));
                True(ReferenceEquals(row, index.Find("low_a"))); Equal(revision, index.Revision);
            });
            Test("C11 prisoner-only changes do not invalidate member badges", () => {
                var p = Preset(Target("a", 100)); var roster = Roster(Member("a", 3));
                var result = Calculate(p, roster, Roster(Member("a", 5))); var members = MemberIndex(result); var prisoners = CaptiveIndex(result);
                var row = members.Find("a"); long revision = members.Revision;
                var next = Calculate(p, roster, Roster(Member("a", 9)));
                True(!members.SetResult(next)); True(prisoners.SetResult(next.Prisoners));
                Equal(revision, members.Revision); True(ReferenceEquals(row, members.Find("a"))); Equal(9, prisoners.Find("a").Entry.Count);
            });
            Test("C12 same prisoner headcount with a different troop removes old identity", () => {
                var p = Preset(Target("a", 100)); var index = CaptiveIndex(Calculate(p, Roster(), Roster(Member("low_a", 5))));
                True(index.SetResult(Calculate(p, Roster(), Roster(Member("a", 5))).Prisoners));
                True(index.Find("low_a") == null); Equal(TroopStatus.Target, index.Find("a").Status); Equal(1, index.Count);
            });
            Test("C13 wounded-only changes refresh prisoner details without adding headcount", () => {
                var p = Preset(Target("a", 100)); var index = CaptiveIndex(Calculate(p, Roster(), Roster(Member("a", 5, 1))));
                var row = index.Find("a"); True(index.SetResult(Calculate(p, Roster(), Roster(Member("a", 5, 3))).Prisoners));
                True(!ReferenceEquals(row, index.Find("a"))); Equal(3, index.Find("a").Entry.WoundedCount); Equal(5, index.Result.TargetCount);
            });
            Test("C14 scheme changes reclassify prisoners at the same quantity", () => {
                var roster = Roster(Member("shared", 7)); var index = CaptiveIndex(Calculate(Preset(Target("a", 100)), Roster(), roster));
                Equal(TroopStatus.Training, index.Find("shared").Status);
                True(index.SetResult(Calculate(Assigned(), Roster(), roster).Prisoners));
                Equal(TroopStatus.Ambiguous, index.Find("shared").Status); Equal(7, index.Result.PotentialReinforcements);
            });
            Test("C15 capacity ratios and member directions do not invalidate prisoner identity", () => {
                var roster = Roster(Member("shared", 7)); var index = CaptiveIndex(Calculate(Assigned(), Roster(Member("shared", 10)), roster));
                long revision = index.Revision;
                var p = new CompositionPreset("test", "Changed", new[] { Target("b", 10), Target("a", 20) }, CapacityMode.Manual, 500,
                    new[] { new TrainingAllocation("shared", "a", 5) });
                True(!index.SetResult(Calculate(p, Roster(Member("shared", 10)), roster, 250).Prisoners)); Equal(revision, index.Revision);
            });
            Test("C16 recruitability remains unknown for target and empty prisoner results", () => {
                var result = Calculate(Preset(Target("a", 100)), Roster(), Roster(Member("a", 9)));
                True(result.Prisoners.CurrentlyRecruitableCount == null); True(CaptiveIndex(result).Find("a").CurrentlyRecruitableCount == null);
                True(new OverviewSummary(result).PrisonerRecruitable == null);
                True(new OverviewSummary(Calculate(Preset(), Roster())).PrisonerRecruitable == null);
            });
            Test("C17 clearing one prisoner index cannot change another screen", () => {
                var result = Calculate(Preset(Target("a", 100)), Roster(), Roster(Member("a", 5)));
                var first = CaptiveIndex(result); var second = CaptiveIndex(result); var row = second.Find("a");
                first.Clear(); Equal(0, first.Count); True(ReferenceEquals(row, second.Find("a"))); Equal(1, second.Count);
                True(first.SetResult(result.Prisoners)); Equal(1, first.Count);
            });
            Test("C18 empty zero-count and invalid lookups create no prisoner placeholders", () => {
                var index = CaptiveIndex(Calculate(Preset(), Roster(), Roster(Member("a", 0))));
                Equal(0, index.Count); True(index.Find(null) == null && index.Find("") == null && index.Find("a") == null);
            });
            Test("C19 zero-percent target prisoners retain target identity and potential", () => {
                var index = CaptiveIndex(Calculate(Preset(Target("a", 0)), Roster(), Roster(Member("a", 9))));
                Equal(TroopStatus.Target, index.Find("a").Status); True(index.Find("a").IsVisible); Equal(9, index.Result.PotentialReinforcements);
            });
            Test("C20 thousands of prisoner IDs remain exact and separate from members", () => {
                var ids = Enumerable.Range(0, 2000).Select(i => "prisoner" + i).ToArray(); var graph = Graph(ids.Select(id => Troop(id)).ToArray());
                var result = CompositionCalculator.Calculate(Preset(Target(ids[0], 100)), 100, Roster(),
                    Roster(ids.Select(id => Member(id, 1)).ToArray()), graph);
                var index = CaptiveIndex(result); Equal(2000, index.Count); Equal(1, index.Result.PotentialReinforcements);
                foreach (string id in ids) Equal(id, index.Find(id).Entry.TroopId);
                Equal(0, result.MemberCount); Equal(100, result.Targets[0].Deficit.Value);
            });
            Test("C21 wide prisoner routes preserve full data for bounded UI hints", () => {
                var ids = Enumerable.Range(0, 1000).Select(i => "goal" + i).ToArray();
                var graph = Graph(ids.Select(id => Troop(id)).Concat(new[] { Troop("root", ids) }).ToArray());
                var result = CompositionCalculator.Calculate(Preset(ids.Select(id => Target(id, 0)).ToArray()), 100, Roster(), Roster(Member("root", 7)), graph);
                var row = CaptiveIndex(result).Find("root"); Equal(1000, row.Classification.ReachableTargetIds.Count);
                Equal(TroopStatus.Ambiguous, row.Status); Equal(7, result.Prisoners.PotentialReinforcements);
            });
            Test("C22 recruitment preview and cancel restore separate member and prisoner states", () => {
                var p = Preset(Target("a", 100)); var baseline = Calculate(p, Roster(), Roster(Member("a", 8)));
                var index = CaptiveIndex(baseline); var preview = Calculate(p, Roster(Member("a", 3)), Roster(Member("a", 5)));
                True(index.SetResult(preview.Prisoners)); Equal(5, index.Find("a").Entry.Count); Equal(97, preview.Targets[0].Deficit.Value);
                True(index.SetResult(baseline.Prisoners)); Equal(8, index.Find("a").Entry.Count); Equal(100, baseline.Targets[0].Deficit.Value);
            });
            Test("C23 only changed prisoner rows receive a new projection", () => {
                var p = Preset(Target("a", 100)); var index = CaptiveIndex(Calculate(p, Roster(), Roster(Member("a", 5), Member("low_a", 3))));
                var target = index.Find("a"); var predecessor = index.Find("low_a");
                True(index.SetResult(Calculate(p, Roster(), Roster(Member("a", 5), Member("low_a", 4))).Prisoners));
                True(ReferenceEquals(target, index.Find("a"))); True(!ReferenceEquals(predecessor, index.Find("low_a")));
            });
        }
    }
}
