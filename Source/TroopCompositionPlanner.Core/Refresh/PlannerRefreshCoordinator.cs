using System;
using System.Collections.Generic;
using System.Linq;
using TroopCompositionPlanner.Core.Calculations;
using TroopCompositionPlanner.Core.Classification;
using TroopCompositionPlanner.Core.Models;

namespace TroopCompositionPlanner.Core.Refresh
{
    // Adapter-issued identity tokens prevent replacement rosters from reusing cached versions.
    // Core never stores a game object, even as an opaque object reference.
    public sealed class RosterStamp : IEquatable<RosterStamp>
    {
        public long Context { get; }
        public long Members { get; }
        public long Prisoners { get; }
        public int MemberVersion { get; }
        public int PrisonerVersion { get; }
        public int HeroCount { get; }
        public int GameLimit { get; }
        public bool IsTemporary { get; }

        public RosterStamp(long context, long members, long prisoners, int memberVersion,
            int prisonerVersion, int heroCount, int gameLimit, bool isTemporary)
        {
            Context = context; Members = members; Prisoners = prisoners;
            if (heroCount < 0) throw new ArgumentOutOfRangeException(nameof(heroCount));
            if (gameLimit < 0) throw new ArgumentOutOfRangeException(nameof(gameLimit));
            MemberVersion = memberVersion; PrisonerVersion = prisonerVersion;
            HeroCount = heroCount; GameLimit = gameLimit; IsTemporary = isTemporary;
        }

        public bool Equals(RosterStamp other) => other != null && Context == other.Context &&
            Members == other.Members && Prisoners == other.Prisoners &&
            MemberVersion == other.MemberVersion && PrisonerVersion == other.PrisonerVersion &&
            HeroCount == other.HeroCount && GameLimit == other.GameLimit && IsTemporary == other.IsTemporary;
        public override bool Equals(object obj) => Equals(obj as RosterStamp);
        public override int GetHashCode() => Context.GetHashCode() ^ Members.GetHashCode() ^ Prisoners.GetHashCode() ^
            MemberVersion ^ PrisonerVersion ^ HeroCount ^ GameLimit ^ IsTemporary.GetHashCode();
    }

    public sealed class PlannerSnapshot
    {
        public RosterSnapshot Members { get; }
        public RosterSnapshot Prisoners { get; }
        public PlannerSnapshot(RosterSnapshot members, RosterSnapshot prisoners)
        {
            Members = members ?? throw new ArgumentNullException(nameof(members));
            Prisoners = prisoners ?? throw new ArgumentNullException(nameof(prisoners));
        }
    }

    public interface IPlannerDataSource
    {
        bool TryProbe(out RosterStamp stamp);
        bool TryRead(RosterStamp expected, out PlannerSnapshot snapshot);
        bool TryReadGraph(out UpgradeTreeAnalyzer graph);
        bool TryReadAllocationCounts(IReadOnlyCollection<string> sourceIds, out IReadOnlyDictionary<string, int> counts);
    }

    public enum PlannerCatalogStatus { Pending, Ready, Unavailable }

    // Production sources advance a bounded catalog job; simple independent sources can return a ready graph.
    public interface IPlannerStagedCatalogSource
    {
        PlannerCatalogStatus AdvanceCatalog(out UpgradeTreeAnalyzer graph);
        void ResetCatalog();
    }

    public enum PlannerRefreshStatus { Waiting, Ready, Unavailable, Disposed }

    // Single-threaded: real events capture reductions; Tick advances catalog and coalesced refresh work.
    public sealed class PlannerRefreshCoordinator : IDisposable
    {
        private readonly IPlannerDataSource source;
        private readonly Action<Exception> onError;
        private UpgradeTreeAnalyzer graph;
        private PreparedComposition prepared;
        private CompositionPreset preparedPreset;
        private CompositionPreset previewPreset;
        private RosterStamp lastStamp;
        private long generation;
        private double remaining;
        private int failures;
        private bool dirty = true;
        private bool allocationDirty = true;
        private bool warmingCatalog;
        private bool foreground = true;
        public CompositionPreset Preset { get; private set; }
        public CompositionResult Result { get; private set; }
        public PlannerRefreshStatus Status { get; private set; } = PlannerRefreshStatus.Waiting;
        public const double PollSeconds = 0.2;

