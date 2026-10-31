using System;
using System.Collections.Generic;
using System.Linq;
using TroopCompositionPlanner.Core.Models;
using TroopCompositionPlanner.Core.Persistence;
using TroopCompositionPlanner.Core.Presentation;
using TroopCompositionPlanner.Core.Refresh;

namespace TroopCompositionPlanner.Core.Tests
{
    internal static partial class Program
    {
        private static PlannerConfiguration Book(CompositionPreset p) => new PlannerConfiguration(new[] { p }, p.Id);
        private static Dictionary<string, int> Counts(int n) => new Dictionary<string, int> { ["shared"] = n };
        private static void Finish(AllocationValidationOperation v)
        { int ticks = 0; while (!v.IsCompleted) { v.Advance(new PlannerWorkBudget(128, 1000)); True(++ticks < 100000); } }
        private static void Finish(UpgradeRouteOperation v)
        { int ticks = 0; while (!v.IsCompleted) { v.Advance(new PlannerWorkBudget(128, 1000)); True(++ticks < 100000); } }
        private static void RegisterTrainingEditorTests()
        {
            Test("TE01 routes classify shared source and preserve upgrade order", () => {
                using (var v = new UpgradeRouteOperation(StandardGraph(), "shared", new[] { "a", "b" })) {
                    True(!v.Reaches("a")); True(v.ReadPage("a") == null); Finish(v); True(v.IsAmbiguous); True(v.Reaches("a")); True(v.Reaches("b"));
                    Equal("shared,a", string.Join(",", v.ReadPage("a").Nodes)); Equal<string>(null, v.ReadPage("a").NextEndId);
                }
            });
            Test("TE02 direct target unique source heroes and missing sources cannot be allocated", () => {
                foreach (string source in new[] { "a", "low_a", "hero", "absent" })
                    using (var v = new UpgradeRouteOperation(StandardGraph(), source, new[] { "a", "b" })) { Finish(v); True(!v.IsAmbiguous); }
                using (var v = new UpgradeRouteOperation(StandardGraph(), "shared", new[] { "shared", "a", "b" })) { Finish(v); True(!v.IsAmbiguous); }
            });
            Test("TE03 cycles and broken upgrade edges never authorize ambiguous assignments", () => {
                foreach (var graph in new[] { Graph(Troop("shared", "loop", "a", "b"), Troop("loop", "shared"), Troop("a"), Troop("b")),
                    Graph(Troop("shared", "absent", "a", "b"), Troop("a"), Troop("b")) })
                    using (var v = new UpgradeRouteOperation(graph, "shared", new[] { "a", "b" })) { Finish(v); True(!v.IsReliable); True(!v.IsAmbiguous); }
            });
            Test("TE04 deep 10000 node route work and page output remain bounded", () => {
                var nodes = Enumerable.Range(0, 10000).Select(i => Troop("n" + i, i == 9999 ? new[] { "a", "b" } : new[] { "n" + (i + 1) })).ToList();
                nodes.Add(Troop("a")); nodes.Add(Troop("b"));
                using (var v = new UpgradeRouteOperation(Graph(nodes.ToArray()), "n0", new[] { "a", "b" })) {
                    int ticks = 0; while (!v.IsCompleted) { var budget = new PlannerWorkBudget(128, 1000); v.Advance(budget); True(budget.Operations <= 128); ticks++; }
                    True(ticks > 100); True(v.IsAmbiguous); string end = "a"; int pages = 0;
                    while (end != null) { var page = v.ReadPage(end); True(page.Nodes.Count <= 6); end = page.NextEndId; True(++pages < 3000); }
                    True(pages > 1000);
                }
            });
            Test("TE05 route diamond uses one real path without duplicate target counts", () => {
                using (var v = new UpgradeRouteOperation(Graph(Troop("s", "left", "right"), Troop("left", "a"), Troop("right", "a", "b"), Troop("a"), Troop("b")), "s", new[] { "a", "b", "a" })) {
                    Finish(v); Equal(2, v.ReachableTargetCount); Equal("s", v.ReadPage("a").Nodes[0]); Equal("a", v.ReadPage("a").Nodes.Last());
                }
            });
            Test("TE06 raw allocation input is isolated and can be corrected before save", () => {
                using (var r = AssignedRepository(10)) { var draft = r.BeginEdit(); var e = Editor(draft); string issue;
                    True(e.TrySetAllocationText("shared", "a", "bad", out issue)); True(!e.TryFlush(out issue)); Equal("InvalidAllocationText", issue);
                    Equal("bad", e.GetAllocationText("shared", "a")); Equal(10, r.Configuration.ActivePreset.TrainingAllocations[0].Count);
                    True(e.TrySetAllocationText("shared", "a", "7", out issue)); True(e.TryFlush(out issue)); Commit(r, draft); Equal(7, r.Configuration.ActivePreset.TrainingAllocations[0].Count);
                }
            });
            Test("TE07 legacy partial directions do not constrain automatic shared training", () => {
                var preset = new CompositionPreset("test", "Test", new[] { Target("a", 50), Target("b", 50) }, trainingAllocations:
                    new[] { new TrainingAllocation("shared", "a", 12), new TrainingAllocation("shared", "b", 3) });
                using (var v = new AllocationValidationOperation(Book(preset), StandardGraph(), Counts(20))) { Finish(v); Equal<string>(null, v.IssueCode); }
                var result = TroopCompositionPlanner.Core.Calculations.CompositionCalculator.Calculate(preset, 100, Roster(Member("shared", 20)), Roster(), StandardGraph());
                Equal(0, result.UnassignedAmbiguousCount); Equal(20, result.Targets.Sum(t => t.TrainingCount.Value));
            });
            Test("TE08 source totals above actual count including int max sums rejected", () => {
                foreach (int n in new[] { 12, int.MaxValue }) {
                    var p = new CompositionPreset("p", "P", new[] { Target("a", 50), Target("b", 50) }, trainingAllocations:
                        new[] { new TrainingAllocation("shared", "a", n), new TrainingAllocation("shared", "b", n) });
                    using (var v = new AllocationValidationOperation(Book(p), StandardGraph(), Counts(n))) { Finish(v); Equal("AllocationExceedsAvailable", v.IssueCode); }
                }
            });
            Test("TE09 unavailable counts never become known zero", () => {
                foreach (var counts in new[] { new Dictionary<string, int>(), Counts(-1) })
                    using (var v = new AllocationValidationOperation(Book(AssignedPreset(1)), StandardGraph(), counts)) { Finish(v); Equal("AllocationCountsUnavailable", v.IssueCode); }
                using (var v = new AllocationValidationOperation(Book(AssignedPreset(1)), StandardGraph(), Counts(0))) { Finish(v); Equal("AllocationExceedsAvailable", v.IssueCode); }
            });
            Test("TE10 absent target unique hero and direct source directions rejected", () => {
                foreach (string source in new[] { "low_a", "hero", "a", "absent" }) {
                    var p = new CompositionPreset("p", "P", new[] { Target("a", 50), Target("b", 50) }, trainingAllocations: new[] { new TrainingAllocation(source, "a", 1) });
                    using (var v = new AllocationValidationOperation(Book(p), StandardGraph(), new Dictionary<string, int> { [source] = 10 })) { Finish(v); Equal("AllocationDirectionUnavailable", v.IssueCode); }
                }
                var missing = new CompositionPreset("p", "P", new[] { Target("a", 40), Target("b", 40), Target("absent", 20) }, trainingAllocations: new[] { new TrainingAllocation("shared", "absent", 1) });
                using (var v = new AllocationValidationOperation(Book(missing), StandardGraph(), Counts(10))) { Finish(v); Equal("AllocationDirectionUnavailable", v.IssueCode); }
            });
            Test("TE11 zero clearing and unavailable target without allocations remain valid", () => {
                using (var r = AssignedRepository(10)) { var d = r.BeginEdit(); var e = Editor(d); string issue;
                    True(e.TrySetAllocationText("shared", "a", "0", out issue)); True(e.TryFlush(out issue)); Equal(0, d.Presets[0].TrainingAllocations.Count);
                    e.ClearAllocations(); True(e.TryAddTarget("removed_mod", out issue)); True(e.TryFlush(out issue));
                    using (var v = new AllocationValidationOperation(new PlannerConfiguration(d.Presets, d.ActivePresetId), StandardGraph(), new Dictionary<string, int>())) { Finish(v); Equal<string>(null, v.IssueCode); }
                }
            });
            Test("TE12 every preset validated independently without summing alternative schemes", () => {
                var one = AssignedPreset(10); var two = new CompositionPreset("two", "Two", one.Targets, trainingAllocations: one.TrainingAllocations);
                using (var v = new AllocationValidationOperation(new PlannerConfiguration(new[] { one, two }, "test"), StandardGraph(), Counts(10))) { Finish(v); Equal<string>(null, v.IssueCode); }
                two = new CompositionPreset("two", "Two", one.Targets, trainingAllocations: new[] { new TrainingAllocation("shared", "a", 11) });
                using (var v = new AllocationValidationOperation(new PlannerConfiguration(new[] { one, two }, "test"), StandardGraph(), Counts(10))) { Finish(v); Equal("AllocationExceedsAvailable", v.IssueCode); }
            });
            Test("TE13 proof binds immutable draft references graph identity and current counts", () => {
                var graph = StandardGraph(); var book = Book(AssignedPreset(10)); var counts = Counts(10);
                using (var v = new AllocationValidationOperation(book, graph, counts)) {
                    True(!v.MatchesDraft(book, graph)); Finish(v); True(v.MatchesDraft(book, graph)); True(v.CountsMatch(counts));
                    True(!v.CountsMatch(Counts(9))); True(!v.MatchesDraft(book, StandardGraph())); True(!v.MatchesDraft(Book(AssignedPreset(10)), graph));
                    counts["shared"] = 20; True(!v.CountsMatch(counts)); Equal(10, v.Counts["shared"]);
                }
            });
            Test("TE14 canceled validation and route release all results and cannot resume", () => {
                var book = Book(AssignedPreset(10)); var graph = StandardGraph(); var v = new AllocationValidationOperation(book, graph, Counts(10));
                v.Advance(new PlannerWorkBudget(1, 1000)); v.Dispose(); v.Dispose(); v.Advance(new PlannerWorkBudget(128, 1000));
                True(v.Configuration == null && v.Graph == null && v.Counts == null); True(!v.MatchesDraft(book, graph)); True(!v.CountsMatch(Counts(10)));
                var route = new UpgradeRouteOperation(graph, "shared", new[] { "a", "b" }); Finish(route); route.Dispose(); True(!route.Reaches("a")); True(route.ReadPage("a") == null);
                var definitions = Enumerable.Range(0, 200).Select(i => Troop("n" + i, i == 199 ? new[] { "a", "b" } : new[] { "n" + (i + 1) })).ToList();
                definitions.Add(Troop("shared", "n0")); definitions.Add(Troop("a")); definitions.Add(Troop("b"));
                graph = Graph(definitions.ToArray());
                v = new AllocationValidationOperation(book, graph, Counts(10)); v.Advance(new PlannerWorkBudget(20, 1000));
                True(!v.IsCompleted); v.Dispose(); True(v.Graph == null && v.Configuration == null);
                using (var fresh = new UpgradeRouteOperation(graph, "shared", new[] { "a", "b" })) { Finish(fresh); True(fresh.IsAmbiguous); }
            });
            Test("TE15 canceled allocation edits cannot undo confirmed permanent shrink", () => {
                using (var r = AssignedRepository(20)) { var draft = r.BeginEdit(); var e = Editor(draft); string issue;
                    True(e.TrySetAllocationText("shared", "a", "18", out issue)); True(r.TryCaptureConfirmedPreset(AssignedPreset(5), out issue));
                    e.Cancel(); Equal(5, r.Configuration.ActivePreset.TrainingAllocations[0].Count); string payload; r.TryGetSavePayload(out payload); Equal(5, Decode(payload).ActivePreset.TrainingAllocations[0].Count);
                }
            });
            Test("TE16 source assignments and missing ids survive copy switch and removal", () => {
                using (var r = AssignedRepository(10)) { var draft = r.BeginEdit(); var e = Editor(draft); string issue;
                    True(e.TryCreate("Copy", true, out issue)); True(e.TrySetAllocationText("shared", "b", "3", out issue)); True(e.TrySelectOffset(1, out issue));
                    Equal("0", e.GetAllocationText("shared", "b")); True(e.RemoveTarget("a")); Equal(0, e.Allocations.Count);
                    True(e.TrySelectOffset(1, out issue)); Equal("3", e.GetAllocationText("shared", "b")); e.ClearAllocations(); Equal("0", e.GetAllocationText("shared", "b"));
                }
            });
            Test("TE17 invalid allocation numeric fields cannot silently become zero", () => {
                using (var r = AssignedRepository(10)) { var e = Editor(r.BeginEdit()); string issue;
                    foreach (string text in new[] { "", "-1", "1.5", "1,000", "2147483648", "00000000000" }) {
                        True(e.TrySetAllocationText("shared", "a", text, out issue)); True(!e.TryFlush(out issue)); Equal("InvalidAllocationText", issue); Equal(text, e.GetAllocationText("shared", "a"));
                    }
                }
            });
            Test("TE18 completed proof rejects a changed active scheme and cleared configuration", () => {
                var graph = StandardGraph(); var p = AssignedPreset(1); var q = new CompositionPreset("two", "Two", p.Targets);
                var config = new PlannerConfiguration(new[] { p, q }, "test");
                using (var v = new AllocationValidationOperation(config, graph, Counts(1))) { Finish(v);
                    True(!v.MatchesDraft(new PlannerConfiguration(new[] { p, q }, "two"), graph)); True(!v.MatchesDraft(null, graph));
                }
            });
        }
    }
}
