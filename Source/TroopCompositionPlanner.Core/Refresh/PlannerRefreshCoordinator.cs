using System;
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
    }

    public enum PlannerRefreshStatus { Waiting, Ready, Unavailable, Disposed }

    // Single-threaded: events invalidate; Tick coalesces visible refreshes and allocation maintenance.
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
            Preset = preset; previewPreset = null; prepared = null;
            NotifyChanged();
        }

        public void NotifyChanged()
        {
            if (Status == PlannerRefreshStatus.Disposed) return;
            generation++; dirty = true; Result = null;
            Status = PlannerRefreshStatus.Waiting;
            // Notifications do not reset the deadline: bursts cannot defeat throttling/backoff.
        }

        public void InvalidateCatalog()
        {
            ThrowIfDisposed();
            graph = null; prepared = null; lastStamp = null; previewPreset = null;
            NotifyChanged();
        }

        public void Tick(double elapsedSeconds)
        {
            if (Status == PlannerRefreshStatus.Disposed) return;
            if (double.IsNaN(elapsedSeconds) || double.IsInfinity(elapsedSeconds) || elapsedSeconds < 0)
                throw new ArgumentOutOfRangeException(nameof(elapsedSeconds));
            // Hidden statistics have no consumer. Only explicit changes with existing assignments
            // need one real-roster reconciliation, so a later recovery cannot expand a reduction.
            if (!foreground && (!dirty || Preset.TrainingAllocations.Count == 0)) return;
            remaining -= elapsedSeconds;
            if (remaining > 0) return;
            remaining = PollSeconds;
            long observedGeneration = generation;
            try
            {
                RosterStamp stamp;
                if (!source.TryProbe(out stamp) || stamp == null) { Fail(); return; }
                if (observedGeneration != generation) return;
                if (!dirty && stamp.Equals(lastStamp)) return;
                Result = null; Status = PlannerRefreshStatus.Waiting;
                if (graph == null)
                {
                    UpgradeTreeAnalyzer loadedGraph;
                    if (!source.TryReadGraph(out loadedGraph) || loadedGraph == null) { Fail(); return; }
                    if (observedGeneration != generation) return;
                    graph = loadedGraph;
                }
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
                    prepared = new PreparedComposition(effective, graph);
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
                lastStamp = stamp; Result = result; dirty = false; failures = 0;
                Status = PlannerRefreshStatus.Ready;
            }
            catch (Exception exception)
            {
                Fail();
                // Diagnostics must not break the original game/UI when a sink fails.
                try { onError(exception); } catch (Exception) { }
            }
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
        }
    }
}
