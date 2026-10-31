using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using TroopCompositionPlanner.Core.Classification;
using TroopCompositionPlanner.Core.Refresh;

namespace TroopCompositionPlanner.Core.Presentation
{
    public sealed class UpgradeRoutePage
    {
        public ReadOnlyCollection<string> Nodes { get; }
        public string NextEndId { get; }
        internal UpgradeRoutePage(List<string> nodes, string next) { nodes.Reverse(); Nodes = nodes.AsReadOnly(); NextEndId = next; }
    }
    // One finite BFS. Each node/edge yields; cycles cannot repeat nodes.
    public sealed class UpgradeRouteOperation : IDisposable
    {
        private UpgradeTreeAnalyzer graph;
        private IEnumerator<int> work;
        private readonly string source;
        private readonly HashSet<string> targets;
        private readonly Dictionary<string, string> parents = new Dictionary<string, string>(StringComparer.Ordinal);
        private readonly HashSet<string> reached = new HashSet<string>(StringComparer.Ordinal);
        public bool IsCompleted { get; private set; }
        public bool IsReliable { get; }
        public int ReachableTargetCount => reached.Count;
        public bool IsAmbiguous => IsCompleted && IsReliable && !targets.Contains(source) && reached.Count > 1;
        public UpgradeRouteOperation(UpgradeTreeAnalyzer graph, string source, IEnumerable<string> targetIds)
        {
            this.graph = graph ?? throw new ArgumentNullException(nameof(graph));
            this.source = source ?? throw new ArgumentNullException(nameof(source));
            targets = new HashSet<string>(targetIds ?? throw new ArgumentNullException(nameof(targetIds)), StringComparer.Ordinal);
            IsReliable = graph.Contains(source) && !graph.IsHero(source) && !graph.IsUncertain(source);
            work = Walk().GetEnumerator();
        }
        internal IEnumerable<int> Walk()
        {
            if (targets.Count == 0 || !graph.Contains(source) || graph.IsHero(source)) yield break;
            var queue = new Queue<string>(); parents.Add(source, null); queue.Enqueue(source);
            while (queue.Count > 0)
            {
                string id = queue.Dequeue(); if (targets.Contains(id)) reached.Add(id); yield return 0;
                foreach (string next in graph.UpgradeTargets(id))
                {
                    if (!parents.ContainsKey(next)) { parents.Add(next, id); queue.Enqueue(next); }
                    yield return 0;
                }
            }
        }
        public void Advance(PlannerWorkBudget budget)
        {
            if (budget == null) throw new ArgumentNullException(nameof(budget));
            if (work == null || IsCompleted) return;
            while (budget.TrySpend()) if (!work.MoveNext()) { CompleteWalk(); break; }
        }
        internal void CompleteWalk() { IsCompleted = true; work?.Dispose(); work = null; }
        public bool Reaches(string target) => IsCompleted && target != null && reached.Contains(target);
        public UpgradeRoutePage ReadPage(string endId, int size = 6)
        {
            if (!IsCompleted || endId == null || !parents.ContainsKey(endId)) return null;
            if (size < 2 || size > 16) throw new ArgumentOutOfRangeException(nameof(size));
            var nodes = new List<string>(); string cursor = endId;
            while (cursor != null && nodes.Count < size) { nodes.Add(cursor); cursor = parents[cursor]; }
            // Overlap one node so edges across page boundaries stay visible.
            return new UpgradeRoutePage(nodes, cursor == null ? null : nodes[nodes.Count - 1]);
        }
        public void Dispose() { work?.Dispose(); work = null; graph = null; parents.Clear(); reached.Clear(); }
    }
}
