using System;
using System.Collections.Generic;
using TaleWorlds.CampaignSystem.ViewModelCollection.Party;
using TroopCompositionPlanner.Core.Classification;
using TroopCompositionPlanner.Core.Models;
using TroopCompositionPlanner.Core.Refresh;

namespace TroopCompositionPlanner.Game.GameIntegration
{
    public sealed class CampaignPlannerSession : IDisposable, IPlannerDataSource, IPlannerStagedCatalogSource
    {
        private readonly PartySnapshotReader reader;
        private PartyVM screen;
        private bool disposed;
        public PlannerRefreshCoordinator Refresh { get; }
        public bool IsValidScreenContext { get; private set; }

        public CampaignPlannerSession(IPlannerLog log)
        {
            if (log == null) throw new ArgumentNullException(nameof(log));
            reader = new PartySnapshotReader(log);
            // Until stage 5 supplies a repository, use an empty in-memory plan only.
            Refresh = new PlannerRefreshCoordinator(this,
                new CompositionPreset("default", "{=tcp_default_preset}默认方案", new TroopTarget[0]),
                exception => log.Error("RefreshFailed", exception));
            Refresh.SetForeground(false);
        }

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
            finally { Refresh.Dispose(); }
        }
    }
}
