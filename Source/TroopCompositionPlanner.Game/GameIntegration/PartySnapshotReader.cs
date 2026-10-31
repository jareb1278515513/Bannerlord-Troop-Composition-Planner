using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.CampaignSystem.ViewModelCollection.Party;
using TroopCompositionPlanner.Core.Classification;
using TroopCompositionPlanner.Core.Models;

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
    // This assembly has no SubModule entry and is not deployed by build scripts.
    public sealed class PartySnapshotReader
    {
        private readonly IPlannerLog log;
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

        public bool TryReadUpgradeGraph(out UpgradeTreeAnalyzer graph)
        {
            graph = null;
            try
            {
                var loaded = CharacterObject.All;
                if (loaded == null || loaded.Count == 0)
                {
                    log.Warning("TroopCatalogUnavailable", "Troop definitions have not loaded.");
                    return false;
                }
                var definitions = new List<TroopDefinition>();
                foreach (var character in loaded)
                {
                    if (character == null || character.IsHero) continue;
                    var upgrades = character.UpgradeTargets;
                    definitions.Add(new TroopDefinition(character.StringId,
                        upgrades == null ? null : upgrades.Select(t => t == null ? null : t.StringId)));
                }
                if (definitions.Count == 0) return false;
                graph = new UpgradeTreeAnalyzer(definitions);
                foreach (var diagnostic in graph.Diagnostics)
                    log.Warning(diagnostic.Code, diagnostic.TroopId + " -> " + diagnostic.ReferencedId);
                return true;
            }
            catch (Exception exception) { log.Error("ReadTroopCatalogFailed", exception); return false; }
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
