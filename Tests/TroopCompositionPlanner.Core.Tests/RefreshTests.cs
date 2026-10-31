using System;
using System.Collections.Generic;
using System.Linq;
using TroopCompositionPlanner.Core.Calculations;
using TroopCompositionPlanner.Core.Classification;
using TroopCompositionPlanner.Core.Models;
using TroopCompositionPlanner.Core.Refresh;

namespace TroopCompositionPlanner.Core.Tests
{
    internal static partial class Program
    {
        private class RefreshSource : IPlannerDataSource
        {
            public long Context = 1, MembersToken = 2, PrisonersToken = 3;
            public int MemberVersion, PrisonerVersion, Limit = 100, Heroes;
            public bool Temporary, ProbeAvailable = true, ReadAvailable = true, GraphAvailable = true, ThrowOnRead;
            public int Probes, Reads, GraphReads, AllocationReads;
            public PlannerSnapshot Snapshot = new PlannerSnapshot(Roster(Member("a", 10)), Roster());
            public UpgradeTreeAnalyzer Graph = StandardGraph();
            public Action DuringRead;
            public Action DuringGraphRead;
            public Action DuringAllocationRead;
            public RosterStamp Stamp() => new RosterStamp(Context, MembersToken, PrisonersToken,
                MemberVersion, PrisonerVersion, Heroes, Limit, Temporary);
            public bool TryProbe(out RosterStamp stamp)
            {
                Probes++; stamp = ProbeAvailable ? Stamp() : null; return ProbeAvailable;
            }
            public bool TryRead(RosterStamp expected, out PlannerSnapshot snapshot)
            {
                Reads++; DuringRead?.Invoke();
                if (ThrowOnRead) throw new InvalidOperationException("Synthetic read failure");
                snapshot = ReadAvailable ? Snapshot : null; return ReadAvailable;
            }
            public bool TryReadGraph(out UpgradeTreeAnalyzer graph)
            {
                DuringGraphRead?.Invoke();
                GraphReads++; graph = GraphAvailable ? Graph : null; return GraphAvailable;
            }
            public bool TryReadAllocationCounts(IReadOnlyCollection<string> sourceIds, out IReadOnlyDictionary<string, int> counts)
            {
                AllocationReads++; counts = null;
                DuringAllocationRead?.Invoke();
                if (!ProbeAvailable || !ReadAvailable) return false;
                if (ThrowOnRead) throw new InvalidOperationException("Synthetic count read failure");
                counts = sourceIds.ToDictionary(id => id,
                    id => Snapshot.Members.Entries.Where(e => e.TroopId == id && !e.IsHero).Sum(e => e.Count), StringComparer.Ordinal);
                return true;
            }
        }

        private static PlannerRefreshCoordinator Coordinator(RefreshSource source, CompositionPreset preset = null) =>
            new PlannerRefreshCoordinator(source, preset ?? Preset(Target("a", 100)), exception => { });