        // Switching to the party screen may shorten the next probe, but cannot bypass failure backoff.
        public void SetForeground(bool value)
        {
            if (Status == PlannerRefreshStatus.Disposed || foreground == value) return;
            foreground = value;
            if (value && failures == 0) remaining = Math.Min(remaining, PollSeconds);
        }

        public PlannerRefreshCoordinator(IPlannerDataSource source, CompositionPreset preset, Action<Exception> onError)
        {
            this.source = source ?? throw new ArgumentNullException(nameof(source));
            this.onError = onError ?? throw new ArgumentNullException(nameof(onError));
            PresetValidator.RequireValid(preset);
            Preset = preset;
        }

        public void SetPreset(CompositionPreset preset)
        {
            ThrowIfDisposed();
            PresetValidator.RequireValid(preset);
            if (ReferenceEquals(Preset, preset)) return;
            Preset = preset; previewPreset = null;
            NotifyChanged();
        }

        public void NotifyChanged()
        {
            if (Status == PlannerRefreshStatus.Disposed) return;
            generation++; dirty = true; allocationDirty = true; Result = null;
            Status = PlannerRefreshStatus.Waiting;
            // Notifications do not reset the deadline: bursts cannot defeat throttling/backoff.
        }

        // Confirmed real-roster events capture reductions before a later event can restore counts.
        // While a preview is attached, permanent maintenance waits for the real roster after close.
        public void NotifyMainRosterChanged()
        {
            NotifyChanged();
            if (Status == PlannerRefreshStatus.Disposed || foreground || failures != 0 ||
                Preset.TrainingAllocations.Count == 0) return;
            try { ReconcileAssignmentCounts(generation); }
            catch (Exception exception) { ReportFailure(exception); }
        }

        public void InvalidateCatalog()
        {
            ThrowIfDisposed();
            graph = null; prepared = null; lastStamp = null; previewPreset = null;
            NotifyChanged();
            var staged = source as IPlannerStagedCatalogSource;
            warmingCatalog = staged != null;
            try { staged?.ResetCatalog(); }
            catch (Exception exception) { ReportFailure(exception); }
        }

        public void Tick(double elapsedSeconds)
        {
            if (Status == PlannerRefreshStatus.Disposed) return;
            if (double.IsNaN(elapsedSeconds) || double.IsInfinity(elapsedSeconds) || elapsedSeconds < 0)
                throw new ArgumentOutOfRangeException(nameof(elapsedSeconds));
            // Catalog warmup is a finite job. Hidden roster maintenance never calculates statistics.
            bool assignmentWork = !foreground && allocationDirty && Preset.TrainingAllocations.Count > 0;
            if (!foreground && !assignmentWork && !warmingCatalog) return;
            remaining -= elapsedSeconds;
            if (remaining > 0) return;
            long observedGeneration = generation;
            try
            {
                if (assignmentWork && !ReconcileAssignmentCounts(observedGeneration)) return;
                if (graph == null)
                {
                    var staged = source as IPlannerStagedCatalogSource;
                    // Assignment maintenance does not cause catalog loading.
                    if (!foreground && !warmingCatalog) { remaining = PollSeconds; return; }
                    UpgradeTreeAnalyzer loadedGraph;
                    var state = staged == null
                        ? (source.TryReadGraph(out loadedGraph) ? PlannerCatalogStatus.Ready : PlannerCatalogStatus.Unavailable)
                        : staged.AdvanceCatalog(out loadedGraph);
                    if (observedGeneration != generation) return;
                    if (state == PlannerCatalogStatus.Pending) { remaining = 0; return; }
                    if (state != PlannerCatalogStatus.Ready || loadedGraph == null) { Fail(); return; }
                    graph = loadedGraph; warmingCatalog = false; failures = 0;
                    Status = PlannerRefreshStatus.Waiting;
                }
                if (!foreground) { remaining = PollSeconds; return; }
                remaining = PollSeconds;
                RosterStamp stamp;
                if (!source.TryProbe(out stamp) || stamp == null) { Fail(); return; }
                if (observedGeneration != generation) return;
                if (!dirty && stamp.Equals(lastStamp)) return;
                Result = null; Status = PlannerRefreshStatus.Waiting;
                PlannerSnapshot snapshot;
                if (!source.TryRead(stamp, out snapshot) || snapshot == null) { Fail(); return; }
                if (observedGeneration != generation) return;
                if (snapshot.Members.Entries.Where(e => e.IsHero).Sum(e => e.Count) != stamp.HeroCount)
                    throw new InvalidOperationException("Roster hero count changed while reading.");
                bool sameContext = lastStamp != null && lastStamp.Context == stamp.Context &&
                    lastStamp.Members == stamp.Members && lastStamp.Prisoners == stamp.Prisoners &&
                    lastStamp.IsTemporary == stamp.IsTemporary;
                var effective = stamp.IsTemporary ? (sameContext ? previewPreset : null) ?? Preset : Preset;
                if (prepared == null || !ReferenceEquals(preparedPreset, effective))
                {
                    prepared = prepared == null ? new PreparedComposition(effective, graph) : prepared.WithPreset(effective);
                    preparedPreset = effective;
                }
                var result = prepared.Calculate(stamp.GameLimit, snapshot.Members, snapshot.Prisoners);
                if (observedGeneration != generation) return; // Preserve notifications received during a read.
                var allocations = result.TrainingAllocation.Allocations;
                if (!effective.TrainingAllocations.Select(a => Tuple.Create(a.SourceTroopId, a.TargetTroopId, a.Count))
                    .SequenceEqual(allocations.Select(a => Tuple.Create(a.SourceTroopId, a.TargetTroopId, a.Count))))
                    effective = new CompositionPreset(effective.Id, effective.Name, effective.Targets,
                        effective.CapacityMode, effective.ManualCapacity, allocations);
                if (stamp.IsTemporary) previewPreset = effective;
                else { Preset = effective; previewPreset = null; }
                lastStamp = stamp; Result = result; dirty = false; allocationDirty = false; failures = 0;
                Status = PlannerRefreshStatus.Ready;
            }
            catch (Exception exception)
            {
                ReportFailure(exception);
            }
        }

