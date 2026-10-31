using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using TroopCompositionPlanner.Core.Calculations;
using TroopCompositionPlanner.Core.Classification;
using TroopCompositionPlanner.Core.Models;
using TroopCompositionPlanner.Core.Refresh;

namespace TroopCompositionPlanner.Core.Tests
{
    internal static partial class Program
    {
        private sealed class StagedSource : RefreshSource, IPlannerStagedCatalogSource
        {
            public int PendingSteps { get; set; }
            public int Advances { get; private set; }
            public int Resets { get; private set; }
            public Action BeforeAdvance { get; set; }
            public Action DuringReset { get; set; }
            public PlannerCatalogStatus AdvanceCatalog(out UpgradeTreeAnalyzer graph)
            {
                Advances++; BeforeAdvance?.Invoke(); graph = null;
                if (!GraphAvailable) return PlannerCatalogStatus.Unavailable;
                if (PendingSteps > 0) { PendingSteps--; return PlannerCatalogStatus.Pending; }
                graph = Graph; return PlannerCatalogStatus.Ready;
            }
            public void ResetCatalog() { Resets++; DuringReset?.Invoke(); }
        }

        private static UpgradeTreeAnalyzer DrainBuild(UpgradeTreeBuildOperation job, int operations = 7)
        {
            for (int i = 0; i < 100000; i++)
            {
                if (job.IsCompleted) return job.Result;
                True(job.Result == null);
                var budget = new PlannerWorkBudget(operations, 1000);
                job.Advance(budget); True(budget.Operations <= operations);
            }
            throw new Exception("Graph job did not terminate.");
        }

        private static IEnumerable<TroopDefinition> TrackedDefinitions(Action onDispose)
        {
            try { yield return Troop("a"); yield return Troop("b"); }
            finally { onDispose(); }
        }

