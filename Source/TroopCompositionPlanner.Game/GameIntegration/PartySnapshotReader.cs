using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.CampaignSystem.ViewModelCollection.Party;
using TroopCompositionPlanner.Core.Classification;
using TroopCompositionPlanner.Core.Models;
using TroopCompositionPlanner.Core.Refresh;

namespace TroopCompositionPlanner.Game.GameIntegration
{
    public interface IPlannerLog
    {
        void Warning(string code, string detail);
        void Error(string code, Exception exception);
    }

    public sealed class PartyDataSnapshot
    {
        public RosterSnapshot Members { get; }
        public RosterSnapshot Prisoners { get; }
        public int GameLimit { get; }
        public int MemberVersion { get; }
        public int PrisonerVersion { get; }
        public bool IsTemporaryScreenRoster { get; }
        internal PartyDataSnapshot(TroopRoster members, TroopRoster prisoners, int gameLimit, bool temporary)
        {
            Members = PartySnapshotReader.CopyRoster(members);
            Prisoners = PartySnapshotReader.CopyRoster(prisoners);
            GameLimit = gameLimit;
            MemberVersion = members.VersionNo;
            PrisonerVersion = prisoners.VersionNo;
            IsTemporaryScreenRoster = temporary;
        }
    }

    // Call on the game thread after campaign data is ready. No background tasks or roster writes.
    // Build scripts never deploy this assembly.
    public sealed class PartySnapshotReader
    {
        private readonly IPlannerLog log;
        private object probedContext;
        private TroopRoster probedMembers, probedPrisoners;
        private long contextIdentity, membersIdentity, prisonersIdentity;
        private IEnumerator<CharacterObject> catalogEntries;
        private List<TroopDefinition> catalogDefinitions;
        private UpgradeTreeBuildOperation catalogBuild;
        private UpgradeTreeAnalyzer completedGraph;
        private int catalogSize;
        private TroopRoster assignmentRoster;
        private int assignmentVersion;
        private string[] assignmentIds;
        private IReadOnlyDictionary<string, int> assignmentCounts;
        // Initial defaults, not a measured guarantee of game frame time.
        private const int CatalogOperationsPerTick = 2048;
        private const double CatalogMillisecondsPerTick = 1;
        public PartySnapshotReader(IPlannerLog log)
        {
            this.log = log ?? throw new ArgumentNullException(nameof(log));
        }

        public bool TryReadMainParty(out PartyDataSnapshot snapshot)
        {
            snapshot = null;
            try
            {
                var main = MobileParty.MainParty;
                if (main == null) { log.Warning("MainPartyUnavailable", "Campaign data is not ready."); return false; }
                snapshot = new PartyDataSnapshot(main.MemberRoster, main.PrisonRoster, main.Party.PartySizeLimit, false);
                return true;
            }
            catch (Exception exception) { log.Error("ReadMainPartyFailed", exception); return false; }
        }

        public bool TryReadPartyScreen(PartyVM viewModel, out PartyDataSnapshot snapshot)
        {
            snapshot = null;
            try
            {
                var main = MobileParty.MainParty;
                var logic = viewModel == null ? null : viewModel.PartyScreenLogic;
                if (main == null || logic == null) return false;
                bool left = ReferenceEquals(logic.LeftOwnerParty, main.Party);
                bool right = ReferenceEquals(logic.RightOwnerParty, main.Party);
                if (left == right)
                {
                    log.Warning("PlayerRosterSideUnknown", "Player party must match exactly one owner.");
                    return false;
                }
                var side = left ? PartyScreenLogic.PartyRosterSide.Left : PartyScreenLogic.PartyRosterSide.Right;
                int index = (int)side;
                if (logic.MemberRosters == null || logic.PrisonerRosters == null ||
                    logic.MemberRosters.Length <= index || logic.PrisonerRosters.Length <= index ||
                    logic.MemberRosters[index] == null || logic.PrisonerRosters[index] == null)
                {
                    log.Warning("ScreenRosterUnavailable", "Temporary party rosters are not ready.");
                    return false;
                }
                snapshot = new PartyDataSnapshot(logic.MemberRosters[index], logic.PrisonerRosters[index],
                    main.Party.PartySizeLimit, true);
                return true;
            }
            catch (Exception exception) { log.Error("ReadPartyScreenFailed", exception); return false; }
        }