        private bool ReconcileAssignmentCounts(long observedGeneration)
        {
            var ids = Preset.TrainingAllocations.Select(a => a.SourceTroopId).Distinct(StringComparer.Ordinal).ToArray();
            IReadOnlyDictionary<string, int> counts;
            if (!source.TryReadAllocationCounts(ids, out counts) || counts == null) { Fail(); return false; }
            if (observedGeneration != generation) return false;
            var allocations = TrainingAllocationService.ClampToCounts(Preset, counts).Allocations;
            if (!Preset.TrainingAllocations.Select(a => Tuple.Create(a.SourceTroopId, a.TargetTroopId, a.Count))
                .SequenceEqual(allocations.Select(a => Tuple.Create(a.SourceTroopId, a.TargetTroopId, a.Count))))
                Preset = new CompositionPreset(Preset.Id, Preset.Name, Preset.Targets,
                    Preset.CapacityMode, Preset.ManualCapacity, allocations);
            allocationDirty = false; failures = 0; Status = PlannerRefreshStatus.Waiting;
            // No UI result was calculated; opening will still read a fresh complete snapshot.
            return true;
        }

        private void ReportFailure(Exception exception)
        {
            Fail();
            try { onError(exception); } catch (Exception) { }
        }

        private void Fail()
        {
            if (Status == PlannerRefreshStatus.Disposed) return;
            Result = null; dirty = true; Status = PlannerRefreshStatus.Unavailable;
            failures = Math.Min(failures + 1, 4);
            remaining = Math.Min(5, Math.Pow(2, failures - 1));
        }

        private void ThrowIfDisposed()
        {
            if (Status == PlannerRefreshStatus.Disposed) throw new ObjectDisposedException(nameof(PlannerRefreshCoordinator));
        }

        public void Dispose()
        {
            if (Status == PlannerRefreshStatus.Disposed) return;
            generation++; Result = null; graph = null; prepared = null; preparedPreset = null;
            lastStamp = null; previewPreset = null; Preset = null; Status = PlannerRefreshStatus.Disposed;
            warmingCatalog = false;
            try { (source as IPlannerStagedCatalogSource)?.ResetCatalog(); }
            catch (Exception exception) { try { onError(exception); } catch (Exception) { } }
        }
    }
}