        private static void RegisterSchedulingTests()
        {
            Test("S01 staged graph matches synchronous cycles missing edges and classification", () => {
                var definitions = new[] { Troop("root", "x"), Troop("x", "y"), Troop("y", "x", "a"),
                    Troop("a"), Troop("broken", "missing"), new TroopDefinition("unreliable", null),
                    new TroopDefinition("hero", new string[0], true), Troop("clean", "a") };
                var expected = new UpgradeTreeAnalyzer(definitions);
                using (var job = new UpgradeTreeBuildOperation(definitions)) {
                    var actual = DrainBuild(job, 1);
                    Equal(expected.TroopCount, actual.TroopCount); Equal(expected.EdgeCount, actual.EdgeCount);
                    Equal(string.Join("|", expected.Diagnostics.Select(d => d.Code + ":" + d.TroopId + ":" + d.ReferencedId)),
                        string.Join("|", actual.Diagnostics.Select(d => d.Code + ":" + d.TroopId + ":" + d.ReferencedId)));
                    var a = new TroopClassifier(actual, new[] { "a" }); var b = new TroopClassifier(expected, new[] { "a" });
                    foreach (var troop in definitions) {
                        Equal(b.Classify(troop.Id).Status, a.Classify(troop.Id).Status);
                        Equal(string.Join(",", expected.GetAncestors(troop.Id)), string.Join(",", actual.GetAncestors(troop.Id)));
                    }
                }
            });
            Test("S02 deep 10000 node graph yields within operation limits", () => {
                using (var job = new UpgradeTreeBuildOperation(Enumerable.Range(0, 10000)
                    .Select(i => Troop("s" + i, i == 9999 ? new string[0] : new[] { "s" + (i + 1) })))) {
                    int slices = 0; double maximum = 0;
                    while (!job.IsCompleted && slices < 100000) {
                        var budget = new PlannerWorkBudget(43, 1); var watch = Stopwatch.StartNew();
                        job.Advance(budget); maximum = Math.Max(maximum, watch.Elapsed.TotalMilliseconds);
                        True(budget.Operations <= 43); slices++;
                    }
                    True(job.IsCompleted); Equal(10000, job.Result.TroopCount); Equal(9999, job.Result.EdgeCount);
                    Equal(9999, job.Result.GetAncestors("s9999").Count); True(slices > 1);
                    Console.WriteLine("METRIC staged_graph nodes=10000 slices=" + slices + " max_slice_ms=" +
                        maximum.ToString("F3", System.Globalization.CultureInfo.InvariantCulture));
                }
            });
            Test("S03 wide adjacency also yields per edge", () => {
                var leaves = Enumerable.Range(0, 2000).Select(i => "leaf" + i).ToArray();
                using (var job = new UpgradeTreeBuildOperation(new[] { Troop("root", leaves) }.Concat(leaves.Select(id => Troop(id))))) {
                    var graph = DrainBuild(job, 19); Equal(2000, graph.EdgeCount); Equal(2001, graph.TroopCount);
                    Equal(1, graph.GetAncestors("leaf1999").Count);
                }
            });
            Test("S04 graph faults cannot later publish a partial graph", () => {
                using (var job = new UpgradeTreeBuildOperation(new[] { Troop("a"), Troop("a") })) {
                    Throws<ArgumentException>(() => job.Advance(new PlannerWorkBudget(100, 1000)));
                    True(job.Result == null); True(!job.IsCompleted);
                    Throws<ObjectDisposedException>(() => job.Advance(new PlannerWorkBudget(1, 1)));
                }
                using (var job = new UpgradeTreeBuildOperation(new TroopDefinition[] { null }))
                    Throws<ArgumentException>(() => job.Advance(new PlannerWorkBudget(100, 1000)));
            });
            Test("S05 cancelling a graph job releases its input enumerator", () => {
                bool released = false; var job = new UpgradeTreeBuildOperation(TrackedDefinitions(() => released = true));
                job.Advance(new PlannerWorkBudget(1, 1000)); True(!released); job.Dispose();
                True(released); True(job.Result == null); job.Dispose();
                Throws<ObjectDisposedException>(() => job.Advance(new PlannerWorkBudget(1, 1)));
            });
            Test("S06 cooperative budgets reject invalid limits and bound work", () => {
                Throws<ArgumentOutOfRangeException>(() => new PlannerWorkBudget(0, 1));
                Throws<ArgumentOutOfRangeException>(() => new PlannerWorkBudget(1, 0));
                Throws<ArgumentOutOfRangeException>(() => new PlannerWorkBudget(1, double.NaN));
                Throws<ArgumentOutOfRangeException>(() => new PlannerWorkBudget(1, double.PositiveInfinity));
                var budget = new PlannerWorkBudget(2, 1000); True(budget.TrySpend()); True(budget.TrySpend());
                True(!budget.TrySpend()); Equal(2, budget.Operations);
            });
            Test("S07 quantity maintenance rejects unknown counts and preserves direction proportions", () => {
                var preset = Assigned(new TrainingAllocation("shared", "a", 12), new TrainingAllocation("shared", "b", 8));
                var result = TrainingAllocationService.ClampToCounts(preset, new Dictionary<string, int> { ["shared"] = 10 });
                Equal(6, result.Allocations[0].Count); Equal(4, result.Allocations[1].Count);
                Equal(12, preset.TrainingAllocations[0].Count);
                Throws<ArgumentException>(() => TrainingAllocationService.ClampToCounts(preset, new Dictionary<string, int>()));
                Throws<ArgumentException>(() => TrainingAllocationService.ClampToCounts(preset, new Dictionary<string, int> { ["shared"] = -1 }));
                Equal(0, TrainingAllocationService.ClampToCounts(preset, new Dictionary<string, int> { ["shared"] = 0 }).Allocations.Count);
            });
            Test("S08 confirmed shrink then recovery before a tick never regrows assignments", () => {
                var source = new RefreshSource { Snapshot = new PlannerSnapshot(Roster(Member("shared", 10)), Roster()) };
                var refresh = Coordinator(source, Assigned(new TrainingAllocation("shared", "a", 12), new TrainingAllocation("shared", "b", 8)));
                refresh.SetForeground(false); refresh.NotifyMainRosterChanged();
                source.Snapshot = new PlannerSnapshot(Roster(Member("shared", 20)), Roster()); refresh.NotifyMainRosterChanged();
                Equal(6, refresh.Preset.TrainingAllocations[0].Count); Equal(4, refresh.Preset.TrainingAllocations[1].Count);
                refresh.Tick(100); Equal(2, source.AllocationReads);
                Equal(0, source.Reads); Equal(0, source.Probes); Equal(0, source.GraphReads); True(refresh.Result == null);
            });
            Test("S09 failed event count reads never zero assignments or bypass backoff", () => {
                var source = new RefreshSource { ProbeAvailable = false };
                var refresh = Coordinator(source, Assigned(new TrainingAllocation("shared", "a", 12)));
                refresh.SetForeground(false); refresh.NotifyMainRosterChanged();
                for (int i = 0; i < 100; i++) refresh.NotifyMainRosterChanged();
                Equal(1, source.AllocationReads); Equal(12, refresh.Preset.TrainingAllocations[0].Count);
                source.ProbeAvailable = true; source.Snapshot = new PlannerSnapshot(Roster(Member("shared", 20)), Roster());
                refresh.Tick(0.99); Equal(1, source.AllocationReads); refresh.Tick(0.02); Equal(2, source.AllocationReads);
                Equal(12, refresh.Preset.TrainingAllocations[0].Count); Equal(0, source.Reads);
            });
            Test("S10 hidden catalog warmup completes without reading any rosters", () => {
                var source = new StagedSource { PendingSteps = 3 }; var refresh = Coordinator(source);
                refresh.SetForeground(false); refresh.InvalidateCatalog();
                for (int i = 0; i < 4; i++) { refresh.Tick(0); True(refresh.Result == null); }
                Equal(4, source.Advances); Equal(0, source.GraphReads); Equal(0, source.Probes); Equal(0, source.Reads);
                for (int i = 0; i < 6000; i++) refresh.Tick(0.01);
                Equal(4, source.Advances); refresh.SetForeground(true); refresh.NotifyChanged(); refresh.Tick(0.2);
                Equal(PlannerRefreshStatus.Ready, refresh.Status); Equal(1, source.Reads); Equal(4, source.Advances);
            });
            Test("S11 catalog invalidation and disposal reject stale staged completion", () => {
                var source = new StagedSource { PendingSteps = 1 }; var refresh = Coordinator(source);
                refresh.InvalidateCatalog(); refresh.Tick(0);
                source.BeforeAdvance = () => {
                    source.BeforeAdvance = null; refresh.InvalidateCatalog();
                    source.Graph = new UpgradeTreeAnalyzer(new[] { Troop("other") });
                };
                refresh.Tick(0); Equal(0, source.Reads); True(refresh.Result == null);
                refresh.Tick(0); True(!refresh.Result.Targets[0].IsAvailable); Equal(2, source.Resets);
                refresh.Dispose(); Equal(3, source.Resets); refresh.Tick(100); Equal(3, source.Advances);
            });
            Test("S12 visible pending catalog publishes only a current complete result", () => {
                var source = new StagedSource { PendingSteps = 3 }; var refresh = Coordinator(source);
                for (int i = 0; i < 3; i++) { refresh.NotifyChanged(); refresh.Tick(0); True(refresh.Result == null); }
                source.Snapshot = new PlannerSnapshot(Roster(Member("a", 7)), Roster()); source.MemberVersion++;
                refresh.Tick(0); Equal(7, refresh.Result.MemberCount); Equal(1, source.Reads); Equal(0, source.GraphReads);
            });
            Test("S13 quantity maintenance runs while catalog construction is pending", () => {
                var source = new StagedSource { PendingSteps = 5, Snapshot = new PlannerSnapshot(Roster(Member("shared", 20)), Roster()) };
                var refresh = Coordinator(source, Assigned(new TrainingAllocation("shared", "a", 12), new TrainingAllocation("shared", "b", 8)));
                refresh.SetForeground(false); refresh.InvalidateCatalog(); refresh.Tick(0);
                source.Snapshot = new PlannerSnapshot(Roster(Member("shared", 10)), Roster()); refresh.NotifyMainRosterChanged();
                refresh.Tick(0); Equal(6, refresh.Preset.TrainingAllocations[0].Count);
                Equal(2, source.AllocationReads); Equal(2, source.Advances); Equal(0, source.Reads); Equal(0, source.Probes);
            });
            Test("S14 reentrant preset changes discard obsolete assignment counts", () => {
                var source = new RefreshSource(); var refresh = Coordinator(source, Assigned(new TrainingAllocation("shared", "a", 12)));
                var next = Preset(Target("b", 100)); refresh.SetForeground(false);
                source.DuringAllocationRead = () => { source.DuringAllocationRead = null; refresh.SetPreset(next); };
                refresh.NotifyMainRosterChanged(); True(ReferenceEquals(next, refresh.Preset));
                refresh.Tick(100); Equal(1, source.AllocationReads); Equal(0, source.GraphReads); True(refresh.Result == null);
            });
            Test("S15 rebinding a preset reuses targets without stale quantities or capacity", () => {
                var graph = StandardGraph(); var prepared = new PreparedComposition(Assigned(new TrainingAllocation("shared", "a", 12)), graph);
                var next = new CompositionPreset("new", "New", new[] { Target("a", 60), Target("b", 40) },
                    CapacityMode.Manual, 123, new[] { new TrainingAllocation("shared", "b", 8) });
                var members = Roster(Member("shared", 20)); var rebound = prepared.WithPreset(next).Calculate(100, members, Roster());
                var expected = CompositionCalculator.Calculate(next, 100, members, Roster(), graph);
                Equal(expected.Quotas.Targets["a"], rebound.Quotas.Targets["a"]);
                Equal(expected.Targets[1].TrainingCount.Value, rebound.Targets[1].TrainingCount.Value);
                var changed = prepared.WithPreset(Preset(Target("a", 100))).Calculate(100, members, Roster());
                Equal(20, changed.Targets[0].TrainingCount.Value);
                Throws<ArgumentException>(() => prepared.WithPreset(Preset(Target("a", 101))));
            });
            Test("S16 catalog warmup failures are isolated and retried with backoff", () => {
                var source = new StagedSource { BeforeAdvance = () => { throw new InvalidOperationException("Catalog failure"); } };
                int errors = 0; var refresh = new PlannerRefreshCoordinator(source, Preset(), e => errors++);
                refresh.SetForeground(false); refresh.InvalidateCatalog(); refresh.Tick(0);
                refresh.Tick(0.9); Equal(1, source.Advances); refresh.Tick(0.11); Equal(2, source.Advances); Equal(2, errors);
                source.BeforeAdvance = null; refresh.Tick(2); Equal(3, source.Advances); Equal(0, source.Reads);
                refresh.Tick(100); Equal(3, source.Advances);
            });
            Test("S17 catalog cleanup exceptions cannot escape lifecycle invalidation", () => {
                var source = new StagedSource { DuringReset = () => { throw new InvalidOperationException("Reset failure"); } };
                int errors = 0; var refresh = new PlannerRefreshCoordinator(source, Preset(), e => errors++);
                refresh.SetForeground(false); refresh.InvalidateCatalog(); Equal(1, errors);
                source.DuringReset = null; refresh.Tick(1); Equal(1, source.Advances);
                refresh.Dispose(); Equal(PlannerRefreshStatus.Disposed, refresh.Status);
            });
            Test("S18 preview events cannot commit temporary assignment reductions", () => {
                var source = new RefreshSource { Temporary = true, Snapshot = new PlannerSnapshot(Roster(Member("shared", 10)), Roster()) };
                var refresh = Coordinator(source, Assigned(new TrainingAllocation("shared", "a", 12), new TrainingAllocation("shared", "b", 8)));
                refresh.NotifyMainRosterChanged(); refresh.Tick(0);
                Equal(12, refresh.Preset.TrainingAllocations[0].Count); Equal(6, refresh.Result.Targets[0].TrainingCount.Value);
                Equal(0, source.AllocationReads);
                source.Temporary = false; source.Context++;
                source.Snapshot = new PlannerSnapshot(Roster(Member("shared", 20)), Roster());
                refresh.SetForeground(false); refresh.NotifyMainRosterChanged();
                Equal(12, refresh.Preset.TrainingAllocations[0].Count); Equal(1, source.AllocationReads);
            });
            Test("S19 successful catalog recovery restores immediate event count capture", () => {
                var source = new StagedSource { GraphAvailable = false, Snapshot = new PlannerSnapshot(Roster(Member("shared", 20)), Roster()) };
                var refresh = Coordinator(source, Assigned(new TrainingAllocation("shared", "a", 12), new TrainingAllocation("shared", "b", 8)));
                refresh.SetForeground(false); refresh.InvalidateCatalog(); refresh.Tick(0);
                Equal(1, source.AllocationReads); Equal(PlannerRefreshStatus.Unavailable, refresh.Status);
                source.GraphAvailable = true; refresh.Tick(1);
                source.Snapshot = new PlannerSnapshot(Roster(Member("shared", 10)), Roster()); refresh.NotifyMainRosterChanged();
                Equal(2, source.AllocationReads); Equal(6, refresh.Preset.TrainingAllocations[0].Count);
                Equal(0, source.Reads); Equal(0, source.GraphReads);
            });
        }
    }
}
