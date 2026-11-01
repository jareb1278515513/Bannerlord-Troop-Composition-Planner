using System;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.ViewModelCollection.Party;
using TroopCompositionPlanner.Core.Classification;
using TroopCompositionPlanner.Core.Models;
using TroopCompositionPlanner.Core.Refresh;
using TroopCompositionPlanner.Core.Persistence;

namespace TroopCompositionPlanner.Game.GameIntegration
{
    public sealed class CampaignPlannerSession : IDisposable, IPlannerDataSource, IPlannerStagedCatalogSource
    {
        private readonly PartySnapshotReader reader;
        private PartyVM screen;
        private bool disposed;
        public PlannerRefreshCoordinator Refresh { get; }
        public PresetRepository Presets { get; }
        public bool IsValidScreenContext { get; private set; }
        internal bool HasCurrentScreenContext => !disposed && IsValidScreenContext && reader.MatchesDisplayContext(screen);
        internal bool CanDisplayCachedRows => Refresh.DisplayResult != null && HasCurrentScreenContext;

        public CampaignPlannerSession(IPlannerLog log)
        {
            if (log == null) throw new ArgumentNullException(nameof(log));
            reader = new PartySnapshotReader(log);
            Presets = new PresetRepository();
            Refresh = new PlannerRefreshCoordinator(this, Presets.Configuration.ActivePreset,
                exception => log.Error("RefreshFailed", exception));
            Refresh.SetForeground(false);
        }

        public void Tick(float elapsedSeconds)
        { if (!disposed) Refresh.Tick(elapsedSeconds); }

        public PresetEditSession BeginPresetEdit() => Presets.BeginEdit();

        public bool TryCommitPresetEdit(PresetEditSession edit, out string issue)
        {
            issue = "EditSessionClosed";
            if (disposed || edit == null) return false;
            if (!HasCurrentScreenContext) { issue = "ScreenContextChanged"; return false; }
            // Derived automatic training counts are never config and need no live roster validation.
            if (!Presets.TryCommit(edit, out issue)) return false;
            ApplyActivePreset(); return true;
        }

        public void LoadConfiguration(string payload)
        { if (disposed) return; Presets.Load(payload); ApplyActivePreset(); }

        public void ConfigurationLoadFailed()
        { if (disposed) return; Presets.MarkLoadFailed(); ApplyActivePreset(); }

        public bool TryPrepareSave(out string payload)
        { return Presets.TryGetSavePayload(out payload); }

        private void ApplyActivePreset()
        { Refresh.SetPreset(Presets.Configuration.ActivePreset); }

        // Only the active PartyVM attaches. An older finalizer cannot clear a newer screen.
        public void AttachPartyScreen(PartyVM viewModel)
        {
            if (disposed) return;
            if (viewModel == null) throw new ArgumentNullException(nameof(viewModel));
            if (ReferenceEquals(screen, viewModel)) return;
            screen = viewModel; IsValidScreenContext = false;
            Refresh.SetForeground(true); Refresh.NotifyChanged();
        }

        public void DetachPartyScreen(PartyVM viewModel)
        {
            if (disposed || !ReferenceEquals(screen, viewModel)) return;
            screen = null; IsValidScreenContext = false;
            Refresh.SetForeground(false); Refresh.NotifyChanged();
        }

        // Constant-time scope check; no row, roster or catalog enumeration and no private fields.
        internal bool OwnsMemberRow(PartyCharacterVM row)
        {
            if (disposed || !IsValidScreenContext || screen == null || row == null || row.IsPrisoner || row.IsHero) return false;
            var main = MobileParty.MainParty;
            var logic = screen.PartyScreenLogic;
            if (main == null || logic == null) return false;
            bool left = ReferenceEquals(logic.LeftOwnerParty, main.Party), right = ReferenceEquals(logic.RightOwnerParty, main.Party);
            if (left == right) return false;
            var side = left ? PartyScreenLogic.PartyRosterSide.Left : PartyScreenLogic.PartyRosterSide.Right;
            var rosters = logic.MemberRosters;
            return row.Side == side && rosters != null && rosters.Length > (int)side &&
                rosters[(int)side] != null && ReferenceEquals(row.Troops, rosters[(int)side]);
        }

        internal bool OwnsPrisonerRow(PartyCharacterVM row)
        {
            if (disposed || !IsValidScreenContext || screen == null || row == null || !row.IsPrisoner || row.IsHero) return false;
            var main = MobileParty.MainParty;
            var logic = screen.PartyScreenLogic;
            if (main == null || logic == null) return false;
            bool left = ReferenceEquals(logic.LeftOwnerParty, main.Party), right = ReferenceEquals(logic.RightOwnerParty, main.Party);
            if (left == right) return false;
            var side = left ? PartyScreenLogic.PartyRosterSide.Left : PartyScreenLogic.PartyRosterSide.Right;
            var rosters = logic.PrisonerRosters;
            return row.Side == side && rosters != null && rosters.Length > (int)side &&
                rosters[(int)side] != null && ReferenceEquals(row.Troops, rosters[(int)side]);
        }

        // Still require the active screen's list membership in the host, plus exact side/roster here.
        internal bool IsTransferRow(PartyCharacterVM row)
        {
            if (disposed || !IsValidScreenContext || screen == null || row == null || row.IsHero) return false;
            var main = MobileParty.MainParty;
            var logic = screen.PartyScreenLogic;
            if (main == null || logic == null) return false;
            bool left = ReferenceEquals(logic.LeftOwnerParty, main.Party), right = ReferenceEquals(logic.RightOwnerParty, main.Party);
            if (left == right) return false;
            var side = left ? PartyScreenLogic.PartyRosterSide.Right : PartyScreenLogic.PartyRosterSide.Left;
            var rosters = row.IsPrisoner ? logic.PrisonerRosters : logic.MemberRosters;
            return row.Side == side && rosters != null && rosters.Length > (int)side && rosters[(int)side] != null &&
                ReferenceEquals(row.Troops, rosters[(int)side]);
        }

        bool IPlannerDataSource.TryProbe(out RosterStamp stamp)
        {
            stamp = null;
            bool success = !disposed && reader.TryProbe(screen, out stamp);
            IsValidScreenContext = success && screen != null;
            return success;
        }

        bool IPlannerDataSource.TryRead(RosterStamp expected, out PlannerSnapshot snapshot)
        {
            snapshot = null;
            return !disposed && reader.TryRead(screen, expected, out snapshot);
        }

        bool IPlannerDataSource.TryReadGraph(out UpgradeTreeAnalyzer graph)
        {
            graph = null;
            return !disposed && reader.TryGetReadyUpgradeGraph(out graph);
        }

        PlannerCatalogStatus IPlannerStagedCatalogSource.AdvanceCatalog(out UpgradeTreeAnalyzer graph)
        {
            graph = null;
            return disposed ? PlannerCatalogStatus.Unavailable : reader.AdvanceUpgradeCatalog(out graph);
        }

        void IPlannerStagedCatalogSource.ResetCatalog() => reader.ResetCatalog();

        public void Dispose()
        {
            if (disposed) return;
            disposed = true; screen = null; IsValidScreenContext = false;
            try { reader.ClearContext(); }
            finally { try { Refresh.Dispose(); } finally { Presets.Dispose(); } }
        }
    }
}
