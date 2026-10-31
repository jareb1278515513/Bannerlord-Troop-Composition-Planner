using System;
using TaleWorlds.CampaignSystem.ViewModelCollection.Party;
using TroopCompositionPlanner.Core.Classification;
using TroopCompositionPlanner.Core.Models;
using TroopCompositionPlanner.Core.Refresh;

namespace TroopCompositionPlanner.Game.GameIntegration
{
    public sealed class CampaignPlannerSession : IDisposable, IPlannerDataSource
    {
        private readonly PartySnapshotReader reader;
        private PartyVM screen;
        private bool disposed;
        public PlannerRefreshCoordinator Refresh { get; }

        public CampaignPlannerSession(IPlannerLog log)
        {
            if (log == null) throw new ArgumentNullException(nameof(log));
            reader = new PartySnapshotReader(log);
            // Until stage 5 supplies a repository, use an empty in-memory plan only.
            Refresh = new PlannerRefreshCoordinator(this,
                new CompositionPreset("default", "{=tcp_default_preset}默认方案", new TroopTarget[0]),
                exception => log.Error("RefreshFailed", exception));
        }

        // Stage 4 will attach/detach the actual PartyVM. An older finalizer cannot clear a newer screen.
        public void AttachPartyScreen(PartyVM viewModel)
        {
            if (disposed) return;
            if (viewModel == null) throw new ArgumentNullException(nameof(viewModel));
            if (ReferenceEquals(screen, viewModel)) return;
            screen = viewModel; Refresh.NotifyChanged();
        }

        public void DetachPartyScreen(PartyVM viewModel)
        {
            if (disposed || !ReferenceEquals(screen, viewModel)) return;
            screen = null; Refresh.NotifyChanged();
        }

        bool IPlannerDataSource.TryProbe(out RosterStamp stamp)
        {
            stamp = null;
            return !disposed && reader.TryProbe(screen, out stamp);
        }

        bool IPlannerDataSource.TryRead(RosterStamp expected, out PlannerSnapshot snapshot)
        {
            snapshot = null;
            return !disposed && reader.TryRead(screen, expected, out snapshot);
        }

        bool IPlannerDataSource.TryReadGraph(out UpgradeTreeAnalyzer graph)
        {
            graph = null;
            return !disposed && reader.TryReadUpgradeGraph(out graph);
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true; screen = null; reader.ClearContext(); Refresh.Dispose();
        }
    }
}
