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
        public long OtherMembers { get; }
        public long OtherPrisoners { get; }
        public int OtherMemberVersion { get; }
        public int OtherPrisonerVersion { get; }

        public RosterStamp(long context, long members, long prisoners, int memberVersion,
            int prisonerVersion, int heroCount, int gameLimit, bool isTemporary,
            long otherMembers = 0, long otherPrisoners = 0, int otherMemberVersion = 0, int otherPrisonerVersion = 0)
        {
            Context = context; Members = members; Prisoners = prisoners;
            if (heroCount < 0) throw new ArgumentOutOfRangeException(nameof(heroCount));
            if (gameLimit < 0) throw new ArgumentOutOfRangeException(nameof(gameLimit));
            MemberVersion = memberVersion; PrisonerVersion = prisonerVersion;
            HeroCount = heroCount; GameLimit = gameLimit; IsTemporary = isTemporary;
            OtherMembers = otherMembers; OtherPrisoners = otherPrisoners;
            OtherMemberVersion = otherMemberVersion; OtherPrisonerVersion = otherPrisonerVersion;
        }

        public bool SamePlayer(RosterStamp other) => other != null && Context == other.Context &&
            Members == other.Members && Prisoners == other.Prisoners &&
            MemberVersion == other.MemberVersion && PrisonerVersion == other.PrisonerVersion &&
            HeroCount == other.HeroCount && GameLimit == other.GameLimit && IsTemporary == other.IsTemporary;
        public bool SameContext(RosterStamp other) => other != null && Context == other.Context &&
            Members == other.Members && Prisoners == other.Prisoners && OtherMembers == other.OtherMembers &&
            OtherPrisoners == other.OtherPrisoners && IsTemporary == other.IsTemporary;
        public bool Equals(RosterStamp other) => SamePlayer(other) &&
            OtherMembers == other.OtherMembers && OtherPrisoners == other.OtherPrisoners &&
            OtherMemberVersion == other.OtherMemberVersion && OtherPrisonerVersion == other.OtherPrisonerVersion;
        public override bool Equals(object obj) => Equals(obj as RosterStamp);
        public override int GetHashCode() => Context.GetHashCode() ^ Members.GetHashCode() ^ Prisoners.GetHashCode() ^
            MemberVersion ^ PrisonerVersion ^ HeroCount ^ GameLimit ^ IsTemporary.GetHashCode() ^
            OtherMembers.GetHashCode() ^ OtherPrisoners.GetHashCode() ^ OtherMemberVersion ^ OtherPrisonerVersion;
    }

    public sealed class PlannerSnapshot
    {
        public RosterSnapshot Members { get; }
        public RosterSnapshot Prisoners { get; }
        public RosterSnapshot OtherMembers { get; }
        public RosterSnapshot OtherPrisoners { get; }
        private static readonly RosterSnapshot Empty = new RosterSnapshot(new RosterEntry[0]);
        public PlannerSnapshot(RosterSnapshot members, RosterSnapshot prisoners,
            RosterSnapshot otherMembers = null, RosterSnapshot otherPrisoners = null)
        {
            Members = members ?? throw new ArgumentNullException(nameof(members));
            Prisoners = prisoners ?? throw new ArgumentNullException(nameof(prisoners));
            OtherMembers = otherMembers ?? Empty; OtherPrisoners = otherPrisoners ?? Empty;
        }
    }

    public interface IPlannerDataSource
    {
        bool TryProbe(out RosterStamp stamp);
        bool TryRead(RosterStamp expected, out PlannerSnapshot snapshot);
        bool TryReadGraph(out UpgradeTreeAnalyzer graph);
    }

    public enum PlannerCatalogStatus { Pending, Ready, Unavailable }

    // Production sources advance a bounded catalog job; simple independent sources can return a ready graph.
    public interface IPlannerStagedCatalogSource
    {
        PlannerCatalogStatus AdvanceCatalog(out UpgradeTreeAnalyzer graph);
        void ResetCatalog();
    }

    public enum PlannerRefreshStatus { Waiting, Ready, Unavailable, Disposed }

    // Single-threaded: events invalidate snapshots; Tick advances finite catalog and visible refresh work.
    public sealed class PlannerRefreshCoordinator : IDisposable
    {
        private readonly IPlannerDataSource source;
        private readonly Action<Exception> onError;
        private UpgradeTreeAnalyzer graph;
        private PreparedComposition prepared;
        private CompositionPreset preparedPreset;
        private RosterStamp lastStamp;
        private long generation;
        private double remaining;
        private double displayWait;
        private int failures;
        private bool dirty = true;
        private bool warmingCatalog;
        private bool foreground = true;
        public CompositionPreset Preset { get; private set; }
        public CompositionResult Result { get; private set; }
        public TroopCompositionPlanner.Core.Presentation.TransferRosterResult TransferResult { get; private set; }
        // Display-only references, never inputs for quotas, allocation, editing or persistence.
        public CompositionResult DisplayResult { get; private set; }
        public TroopCompositionPlanner.Core.Presentation.TransferRosterResult DisplayTransferResult { get; private set; }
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
            Preset = preset;
            NotifyChanged();
        }

        public void NotifyChanged()
        {
            if (Status == PlannerRefreshStatus.Disposed) return;
            generation++; dirty = true; Result = null; TransferResult = null;
            DisplayResult = null; DisplayTransferResult = null;
            displayWait = 0;
            Status = PlannerRefreshStatus.Waiting;
            // Notifications do not reset the deadline: bursts cannot defeat throttling/backoff.
        }

        // Automatic shares are derived when visible; real events never persist or clamp headcounts.
        public void NotifyMainRosterChanged()
        {
            if (Status == PlannerRefreshStatus.Disposed) return;
            if (Status != PlannerRefreshStatus.Waiting) displayWait = 0;
            generation++; dirty = true; Result = null; TransferResult = null;
            Status = PlannerRefreshStatus.Waiting;
            // Keep labels through the existing throttle window; current statistics remain invalid.
        }

        public void InvalidateCatalog()
        {
            ThrowIfDisposed();
            graph = null; prepared = null; lastStamp = null;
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
            if (Status == PlannerRefreshStatus.Waiting && DisplayResult != null)
            {
                displayWait += elapsedSeconds;
                if (displayWait > PollSeconds * 2) { DisplayResult = null; DisplayTransferResult = null; }
            }
            // Only finite catalog warmup is allowed while hidden; never read a roster in the background.
            if (!foreground && !warmingCatalog) return;
            remaining -= elapsedSeconds;
            if (remaining > 0) return;
            long observedGeneration = generation;
            try
            {
                if (graph == null)
                {
                    var staged = source as IPlannerStagedCatalogSource;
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
                if (!stamp.SameContext(lastStamp)) { DisplayResult = null; DisplayTransferResult = null; }
                if (!dirty && stamp.Equals(lastStamp)) return;
                var previousResult = !dirty && stamp.SamePlayer(lastStamp) ? Result : null;
                Result = null; Status = PlannerRefreshStatus.Waiting;
                PlannerSnapshot snapshot;
                if (!source.TryRead(stamp, out snapshot) || snapshot == null) { Fail(); return; }
                if (observedGeneration != generation) return;
                if (snapshot.Members.Entries.Where(e => e.IsHero).Sum(e => e.Count) != stamp.HeroCount)
                    throw new InvalidOperationException("Roster hero count changed while reading.");
                var effective = Preset;
                if (prepared == null || !ReferenceEquals(preparedPreset, effective))
                {
                    prepared = prepared == null ? new PreparedComposition(effective, graph) : prepared.WithPreset(effective);
                    preparedPreset = effective;
                }
                var result = previousResult ?? prepared.Calculate(stamp.GameLimit, snapshot.Members, snapshot.Prisoners);
                var transfer = prepared.ClassifyTransfers(snapshot.OtherMembers, snapshot.OtherPrisoners, DisplayTransferResult);
                if (observedGeneration != generation) return; // Preserve notifications received during a read.
                lastStamp = stamp; Result = result; TransferResult = transfer; dirty = false; failures = 0;
                DisplayResult = result; DisplayTransferResult = transfer;
                displayWait = 0;
                Status = PlannerRefreshStatus.Ready;
            }
            catch (Exception exception)
            {
                ReportFailure(exception);
            }
        }

        private void ReportFailure(Exception exception)
        {
            Fail();
            try { onError(exception); } catch (Exception) { }
        }

        private void Fail()
        {
            if (Status == PlannerRefreshStatus.Disposed) return;
            Result = null; TransferResult = null; dirty = true; Status = PlannerRefreshStatus.Unavailable;
            DisplayResult = null; DisplayTransferResult = null;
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
            generation++; Result = null; TransferResult = null; graph = null; prepared = null; preparedPreset = null;
            DisplayResult = null; DisplayTransferResult = null;
            lastStamp = null; Preset = null; Status = PlannerRefreshStatus.Disposed;
            warmingCatalog = false;
            try { (source as IPlannerStagedCatalogSource)?.ResetCatalog(); }
            catch (Exception exception) { try { onError(exception); } catch (Exception) { } }
        }
    }
}
