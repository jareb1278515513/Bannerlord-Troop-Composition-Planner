using System;
using System.Collections.Generic;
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
        private TroopRoster probedOtherMembers, probedOtherPrisoners;
        private long otherMembersIdentity, otherPrisonersIdentity;
        private long contextIdentity, membersIdentity, prisonersIdentity;
        private IEnumerator<CharacterObject> catalogEntries;
        private List<TroopDefinition> catalogDefinitions;
        private UpgradeTreeBuildOperation catalogBuild;
        private UpgradeTreeAnalyzer completedGraph;
        private int catalogSize;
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

        // Validate cached display scope without copying, probing versions or allocating stamps.
        internal bool MatchesDisplayContext(PartyVM viewModel)
        {
            var main = MobileParty.MainParty;
            var logic = viewModel?.PartyScreenLogic;
            if (main == null || logic == null || !ReferenceEquals(probedContext, logic)) return false;
            bool left = ReferenceEquals(logic.LeftOwnerParty, main.Party), right = ReferenceEquals(logic.RightOwnerParty, main.Party);
            if (left == right) return false;
            int side = (int)(left ? PartyScreenLogic.PartyRosterSide.Left : PartyScreenLogic.PartyRosterSide.Right);
            int opposite = (int)(left ? PartyScreenLogic.PartyRosterSide.Right : PartyScreenLogic.PartyRosterSide.Left);
            var members = logic.MemberRosters; var prisoners = logic.PrisonerRosters;
            if (members == null || prisoners == null || members.Length <= side || prisoners.Length <= side) return false;
            return ReferenceEquals(members[side], probedMembers) && ReferenceEquals(prisoners[side], probedPrisoners) &&
                ReferenceEquals(members.Length > opposite ? members[opposite] : null, probedOtherMembers) &&
                ReferenceEquals(prisoners.Length > opposite ? prisoners[opposite] : null, probedOtherPrisoners);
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
                TroopRoster otherMembers = null, otherPrisoners = null;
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
                    int opposite = (int)(left ? PartyScreenLogic.PartyRosterSide.Right : PartyScreenLogic.PartyRosterSide.Left);
                    // An absent opposite roster hides only that category; player's data remains valid.
                    if (logic.MemberRosters.Length > opposite) otherMembers = logic.MemberRosters[opposite];
                    if (logic.PrisonerRosters.Length > opposite) otherPrisoners = logic.PrisonerRosters[opposite];
                }
                if (members == null || prisoners == null) return false;
                if (!ReferenceEquals(probedContext, context)) { probedContext = context; contextIdentity++; }
                if (!ReferenceEquals(probedMembers, members)) { probedMembers = members; membersIdentity++; }
                if (!ReferenceEquals(probedPrisoners, prisoners)) { probedPrisoners = prisoners; prisonersIdentity++; }
                if (!ReferenceEquals(probedOtherMembers, otherMembers)) { probedOtherMembers = otherMembers; otherMembersIdentity++; }
                if (!ReferenceEquals(probedOtherPrisoners, otherPrisoners)) { probedOtherPrisoners = otherPrisoners; otherPrisonersIdentity++; }
                stamp = new RosterStamp(contextIdentity, membersIdentity, prisonersIdentity, members.VersionNo, prisoners.VersionNo,
                    members.TotalHeroes, main.Party.PartySizeLimit, viewModel != null,
                    otherMembersIdentity, otherPrisonersIdentity, otherMembers?.VersionNo ?? 0, otherPrisoners?.VersionNo ?? 0);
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
                var copy = new PlannerSnapshot(CopyRoster(probedMembers), CopyRoster(probedPrisoners),
                    probedOtherMembers == null ? null : CopyRoster(probedOtherMembers),
                    probedOtherPrisoners == null ? null : CopyRoster(probedOtherPrisoners));
                if (!TryProbe(viewModel, out after) || !expected.Equals(after)) return false;
                snapshot = copy;
                return true;
            }
            catch (Exception exception) { log.Error("ReadRosterFailed", exception); return false; }
        }

        public void ClearContext()
        {
            probedContext = null; probedMembers = null; probedPrisoners = null;
            probedOtherMembers = probedOtherPrisoners = null; otherMembersIdentity++; otherPrisonersIdentity++;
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