        public bool TryGetReadyUpgradeGraph(out UpgradeTreeAnalyzer graph)
        {
            graph = completedGraph;
            return graph != null;
        }

        public PlannerCatalogStatus AdvanceUpgradeCatalog(out UpgradeTreeAnalyzer graph)
        {
            graph = completedGraph;
            if (graph != null) return PlannerCatalogStatus.Ready;
            try
            {
                var budget = new PlannerWorkBudget(CatalogOperationsPerTick, CatalogMillisecondsPerTick);
                var loaded = CharacterObject.All;
                if (loaded == null || loaded.Count == 0)
                {
                    log.Warning("TroopCatalogUnavailable", "Troop definitions have not loaded.");
                    ResetCatalog(); return PlannerCatalogStatus.Unavailable;
                }
                if (catalogEntries == null && catalogBuild == null)
                {
                    catalogSize = loaded.Count;
                    catalogEntries = loaded.GetEnumerator();
                    catalogDefinitions = new List<TroopDefinition>();
                }
                if (catalogSize != loaded.Count) { ResetCatalog(); return PlannerCatalogStatus.Unavailable; }
                while (catalogEntries != null && budget.TrySpend())
                {
                    if (!catalogEntries.MoveNext())
                    {
                        catalogEntries.Dispose(); catalogEntries = null;
                        if (catalogDefinitions.Count == 0) { ResetCatalog(); return PlannerCatalogStatus.Unavailable; }
                        catalogBuild = new UpgradeTreeBuildOperation(catalogDefinitions);
                        catalogDefinitions = null;
                        break;
                    }
                    var character = catalogEntries.Current;
                    if (character == null || character.IsHero) continue;
                    var upgrades = character.UpgradeTargets;
                    catalogDefinitions.Add(new TroopDefinition(character.StringId,
                        upgrades == null ? null : upgrades.Select(t => t == null ? null : t.StringId)));
                }
                if (catalogBuild == null) return PlannerCatalogStatus.Pending;
                catalogBuild.Advance(budget);
                if (!catalogBuild.IsCompleted) return PlannerCatalogStatus.Pending;
                graph = completedGraph = catalogBuild.Result;
                catalogBuild.Dispose(); catalogBuild = null;
                foreach (var diagnostic in graph.Diagnostics.Take(20))
                    log.Warning(diagnostic.Code, diagnostic.TroopId + " -> " + diagnostic.ReferencedId);
                if (graph.Diagnostics.Count > 20)
                    log.Warning("CatalogDiagnosticsTruncated", "Total=" + graph.Diagnostics.Count + "; first 20 considered for logging. Full diagnostics retained in result.");
                return PlannerCatalogStatus.Ready;
            }
            catch (Exception exception)
            {
                ResetCatalog(); log.Error("ReadTroopCatalogFailed", exception);
                return PlannerCatalogStatus.Unavailable;
            }
        }

        public void ResetCatalog()
        {
            try { catalogEntries?.Dispose(); }
            finally
            {
                catalogEntries = null; catalogDefinitions = null; completedGraph = null;
                try { catalogBuild?.Dispose(); }
                finally { catalogBuild = null; }
            }
        }

