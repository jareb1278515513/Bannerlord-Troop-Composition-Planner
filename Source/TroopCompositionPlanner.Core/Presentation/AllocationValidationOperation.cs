using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using TroopCompositionPlanner.Core.Classification;
using TroopCompositionPlanner.Core.Models;
using TroopCompositionPlanner.Core.Persistence;
using TroopCompositionPlanner.Core.Refresh;

namespace TroopCompositionPlanner.Core.Presentation
{
    // Immutable proof inputs for one pending save. No game objects or I/O.
    public sealed class AllocationValidationOperation : IDisposable
    {
        private IEnumerator<int> work;
        public PlannerConfiguration Configuration { get; private set; }
        public UpgradeTreeAnalyzer Graph { get; private set; }
        public IReadOnlyDictionary<string, int> Counts { get; private set; }
        public bool IsCompleted { get; private set; }
        public bool IsDisposed { get; private set; }
        public string IssueCode { get; private set; }
        public AllocationValidationOperation(PlannerConfiguration configuration, UpgradeTreeAnalyzer graph, IReadOnlyDictionary<string, int> counts)
        {
            Configuration = configuration ?? throw new ArgumentNullException(nameof(configuration));
            Graph = graph ?? throw new ArgumentNullException(nameof(graph));
            if (counts == null) throw new ArgumentNullException(nameof(counts));
            Counts = new ReadOnlyDictionary<string, int>(counts.ToDictionary(p => p.Key, p => p.Value, StringComparer.Ordinal));
            IssueCode = ConfigurationValidator.Validate(configuration); work = Validate().GetEnumerator();
        }
        private IEnumerable<int> Validate()
        {
            if (IssueCode != null) yield break;
            foreach (var preset in Configuration.Presets)
            {
                var groups = new Dictionary<string, List<TrainingAllocation>>(StringComparer.Ordinal);
                foreach (var a in preset.TrainingAllocations)
                {
                    if (a.Count > 0) {
                        List<TrainingAllocation> group;
                        if (!groups.TryGetValue(a.SourceTroopId, out group)) groups.Add(a.SourceTroopId, group = new List<TrainingAllocation>());
                        group.Add(a);
                    }
                    yield return 0;
                }
                foreach (var group in groups)
                {
                    int available;
                    if (!Counts.TryGetValue(group.Key, out available) || available < 0) { IssueCode = "AllocationCountsUnavailable"; yield break; }
                    long total = 0; foreach (var a in group.Value) { total += a.Count; yield return 0; }
                    if (total > available) { IssueCode = "AllocationExceedsAvailable"; yield break; }
                    using (var route = new UpgradeRouteOperation(Graph, group.Key, preset.Targets.Select(t => t.TroopId)))
                    {
                        foreach (int step in route.Walk()) yield return step;
                        route.CompleteWalk();
                        if (!route.IsAmbiguous) { IssueCode = "AllocationDirectionUnavailable"; yield break; }
                        foreach (var a in group.Value)
                        { if (!route.Reaches(a.TargetTroopId)) { IssueCode = "AllocationDirectionUnavailable"; yield break; } yield return 0; }
                    }
                }
            }
        }
        public void Advance(PlannerWorkBudget budget)
        {
            if (budget == null) throw new ArgumentNullException(nameof(budget));
            if (IsDisposed || IsCompleted) return;
            while (budget.TrySpend()) if (!work.MoveNext()) { IsCompleted = true; work.Dispose(); work = null; break; }
        }
        public bool MatchesDraft(PlannerConfiguration draft, UpgradeTreeAnalyzer graph) => !IsDisposed && IsCompleted && IssueCode == null &&
            draft != null && ReferenceEquals(Graph, graph) && Configuration.ActivePresetId == draft.ActivePresetId &&
            Configuration.Presets.SequenceEqual(draft.Presets);
        public bool CountsMatch(IReadOnlyDictionary<string, int> current) => !IsDisposed && current != null &&
            Counts.All(p => current.ContainsKey(p.Key) && current[p.Key] == p.Value);
        public void Dispose()
        { if (IsDisposed) return; IsDisposed = true; work?.Dispose(); work = null; Configuration = null; Graph = null; Counts = null; }
    }
}
