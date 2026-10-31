using System;
using System.Collections.Generic;
using System.Linq;
using TroopCompositionPlanner.Core.Calculations;
using TroopCompositionPlanner.Core.Classification;
using TroopCompositionPlanner.Core.Models;
using TroopCompositionPlanner.Core.Presentation;

namespace TroopCompositionPlanner.Core.Tests
{
    internal static partial class Program
    {
        private static CompositionResult PagedResult(int targets, RosterSnapshot members = null)
        {
            var ids = Enumerable.Range(0, targets).Select(i => "target" + i).ToArray();
            var graph = new UpgradeTreeAnalyzer(ids.Select(id => Troop(id)));
            return CompositionCalculator.Calculate(Preset(ids.Select(id => Target(id, 0)).ToArray()), 100,
                members ?? Roster(), Roster(), graph);
        }

        private static TargetDetailsPresenter ExpandedDetails(CompositionResult result)
        { var presenter = new TargetDetailsPresenter(); presenter.SetResult(result); presenter.SetExpanded(true); return presenter; }

        private static void RegisterTargetDetailsTests()
        {
            Test("D01 detail preserves decimal ratio quota active training and both deficits", () => {
                var p = ExpandedDetails(Calculate(Preset(Target("a", 12.5m)),
                    Roster(Member("a", 10), Member("low_a", 5)), limit: 200));
                var row = p.Rows.Single().Target;
                Equal(12.5m, row.Percentage); Equal(25, row.Quota); Equal(10, row.ActiveCount.Value);
                Equal(5, row.TrainingCount.Value); Equal(10, row.Deficit.Value); Equal(15, row.FinalTroopDeficit.Value);
                Equal(0, row.Excess.Value);
            });
            Test("D02 missing targets keep ratio and quota but never fabricate numeric counts", () => {
                var p = ExpandedDetails(Calculate(Preset(Target("missing", 30)), Roster(Member("a", 10))));
                var row = p.Rows.Single().Target;
                Equal(30m, row.Percentage); Equal(30, row.Quota); True(!row.IsAvailable);
                True(row.ActiveCount == null && row.TrainingCount == null && row.EffectiveCount == null);
                True(row.Deficit == null && row.FinalTroopDeficit == null && row.Excess == null);
            });
            Test("D03 prisoners and wounded cannot double count or reduce detail deficits", () => {
                var p = ExpandedDetails(Calculate(Preset(Target("a", 100)),
                    Roster(Member("a", 20, 5), Member("low_a", 30, 10)), Roster(Member("a", 100))));
                var row = p.Rows.Single().Target;
                Equal(20, row.ActiveCount.Value); Equal(30, row.TrainingCount.Value);
                Equal(50, row.Deficit.Value); Equal(80, row.FinalTroopDeficit.Value);
            });
            Test("D04 pages preserve configured order including a partial last page", () => {
                var ids = new[] { "z", "b", "a", "q", "c", "x", "d" };
                var result = CompositionCalculator.Calculate(Preset(ids.Select(id => Target(id, 10)).ToArray()), 100,
                    Roster(), Roster(), new UpgradeTreeAnalyzer(ids.Select(id => Troop(id))));
                var p = ExpandedDetails(result); Equal(3, p.PageCount); Equal(1, p.PageNumber);
                Equal("z,b,a", string.Join(",", p.Rows.Select(r => r.Target.TroopId))); True(!p.CanPrevious); True(p.CanNext);
                True(p.MovePage(1)); Equal("q,c,x", string.Join(",", p.Rows.Select(r => r.Target.TroopId)));
                True(p.MovePage(1)); Equal(1, p.Rows.Count); Equal("d", p.Rows[0].Target.TroopId);
                var rows = p.Rows; True(!p.MovePage(1)); True(ReferenceEquals(rows, p.Rows)); True(!p.CanNext);
                True(p.MovePage(-1)); Equal(2, p.PageNumber);
            });
            Test("D05 collapsed results defer row creation and opening uses only latest data", () => {
                var p = new TargetDetailsPresenter();
                p.SetResult(PagedResult(7, Roster(Member("target0", 3)))); Equal(0, p.Rows.Count);
                var empty = p.Rows; p.SetResult(PagedResult(7, Roster(Member("target0", 9))));
                True(ReferenceEquals(empty, p.Rows)); Equal(7, p.TotalTargets);
                p.SetExpanded(true); Equal(9, p.Rows[0].Target.ActiveCount.Value);
            });
            Test("D06 unchanged expanded results and collapse reopen preserve row snapshots", () => {
                var result = PagedResult(7); var p = ExpandedDetails(result); var rows = p.Rows;
                for (int i = 0; i < 6000; i++) { p.SetResult(result); p.SetExpanded(true); }
                True(ReferenceEquals(rows, p.Rows)); p.SetExpanded(false); p.SetExpanded(true);
                True(ReferenceEquals(rows, p.Rows));
            });
            Test("D07 changed data refreshes the current page without resetting pagination", () => {
                var p = ExpandedDetails(PagedResult(7)); p.MovePage(1); var rows = p.Rows;
                p.SetResult(PagedResult(7, Roster(Member("target4", 9))));
                Equal(2, p.PageNumber); Equal(9, p.Rows[1].Target.ActiveCount.Value);
                True(!ReferenceEquals(rows, p.Rows));
            });
            Test("D08 shrinking the target list clamps the page and removes old rows", () => {
                var p = ExpandedDetails(PagedResult(7)); p.MovePage(1); p.MovePage(1);
                p.SetResult(PagedResult(1, Roster(Member("target0", 4))));
                Equal(1, p.PageNumber); Equal(1, p.PageCount); Equal(1, p.Rows.Count);
                Equal("target0", p.Rows[0].Target.TroopId); Equal(4, p.Rows[0].Target.ActiveCount.Value);
                True(!p.CanPrevious && !p.CanNext);
            });
            Test("D09 unavailable results clear stale detail rows and resume at a valid page", () => {
                var p = ExpandedDetails(PagedResult(7)); p.MovePage(1); p.SetResult(null);
                Equal(0, p.Rows.Count); Equal(0, p.TotalTargets); Equal(0, p.PageNumber);
                True(!p.CanPrevious && !p.CanNext); True(!p.MovePage(1));
                p.SetResult(PagedResult(2)); Equal(2, p.Rows.Count); Equal(1, p.PageNumber);
            });
            Test("D10 empty plans have no invented targets or blank placeholder rows", () => {
                var p = ExpandedDetails(PagedResult(0));
                Equal(0, p.TotalTargets); Equal(0, p.Rows.Count); Equal(0, p.PageCount); Equal(0, p.PageNumber);
                True(!p.CanNext && !p.CanPrevious);
            });
            Test("D11 clearing one screen never changes another presenter", () => {
                var first = ExpandedDetails(PagedResult(7)); var second = ExpandedDetails(PagedResult(2));
                var rows = second.Rows; first.MovePage(1); first.Clear();
                Equal(0, first.Rows.Count); Equal(0, first.TotalTargets); True(!first.IsExpanded);
                first.SetExpanded(true); Equal(0, first.Rows.Count);
                Equal(2, second.Rows.Count); Equal(1, second.PageNumber); True(ReferenceEquals(rows, second.Rows));
            });
            Test("D12 zero percent target identity and effective excess remain visible", () => {
                var p = ExpandedDetails(Calculate(Preset(Target("a", 0)), Roster(Member("a", 5), Member("low_a", 3))));
                var row = p.Rows.Single().Target;
                Equal(0m, row.Percentage); Equal(0, row.Quota); Equal(8, row.Excess.Value);
                Equal(0, row.Deficit.Value); Equal(0, row.FinalTroopDeficit.Value);
            });
            Test("D13 unresolved members flag partial detail without hiding known active counts", () => {
                var p = ExpandedDetails(Calculate(Preset(Target("a", 100)), Roster(Member("a", 10), Member("missing", 3))));
                True(p.Rows[0].HasUnresolvedMembers); True(p.Rows[0].Target.IsAvailable);
                Equal(10, p.Rows[0].Target.ActiveCount.Value);
            });
            Test("D14 ratios belong to their calculation snapshot across scheme changes", () => {
                var source = new RefreshSource(); var refresh = Coordinator(source, Preset(Target("a", 25)));
                refresh.Tick(0); var old = refresh.Result; var p = ExpandedDetails(old);
                refresh.SetPreset(Preset(Target("a", 75))); refresh.Tick(0.2); p.SetResult(refresh.Result);
                Equal(75m, p.Rows[0].Target.Percentage); Equal(75, p.Rows[0].Target.Quota);
                Equal(25m, old.Targets[0].Percentage); Equal(25, old.Targets[0].Quota);
            });
            Test("D15 paging is disabled while collapsed and extreme directions stay bounded", () => {
                var p = ExpandedDetails(PagedResult(7)); True(!p.MovePage(int.MinValue)); True(p.MovePage(int.MaxValue));
                Equal(2, p.PageNumber); var rows = p.Rows; p.SetExpanded(false);
                True(!p.MovePage(int.MinValue)); Equal(2, p.PageNumber); True(ReferenceEquals(rows, p.Rows));
                p.SetExpanded(true); True(ReferenceEquals(rows, p.Rows)); True(p.MovePage(int.MinValue)); Equal(1, p.PageNumber);
            });
            Test("D16 thousand targets retain only three projected rows per page", () => {
                var result = PagedResult(1000); var p = new TargetDetailsPresenter(); p.SetResult(result);
                Equal(0, p.Rows.Count); p.SetExpanded(true); var visited = new HashSet<string>(StringComparer.Ordinal);
                do {
                    True(p.Rows.Count <= TargetDetailsPresenter.PageSize);
                    foreach (var row in p.Rows) True(visited.Add(row.Target.TroopId));
                } while (p.MovePage(1));
                Equal(1000, visited.Count); Equal(334, p.PageCount); Equal(334, p.PageNumber); Equal(1, p.Rows.Count);
            });
            Test("D17 unrelated prisoner changes preserve detail rows and avoid UI reformatting", () => {
                var preset = Preset(Target("a", 100)); var members = Roster(Member("a", 10));
                var p = ExpandedDetails(Calculate(preset, members)); var rows = p.Rows;
                p.SetResult(Calculate(preset, members, Roster(Member("a", 50))));
                True(ReferenceEquals(rows, p.Rows)); Equal(90, p.Rows[0].Target.Deficit.Value);
            });
            Test("D18 only changed rows receive new projections", () => {
                var p = ExpandedDetails(PagedResult(3)); var first = p.Rows[0]; var second = p.Rows[1]; var third = p.Rows[2];
                p.SetResult(PagedResult(3, Roster(Member("target1", 8))));
                True(ReferenceEquals(first, p.Rows[0])); True(!ReferenceEquals(second, p.Rows[1]));
                True(ReferenceEquals(third, p.Rows[2])); Equal(8, p.Rows[1].Target.ActiveCount.Value);
            });
        }
    }
}