        public bool TryReadAssignmentCounts(IReadOnlyCollection<string> sourceIds, out IReadOnlyDictionary<string, int> counts)
        {
            counts = null;
            try
            {
                var main = MobileParty.MainParty;
                var roster = main?.MemberRoster;
                if (roster == null) return false;
                int version = roster.VersionNo;
                if (ReferenceEquals(roster, assignmentRoster) && version == assignmentVersion &&
                    assignmentIds != null && assignmentIds.SequenceEqual(sourceIds, StringComparer.Ordinal))
                { counts = assignmentCounts; return true; }
                var known = sourceIds.ToDictionary(id => id, id => 0, StringComparer.Ordinal);
                // Read structs without GetTroopRoster's list copy or immutable entry allocations.
                // Retain counts only for configured source IDs; never touch prisoners or upgrade data.
                for (int i = 0; i < roster.Count; i++)
                {
                    var entry = roster.GetElementCopyAtIndex(i);
                    if (entry.Character == null) return false;
                    string id = entry.Character.StringId;
                    if (!entry.Character.IsHero && known.ContainsKey(id)) known[id] = checked(known[id] + entry.Number);
                }
                if (!ReferenceEquals(main, MobileParty.MainParty) || !ReferenceEquals(roster, main.MemberRoster) ||
                    version != roster.VersionNo) return false;
                assignmentRoster = roster; assignmentVersion = version; assignmentIds = sourceIds.ToArray();
                counts = assignmentCounts = new ReadOnlyDictionary<string, int>(known);
                return true;
            }
            catch (Exception exception) { log.Error("ReadAssignmentCountsFailed", exception); return false; }
        }

        // Probe only references/counters; no enumeration or immutable roster copy here.
        public bool TryProbe(PartyVM viewModel, out RosterStamp stamp)
        {
            stamp = null;
            try
            {
                var main = MobileParty.MainParty;
                if (main == null) return false;
                TroopRoster members = main.MemberRoster, prisoners = main.PrisonRoster;
                object context = main.Party;
                if (viewModel != null)
                {
                    var logic = viewModel.PartyScreenLogic;
                    if (logic == null) return false;
                    bool left = ReferenceEquals(logic.LeftOwnerParty, main.Party);
                    bool right = ReferenceEquals(logic.RightOwnerParty, main.Party);
                    if (left == right) return false;
                    int side = (int)(left ? PartyScreenLogic.PartyRosterSide.Left : PartyScreenLogic.PartyRosterSide.Right);
                    if (logic.MemberRosters == null || logic.PrisonerRosters == null ||
                        logic.MemberRosters.Length <= side || logic.PrisonerRosters.Length <= side) return false;
                    members = logic.MemberRosters[side]; prisoners = logic.PrisonerRosters[side]; context = logic;
                }
                if (members == null || prisoners == null) return false;
                if (!ReferenceEquals(probedContext, context)) { probedContext = context; contextIdentity++; }
                if (!ReferenceEquals(probedMembers, members)) { probedMembers = members; membersIdentity++; }
                if (!ReferenceEquals(probedPrisoners, prisoners)) { probedPrisoners = prisoners; prisonersIdentity++; }
                stamp = new RosterStamp(contextIdentity, membersIdentity, prisonersIdentity, members.VersionNo, prisoners.VersionNo,
                    members.TotalHeroes, main.Party.PartySizeLimit, viewModel != null);
                return true;
            }
            catch (Exception exception) { log.Error("ProbeRosterFailed", exception); return false; }
        }

        public bool TryRead(PartyVM viewModel, RosterStamp expected, out PlannerSnapshot snapshot)
        {
            snapshot = null;
            try
            {
                RosterStamp before, after;
                if (expected == null || !TryProbe(viewModel, out before) || !expected.Equals(before)) return false;
                var copy = new PlannerSnapshot(CopyRoster(probedMembers), CopyRoster(probedPrisoners));
                if (!TryProbe(viewModel, out after) || !expected.Equals(after)) return false;
                snapshot = copy;
                return true;
            }
            catch (Exception exception) { log.Error("ReadRosterFailed", exception); return false; }
        }

        public void ClearContext()
        {
            probedContext = null; probedMembers = null; probedPrisoners = null;
            assignmentRoster = null; assignmentIds = null; assignmentCounts = null;
            contextIdentity++; membersIdentity++; prisonersIdentity++;
            ResetCatalog();
        }

        internal static RosterSnapshot CopyRoster(TroopRoster roster)
        {
            if (roster == null) throw new ArgumentNullException(nameof(roster));
            var copy = new List<RosterEntry>();
            foreach (var entry in roster.GetTroopRoster())
            {
                if (entry.Character == null) throw new InvalidOperationException("Roster element has no character.");
                copy.Add(new RosterEntry(entry.Character.StringId, entry.Number, entry.WoundedNumber, entry.Character.IsHero));
            }
            return new RosterSnapshot(copy);
        }
    }
}
