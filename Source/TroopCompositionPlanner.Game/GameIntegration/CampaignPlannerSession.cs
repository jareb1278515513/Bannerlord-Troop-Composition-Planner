using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.ViewModelCollection.Party;
using TroopCompositionPlanner.Core.Classification;
using TroopCompositionPlanner.Core.Models;
using TroopCompositionPlanner.Core.Refresh;
using TroopCompositionPlanner.Core.Persistence;
using TroopCompositionPlanner.Core.Presentation;

namespace TroopCompositionPlanner.Game.GameIntegration
{
    public sealed class CampaignPlannerSession : IDisposable, IPlannerDataSource, IPlannerStagedCatalogSource
    {
        private readonly PartySnapshotReader reader;
        private readonly IPlannerLog log;
        private CompositionPreset observedRuntimePreset;
        private PartyVM screen;
        private bool disposed;
        public PlannerRefreshCoordinator Refresh { get; }
        public PresetRepository Presets { get; }
        public bool IsValidScreenContext { get; private set; }

        public CampaignPlannerSession(IPlannerLog log)
        {
            if (log == null) throw new ArgumentNullException(nameof(log));
            this.log = log;
            reader = new PartySnapshotReader(log);
            Presets = new PresetRepository();
            observedRuntimePreset = Presets.Configuration.ActivePreset;
            Refresh = new PlannerRefreshCoordinator(this, observedRuntimePreset,
                exception => log.Error("RefreshFailed", exception));
            Refresh.SetForeground(false);
        }

        public void Tick(float elapsedSeconds)
        {
            if (disposed) return;
            Refresh.Tick(elapsedSeconds); CaptureConfirmedAllocations();
        }

        private void CaptureConfirmedAllocations()
        {
            if (disposed || ReferenceEquals(observedRuntimePreset, Refresh.Preset)) return;
            string issue;
            if (!Presets.IsReadOnly && !Presets.TryCaptureConfirmedPreset(Refresh.Preset, out issue))
            {
                Presets.MarkCaptureFailed();
                log.Error("ConfigurationCaptureFailed", new InvalidOperationException(issue));
            }
            observedRuntimePreset = Refresh.Preset;
        }

        public PresetEditSession BeginPresetEdit()
        { CaptureConfirmedAllocations(); return Presets.BeginEdit(); }

        public bool TryReadTrainingSource(string id, out UpgradeTreeAnalyzer graph, out int count)
        {
            graph = null; count = 0; IReadOnlyDictionary<string, int> counts;
            return !disposed && IsValidScreenContext && id != null && reader.TryGetReadyUpgradeGraph(out graph) &&
                reader.TryReadAssignmentCounts(new[] { id }, out counts) && counts.TryGetValue(id, out count);
        }

        internal bool TryGetTrainingGraph(out UpgradeTreeAnalyzer graph)
        { graph = null; return !disposed && reader.TryGetReadyUpgradeGraph(out graph); }

        public AllocationValidationOperation BeginPresetCommit(PresetEditSession edit, out string issue)
        {
            CaptureConfirmedAllocations(); issue = null;
            if (disposed || edit == null || edit.IsClosed || Presets.IsReadOnly) { issue = "EditSessionClosed"; return null; }
            UpgradeTreeAnalyzer graph;
            if (!IsValidScreenContext || !reader.TryGetReadyUpgradeGraph(out graph)) { issue = "AllocationCountsUnavailable"; return null; }
            var configuration = new PlannerConfiguration(edit.Presets, edit.ActivePresetId);
            issue = ConfigurationValidator.Validate(configuration);
            if (issue != null) return null;
            var ids = configuration.Presets.SelectMany(p => p.TrainingAllocations).Where(a => a.Count > 0).Select(a => a.SourceTroopId).Distinct(StringComparer.Ordinal).ToArray();
            IReadOnlyDictionary<string, int> counts = new Dictionary<string, int>();
            if (ids.Length > 0 && !reader.TryReadAssignmentCounts(ids, out counts)) { issue = "AllocationCountsUnavailable"; return null; }
            return new AllocationValidationOperation(configuration, graph, counts);
        }

        public bool TryCommitPresetEdit(PresetEditSession edit, AllocationValidationOperation validation, out string issue)
        {
            CaptureConfirmedAllocations();
            issue = "AllocationValidationChanged";
            UpgradeTreeAnalyzer graph;
            if (disposed || edit == null || validation == null || validation.IsDisposed || !validation.IsCompleted || validation.IssueCode != null ||
                !IsValidScreenContext || !reader.TryGetReadyUpgradeGraph(out graph) ||
                !validation.MatchesDraft(new PlannerConfiguration(edit.Presets, edit.ActivePresetId), graph)) return false;
            IReadOnlyDictionary<string, int> counts;
            var ids = validation.Counts.Keys.ToArray();
            if (ids.Length > 0 && (!reader.TryReadAssignmentCounts(ids, out counts) ||
                !validation.CountsMatch(counts)))
            { issue = "AllocationCountsChanged"; return false; }
            if (!Presets.TryCommit(edit, out issue)) return false;
            ApplyActivePreset(); return true;
        }

        public void LoadConfiguration(string payload)
        { if (disposed) return; Presets.Load(payload); ApplyActivePreset(); }

        public void ConfigurationLoadFailed()
        { if (disposed) return; Presets.MarkLoadFailed(); ApplyActivePreset(); }

        public bool TryPrepareSave(out string payload)
        { CaptureConfirmedAllocations(); return Presets.TryGetSavePayload(out payload); }

        private void ApplyActivePreset()
        { observedRuntimePreset = Presets.Configuration.ActivePreset; Refresh.SetPreset(observedRuntimePreset); }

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
            Refresh.SetForeground(false); Refresh.NotifyMainRosterChanged();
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

        bool IPlannerDataSource.TryReadAllocationCounts(IReadOnlyCollection<string> sourceIds, out IReadOnlyDictionary<string, int> counts)
        {
            counts = null;
            return !disposed && reader.TryReadAssignmentCounts(sourceIds, out counts);
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true; screen = null; IsValidScreenContext = false;
            try { reader.ClearContext(); }
            finally { try { Refresh.Dispose(); } finally { Presets.Dispose(); observedRuntimePreset = null; } }
        }
    }
}