        private static void RegisterRefreshTests()
        {
            Test("R01 stable versions only probe without copying or rebuilding graph", () => {
                var source = new RefreshSource(); var refresh = Coordinator(source);
                refresh.Tick(0); var result = refresh.Result;
                for (int i = 0; i < 100; i++) refresh.Tick(PlannerRefreshCoordinator.PollSeconds);
                Equal(101, source.Probes); Equal(1, source.Reads); Equal(1, source.GraphReads);
                True(ReferenceEquals(result, refresh.Result)); Equal(PlannerRefreshStatus.Ready, refresh.Status);
            });
            Test("R02 burst events are coalesced without bypassing throttle", () => {
                var source = new RefreshSource(); var refresh = Coordinator(source); refresh.Tick(0);
                for (int i = 0; i < 100; i++) { refresh.NotifyChanged(); refresh.Tick(0); }
                Equal(1, source.Reads); True(refresh.Result == null);
                refresh.Tick(0.2); Equal(2, source.Reads); Equal(1, source.GraphReads);
            });
            Test("R03 capacity and hero changes refresh even with unchanged versions", () => {
                var source = new RefreshSource(); var refresh = Coordinator(source); refresh.Tick(0);
                source.Limit = 150; refresh.Tick(0.2); Equal(150, refresh.Result.Quotas.Targets["a"]);
                source.Heroes = 2; source.Snapshot = new PlannerSnapshot(Roster(Member("a", 10), Member("hero", 2, hero: true)), Roster());
                refresh.Tick(0.2); Equal(148, refresh.Result.Quotas.Targets["a"]); Equal(3, source.Reads);
            });
            Test("R04 prisoner version changes independently without polluting active counts", () => {
                var source = new RefreshSource(); var refresh = Coordinator(source); refresh.Tick(0);
                source.PrisonerVersion++; source.Snapshot = new PlannerSnapshot(Roster(Member("a", 10)), Roster(Member("a", 7)));
                refresh.Tick(0.2); Equal(7, refresh.Result.Prisoners.TargetCount); Equal(10, refresh.Result.Targets[0].ActiveCount.Value);
            });
            Test("R05 replacement roster and context invalidate equal version counters", () => {
                var source = new RefreshSource(); var refresh = Coordinator(source); refresh.Tick(0);
                source.MembersToken++; source.Snapshot = new PlannerSnapshot(Roster(Member("a", 3)), Roster());
                refresh.Tick(0.2); Equal(3, refresh.Result.MemberCount);
                source.PrisonersToken++; refresh.Tick(0.2);
                source.Context++; refresh.Tick(0.2); Equal(4, source.Reads);
            });
            Test("R06 immutable scheme identity refreshes even when IDs are identical", () => {
                var source = new RefreshSource(); var refresh = Coordinator(source); refresh.Tick(0);
                var next = Preset(Target("a", 50)); refresh.SetPreset(next); True(refresh.Result == null);
                refresh.Tick(0.2); Equal(50, refresh.Result.Quotas.Targets["a"]); Equal(1, source.GraphReads);
                refresh.SetPreset(next); refresh.Tick(0.2); Equal(2, source.Reads);
                Throws<ArgumentException>(() => refresh.SetPreset(Preset(Target("a", 101))));
                True(ReferenceEquals(next, refresh.Preset)); Equal(PlannerRefreshStatus.Ready, refresh.Status);
            });
            Test("R07 catalog invalidation rebuilds reachability and invalidates missing targets", () => {
                var source = new RefreshSource(); var refresh = Coordinator(source); refresh.Tick(0);
                source.Graph = new UpgradeTreeAnalyzer(new[] { new TroopDefinition("other", new string[0]) });
                refresh.InvalidateCatalog(); True(refresh.Result == null); refresh.Tick(0.2);
                Equal(2, source.GraphReads); True(!refresh.Result.Targets[0].IsAvailable);
                True(refresh.Result.Targets[0].Deficit == null);
            });
            Test("R08 failed probe clears stale result and recovers after backoff", () => {
                var source = new RefreshSource(); var refresh = Coordinator(source); refresh.Tick(0);
                source.ProbeAvailable = false; refresh.Tick(0.2);
                Equal(PlannerRefreshStatus.Unavailable, refresh.Status); True(refresh.Result == null);
                source.ProbeAvailable = true; refresh.Tick(0.2); Equal(2, source.Probes);
                refresh.Tick(0.8); Equal(PlannerRefreshStatus.Ready, refresh.Status); Equal(2, source.Reads);
            });
            Test("R09 unavailable catalog retries without copying rosters", () => {
                var source = new RefreshSource { GraphAvailable = false }; var refresh = Coordinator(source);
                refresh.Tick(0); Equal(1, source.GraphReads); Equal(0, source.Reads);
                source.GraphAvailable = true; refresh.Tick(1); Equal(PlannerRefreshStatus.Ready, refresh.Status);
            });
            Test("R10 failed copy does not publish partial results or rebuild cached graph", () => {
                var source = new RefreshSource(); var refresh = Coordinator(source); refresh.Tick(0);
                source.ReadAvailable = false; source.MemberVersion++; refresh.Tick(0.2);
                True(refresh.Result == null); Equal(PlannerRefreshStatus.Unavailable, refresh.Status);
                source.ReadAvailable = true; refresh.Tick(1); Equal(PlannerRefreshStatus.Ready, refresh.Status); Equal(1, source.GraphReads);
            });
            Test("R11 exception backoff remains bounded under repeated notifications", () => {
                var source = new RefreshSource { ThrowOnRead = true }; int errors = 0;
                var refresh = new PlannerRefreshCoordinator(source, Preset(), e => { errors++; throw new Exception("Sink failure"); });
                refresh.Tick(0); Equal(1, errors);
                refresh.Tick(0.9); Equal(1, errors); refresh.Tick(0.11); Equal(2, errors);
                refresh.Tick(2); Equal(3, errors); refresh.Tick(4); Equal(4, errors);
                for (int i = 0; i < 20; i++) { refresh.NotifyChanged(); refresh.Tick(0); }
                Equal(4, errors); refresh.Tick(5); Equal(5, errors); True(refresh.Result == null);
            });
            Test("R12 notification during read is preserved and never publishes obsolete data", () => {
                var source = new RefreshSource(); var refresh = Coordinator(source);
                source.DuringRead = () => { source.DuringRead = null; refresh.NotifyChanged(); };
                refresh.Tick(0); True(refresh.Result == null); refresh.Tick(0.2);
                Equal(PlannerRefreshStatus.Ready, refresh.Status); Equal(2, source.Reads);
            });
            Test("R13 campaign dispose clears references and cannot be resurrected by callback", () => {
                var source = new RefreshSource(); var refresh = Coordinator(source);
                source.DuringRead = () => refresh.Dispose(); refresh.Tick(0);
                Equal(PlannerRefreshStatus.Disposed, refresh.Status); True(refresh.Result == null); True(refresh.Preset == null);
                int reads = source.Reads; refresh.NotifyChanged(); refresh.Tick(100); refresh.Dispose(); Equal(reads, source.Reads);
                Throws<ObjectDisposedException>(() => refresh.SetPreset(Preset()));
                Throws<ObjectDisposedException>(() => refresh.InvalidateCatalog());
            });
            Test("R14 a new campaign never inherits graph or results", () => {
                var first = new RefreshSource(); var refresh = Coordinator(first); refresh.Tick(0); refresh.Dispose();
                var second = new RefreshSource(); var next = Coordinator(second); True(next.Result == null); next.Tick(0);
                Equal(1, second.GraphReads); Equal(1, second.Reads); Equal(PlannerRefreshStatus.Ready, next.Status);
            });
            Test("R15 inconsistent hero probe fails safely until data agrees", () => {
                var source = new RefreshSource { Heroes = 1 }; var refresh = Coordinator(source); refresh.Tick(0);
                Equal(PlannerRefreshStatus.Unavailable, refresh.Status); True(refresh.Result == null);
                source.Snapshot = new PlannerSnapshot(Roster(Member("hero", 1, hero: true)), Roster());
                refresh.Tick(1); Equal(99, refresh.Result.Capacity.SoldierCapacity);
            });
            Test("R16 real roster shrink and recovery derive new shares without changing preset", () => {
                var source = new RefreshSource { Snapshot = new PlannerSnapshot(Roster(Member("shared", 10)), Roster()) };
                var refresh = Coordinator(source, Assigned(new TrainingAllocation("shared", "a", 12), new TrainingAllocation("shared", "b", 8)));
                refresh.Tick(0); Equal(5, refresh.Result.Targets[0].TrainingCount.Value); Equal(12, refresh.Preset.TrainingAllocations[0].Count);
                source.MemberVersion++; source.Snapshot = new PlannerSnapshot(Roster(Member("shared", 20)), Roster());
                refresh.Tick(0.2); Equal(10, refresh.Result.Targets[0].TrainingCount.Value); Equal(0, refresh.Result.UnassignedAmbiguousCount);
            });
            Test("R17 cancelled temporary transfers restore automatic training counts", () => {
                var source = new RefreshSource { Snapshot = new PlannerSnapshot(Roster(Member("shared", 20)), Roster()) };
                var refresh = Coordinator(source, Assigned(new TrainingAllocation("shared", "a", 12), new TrainingAllocation("shared", "b", 8)));
                refresh.Tick(0); source.Temporary = true; source.Context++;
                source.Snapshot = new PlannerSnapshot(Roster(Member("shared", 10)), Roster()); refresh.Tick(0.2);
                Equal(5, refresh.Result.Targets[0].TrainingCount.Value); Equal(12, refresh.Preset.TrainingAllocations[0].Count);
                source.MemberVersion++; source.Snapshot = new PlannerSnapshot(Roster(Member("shared", 20)), Roster()); refresh.Tick(0.2);
                Equal(10, refresh.Result.Targets[0].TrainingCount.Value); // Preview derives fresh current headcounts.
                source.Temporary = false; source.Context++; refresh.NotifyChanged(); refresh.Tick(0.2);
                Equal(10, refresh.Result.Targets[0].TrainingCount.Value); Equal(0, refresh.Result.UnassignedAmbiguousCount);
            });
            Test("R18 completed transfer computes actual shares without writing legacy config", () => {
                var source = new RefreshSource { Snapshot = new PlannerSnapshot(Roster(Member("shared", 20)), Roster()) };
                var refresh = Coordinator(source, Assigned(new TrainingAllocation("shared", "a", 12), new TrainingAllocation("shared", "b", 8)));
                refresh.Tick(0); source.Temporary = true; source.Context++;
                source.Snapshot = new PlannerSnapshot(Roster(Member("shared", 10)), Roster()); refresh.Tick(0.2);
                source.Temporary = false; source.Context++; refresh.NotifyChanged(); refresh.Tick(0.2);
                Equal(5, refresh.Result.Targets[0].TrainingCount.Value); Equal(12, refresh.Preset.TrainingAllocations[0].Count); Equal(8, refresh.Preset.TrainingAllocations[1].Count);
            });
            Test("R19 screen replacement discards the previous screen preview", () => {
                var source = new RefreshSource { Temporary = true, Snapshot = new PlannerSnapshot(Roster(Member("shared", 10)), Roster()) };
                var refresh = Coordinator(source, Assigned(new TrainingAllocation("shared", "a", 12), new TrainingAllocation("shared", "b", 8)));
                refresh.Tick(0); Equal(5, refresh.Result.Targets[0].TrainingCount.Value);
                source.Context++; source.Snapshot = new PlannerSnapshot(Roster(Member("shared", 20)), Roster());
                refresh.Tick(0.2); Equal(10, refresh.Result.Targets[0].TrainingCount.Value);
            });
            Test("R20 prepared calculation matches uncached results across roster changes", () => {
                var graph = StandardGraph(); var preset = Preset(Target("a", 70), Target("b", 20));
                var prepared = new PreparedComposition(preset, graph);
                for (int i = 0; i < 30; i++) {
                    var members = Roster(Member("a", i), Member("shared", 30 - i)); var prisoners = Roster(Member("low_a", i));
                    var actual = prepared.Calculate(100 + i, members, prisoners);
                    var expected = CompositionCalculator.Calculate(preset, 100 + i, members, prisoners, graph);
                    Equal(expected.ResolvedTargetDeficit, actual.ResolvedTargetDeficit); Equal(expected.FreeOccupation, actual.FreeOccupation);
                    Equal(expected.Prisoners.PotentialReinforcements, actual.Prisoners.PotentialReinforcements);
                }
            });
            Test("R21 invalid tick duration and missing source are rejected", () => {
                var refresh = Coordinator(new RefreshSource());
                Throws<ArgumentOutOfRangeException>(() => refresh.Tick(-1));
                Throws<ArgumentOutOfRangeException>(() => refresh.Tick(double.NaN));
                Throws<ArgumentOutOfRangeException>(() => refresh.Tick(double.PositiveInfinity));
                Throws<ArgumentNullException>(() => new PlannerRefreshCoordinator(null, Preset(), e => { }));
            });
            Test("R22 version and temporary flags independently participate in stamp equality", () => {
                var source = new RefreshSource(); var first = source.Stamp(); True(first.Equals(source.Stamp()));
                source.MemberVersion++; True(!first.Equals(source.Stamp())); source.MemberVersion--;
                source.Temporary = true; True(!first.Equals(source.Stamp()));
                True(!first.Equals((RosterStamp)null)); True(!first.Equals(new object()));
            });
            Test("R23 catalog invalidation during loading cannot publish an outdated graph", () => {
                var source = new RefreshSource(); var refresh = Coordinator(source);
                source.DuringGraphRead = () => { source.DuringGraphRead = null; refresh.InvalidateCatalog(); };
                refresh.Tick(0); Equal(0, source.Reads); True(refresh.Result == null);
                source.Graph = new UpgradeTreeAnalyzer(new[] { new TroopDefinition("other", new string[0]) });
                refresh.Tick(0.2); Equal(2, source.GraphReads); True(!refresh.Result.Targets[0].IsAvailable);
            });
            Test("R24 dispose during catalog read remains terminal", () => {
                var source = new RefreshSource(); var refresh = Coordinator(source);
                source.DuringGraphRead = () => refresh.Dispose(); refresh.Tick(0);
                Equal(0, source.Reads); True(refresh.Result == null); True(refresh.Preset == null);
                Equal(PlannerRefreshStatus.Disposed, refresh.Status);
            });
            Test("R25 changing scheme during a copy discards the previous calculation", () => {
                var source = new RefreshSource(); var refresh = Coordinator(source);
                source.DuringRead = () => { source.DuringRead = null; refresh.SetPreset(Preset(Target("b", 100))); };
                refresh.Tick(0); True(refresh.Result == null); refresh.Tick(0.2);
                Equal("b", refresh.Result.Targets[0].TroopId); Equal(100, refresh.Result.Targets[0].Deficit.Value);
            });
            Test("P01 hidden statistics defer event bursts until opening with fresh inputs", () => {
                var source = new RefreshSource(); var refresh = Coordinator(source); refresh.SetForeground(false); refresh.Tick(0);
                source.MemberVersion++; source.PrisonerVersion++; source.Limit = 120;
                source.Snapshot = new PlannerSnapshot(Roster(Member("a", 3)), Roster(Member("a", 7)));
                for (int i = 0; i < 1000; i++) { refresh.NotifyChanged(); refresh.Tick(1); }
                Equal(0, source.Probes); Equal(0, source.Reads); Equal(0, source.GraphReads); True(refresh.Result == null);
                refresh.SetForeground(true); refresh.NotifyChanged(); refresh.Tick(0.2);
                Equal(1, source.Reads); Equal(3, refresh.Result.MemberCount);
                Equal(120, refresh.Result.Capacity.GameLimit); Equal(7, refresh.Result.Prisoners.TargetCount);
            });
            Test("P02 hidden idle and repeated foreground calls preserve caches", () => {
                var source = new RefreshSource(); var refresh = Coordinator(source); refresh.Tick(0);
                refresh.SetForeground(false); refresh.Tick(3600); Equal(1, source.Probes);
                refresh.SetForeground(true); refresh.Tick(0.2); Equal(2, source.Probes); Equal(1, source.Reads);
                for (int i = 0; i < 1000; i++) { refresh.SetForeground(true); refresh.Tick(0); }
                Equal(2, source.Probes); Equal(1, source.GraphReads);
            });
            Test("P03 screen transitions cannot defeat failure backoff", () => {
                var source = new RefreshSource { ProbeAvailable = false }; var refresh = Coordinator(source); refresh.Tick(0);
                for (int i = 0; i < 1000; i++) { refresh.SetForeground(false); refresh.SetForeground(true); refresh.Tick(0); }
                Equal(1, source.Probes); refresh.Tick(1); Equal(2, source.Probes);
            });
            Test("P04 simulated idle frames keep graph and roster work constant", () => {
                foreach (bool foreground in new[] { false, true }) {
                    var source = new RefreshSource(); var refresh = Coordinator(source); refresh.SetForeground(foreground);
                    refresh.Tick(0);
                    for (int i = 0; i < 6000; i++) refresh.Tick(0.01);
                    True(source.Probes <= (foreground ? 301 : 0));
                    Equal(foreground ? 1 : 0, source.Reads); Equal(foreground ? 1 : 0, source.GraphReads);
                    int probes = source.Probes;
                    refresh.Tick(3600); Equal(foreground ? 1 : 0, source.Reads);
                    True(source.Probes - probes <= (foreground ? 1 : 0)); // No catch-up loop after a long pause.
                }
            });
            Test("P10 legacy assignments do not cause any hidden roster work", () => {
                var source = new RefreshSource { Snapshot = new PlannerSnapshot(Roster(Member("shared", 20)), Roster()) };
                var refresh = Coordinator(source, Assigned(new TrainingAllocation("shared", "a", 12), new TrainingAllocation("shared", "b", 8)));
                refresh.SetForeground(false); refresh.Tick(0); Equal(0, source.AllocationReads);
                for (int i = 0; i < 6000; i++) refresh.Tick(0.01);
                Equal(0, source.Probes); Equal(0, source.GraphReads); Equal(0, source.Reads);
                source.MemberVersion++; source.Snapshot = new PlannerSnapshot(Roster(Member("shared", 10)), Roster());
                for (int i = 0; i < 100; i++) { refresh.NotifyChanged(); refresh.Tick(0); }
                Equal(0, source.AllocationReads); refresh.Tick(0.2);
                Equal(12, refresh.Preset.TrainingAllocations[0].Count); Equal(8, refresh.Preset.TrainingAllocations[1].Count);
                source.MemberVersion++; source.Snapshot = new PlannerSnapshot(Roster(Member("shared", 20)), Roster());
                refresh.NotifyChanged(); refresh.Tick(0.2); Equal(12, refresh.Preset.TrainingAllocations[0].Count);
                True(refresh.Result == null); Equal(0, source.AllocationReads);
                refresh.Tick(3600); Equal(0, source.Probes); Equal(0, source.GraphReads);
                refresh.SetForeground(true); refresh.Tick(0.2);
                Equal(0, refresh.Result.UnassignedAmbiguousCount); Equal(10, refresh.Result.Targets[0].TrainingCount.Value); Equal(1, source.Reads);
            });
            Test("P11 closing preview defers automatic recalculation until opening", () => {
                foreach (bool cancelled in new[] { true, false }) {
                    var source = new RefreshSource { Temporary = true, Snapshot = new PlannerSnapshot(Roster(Member("shared", 10)), Roster()) };
                    var refresh = Coordinator(source, Assigned(new TrainingAllocation("shared", "a", 12), new TrainingAllocation("shared", "b", 8)));
                    refresh.Tick(0); Equal(5, refresh.Result.Targets[0].TrainingCount.Value);
                    source.Temporary = false; source.Context++;
                    source.Snapshot = new PlannerSnapshot(Roster(Member("shared", cancelled ? 20 : 10)), Roster());
                    refresh.SetForeground(false); refresh.NotifyChanged(); refresh.Tick(0.2);
                    Equal(12, refresh.Preset.TrainingAllocations[0].Count);
                    refresh.Tick(3600); Equal(1, source.Reads); Equal(0, source.AllocationReads);
                    refresh.SetForeground(true); refresh.NotifyChanged(); refresh.Tick(0.2);
                    Equal(cancelled ? 10 : 5, refresh.Result.Targets[0].TrainingCount.Value);
                }
            });
            Test("P12 equal headcount composition changes still refresh visible statistics", () => {
                var source = new RefreshSource(); var refresh = Coordinator(source, Preset(Target("a", 50), Target("b", 50)));
                refresh.Tick(0); source.MemberVersion++;
                source.Snapshot = new PlannerSnapshot(Roster(Member("b", 10)), Roster()); refresh.Tick(0.2);
                Equal(10, refresh.Result.MemberCount); Equal(0, refresh.Result.Targets[0].ActiveCount.Value);
                Equal(10, refresh.Result.Targets[1].ActiveCount.Value); Equal(2, source.Reads);
            });
            Test("P13 hidden notifications never start unnecessary failing roster reads", () => {
                var source = new RefreshSource { ProbeAvailable = false,
                    Snapshot = new PlannerSnapshot(Roster(Member("shared", 20)), Roster()) };
                var refresh = Coordinator(source, Assigned(new TrainingAllocation("shared", "a", 12)));
                refresh.SetForeground(false); refresh.Tick(0);
                for (int i = 0; i < 100; i++) { refresh.NotifyChanged(); refresh.Tick(0); }
                refresh.Tick(0.9); Equal(0, source.AllocationReads);
                refresh.Tick(0.11); Equal(0, source.AllocationReads);
                source.ProbeAvailable = true; refresh.Tick(2); Equal(PlannerRefreshStatus.Waiting, refresh.Status);
                refresh.Tick(3600); Equal(0, source.AllocationReads); Equal(0, source.Reads); Equal(0, source.GraphReads);
                refresh.SetPreset(Preset(Target("a", 100))); refresh.Tick(3600); Equal(0, source.AllocationReads);
            });
            Test("P05 repeated diagnostic code is throttled and recovers", () => {
                var limiter = new DiagnosticRateLimiter(); True(limiter.ShouldWrite("Error", 0));
                for (int i = 0; i < 10000; i++) True(!limiter.ShouldWrite("Error", 0));
                True(!limiter.ShouldWrite("Error", 29)); True(limiter.ShouldWrite("Error", 30));
            });
            Test("P06 diagnostic output has a global limit across unique errors", () => {
                var limiter = new DiagnosticRateLimiter(); int written = 0;
                for (int i = 0; i < 1000; i++) if (limiter.ShouldWrite("Code" + i, 0)) written++;
                Equal(20, written); True(limiter.ShouldWrite("NewCode", 30));
            });
            Test("P07 diagnostic key storage stays bounded", () => {
                var limiter = new DiagnosticRateLimiter(); int written = 0;
                for (int i = 0; i < 1000; i++) if (limiter.ShouldWrite("Unique" + i, i * 30)) written++;
                Equal(64, written); True(limiter.ShouldWrite("Unique0", 30000));
            });
            Test("P08 diagnostic limiter rejects invalid clock readings", () => {
                var limiter = new DiagnosticRateLimiter();
                Throws<ArgumentException>(() => limiter.ShouldWrite("", 0));
                Throws<ArgumentOutOfRangeException>(() => limiter.ShouldWrite("code", double.NaN));
                Throws<ArgumentOutOfRangeException>(() => limiter.ShouldWrite("code", -1));
            });
        }
    }
}
