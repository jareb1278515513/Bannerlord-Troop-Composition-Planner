using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using TroopCompositionPlanner.Core.Models;
using TroopCompositionPlanner.Core.Refresh;

namespace TroopCompositionPlanner.Core.Classification
{
    public sealed class GraphDiagnostic
    {
        public string Code { get; }
        public string TroopId { get; }
        public string ReferencedId { get; }
        internal GraphDiagnostic(string code, string troopId, string referencedId = null)
        {
            Code = code; TroopId = troopId; ReferencedId = referencedId;
        }
    }

    public sealed class UpgradeTreeAnalyzer
    {
        private readonly Dictionary<string, TroopDefinition> troops;
        private readonly Dictionary<string, HashSet<string>> forward;
        private readonly Dictionary<string, HashSet<string>> reverse;
        private readonly HashSet<string> uncertain;
        public ReadOnlyCollection<GraphDiagnostic> Diagnostics { get; }
        public int TroopCount => troops.Count;
        public int EdgeCount { get; private set; }
        private readonly List<GraphDiagnostic> diagnostics = new List<GraphDiagnostic>();

        internal UpgradeTreeAnalyzer()
        {
            troops = new Dictionary<string, TroopDefinition>(StringComparer.Ordinal);
            forward = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
            reverse = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
            uncertain = new HashSet<string>(StringComparer.Ordinal);
            Diagnostics = diagnostics.AsReadOnly();
        }

        public UpgradeTreeAnalyzer(IEnumerable<TroopDefinition> definitions) : this()
        {
            if (definitions == null) throw new ArgumentNullException(nameof(definitions));
            foreach (int step in Build(definitions)) { }
        }

        // The synchronous constructor and staged loader share exactly the same graph rules.
        internal IEnumerable<int> Build(IEnumerable<TroopDefinition> definitions)
        {
            foreach (var troop in definitions)
            {
                if (troop == null) throw new ArgumentException("Null troop definition.", nameof(definitions));
                if (troops.ContainsKey(troop.Id)) throw new ArgumentException("Duplicate troop ID: " + troop.Id, nameof(definitions));
                troops.Add(troop.Id, troop);
                forward.Add(troop.Id, new HashSet<string>(StringComparer.Ordinal));
                reverse.Add(troop.Id, new HashSet<string>(StringComparer.Ordinal));
                yield return 0;
            }
            foreach (var troop in troops.Values)
            {
                yield return 0;
                if (troop.IsHero) continue;
                if (!troop.UpgradeDataReliable)
                {
                    uncertain.Add(troop.Id);
                    diagnostics.Add(new GraphDiagnostic("UnavailableUpgradeData", troop.Id));
                }
                foreach (var targetId in troop.UpgradeTargetIds)
                {
                    TroopDefinition target;
                    if (string.IsNullOrWhiteSpace(targetId) || !troops.TryGetValue(targetId, out target) || target.IsHero)
                    {
                        uncertain.Add(troop.Id);
                        diagnostics.Add(new GraphDiagnostic("InvalidUpgradeTarget", troop.Id, targetId));
                        yield return 0;
                        continue;
                    }
                    if (forward[troop.Id].Add(targetId)) { reverse[targetId].Add(troop.Id); EdgeCount++; }
                    yield return 0;
                }
            }
            foreach (int step in DetectCycles()) yield return step;
            // An incomplete or cyclic descendant makes an ancestor's full target set uncertain.
            var pending = new Queue<string>();
            foreach (var id in uncertain) { pending.Enqueue(id); yield return 0; }
            while (pending.Count > 0)
            {
                foreach (var parent in reverse[pending.Dequeue()])
                {
                    if (uncertain.Add(parent)) pending.Enqueue(parent);
                    yield return 0;
                }
                yield return 0;
            }
        }

        public bool Contains(string id) => id != null && troops.ContainsKey(id);
        public bool IsHero(string id) => Contains(id) && troops[id].IsHero;
        public bool IsUncertain(string id) => !Contains(id) || uncertain.Contains(id);
        internal IEnumerable<string> UpgradeTargets(string id) => Contains(id) ? forward[id] : Enumerable.Empty<string>();

        public IReadOnlyCollection<string> GetAncestors(string targetId)
        {
            if (!Contains(targetId) || IsHero(targetId)) return Array.AsReadOnly(new string[0]);
            var visited = new HashSet<string>(StringComparer.Ordinal) { targetId };
            var result = new List<string>();
            var queue = new Queue<string>(); queue.Enqueue(targetId);
            while (queue.Count > 0)
                foreach (var parent in reverse[queue.Dequeue()])
                    if (visited.Add(parent)) { result.Add(parent); queue.Enqueue(parent); }
            return Array.AsReadOnly(result.OrderBy(id => id, StringComparer.Ordinal).ToArray());
        }

        private sealed class Frame
        {
            internal string Id;
            internal IEnumerator<string> Edges;
        }

        private IEnumerable<int> DetectCycles()
        {
            // Iterative Kosaraju: no recursion, including on large mod upgrade chains.
            var visited = new HashSet<string>(StringComparer.Ordinal);
            var finish = new List<string>();
            foreach (var id in troops.Keys)
            {
                yield return 0;
                if (!visited.Add(id)) continue;
                var stack = new Stack<Frame>();
                stack.Push(new Frame { Id = id, Edges = forward[id].GetEnumerator() });
                while (stack.Count > 0)
                {
                    var frame = stack.Peek();
                    if (frame.Edges.MoveNext())
                    {
                        string child = frame.Edges.Current;
                        if (visited.Add(child)) stack.Push(new Frame { Id = child, Edges = forward[child].GetEnumerator() });
                    }
                    else { frame.Edges.Dispose(); finish.Add(frame.Id); stack.Pop(); }
                    yield return 0;
                }
            }
            visited = new HashSet<string>(StringComparer.Ordinal);
            for (int i = finish.Count - 1; i >= 0; i--)
            {
                yield return 0;
                string id = finish[i];
                if (!visited.Add(id)) continue;
                var component = new List<string>(); var stack = new Stack<string>(); stack.Push(id);
                while (stack.Count > 0)
                {
                    string current = stack.Pop(); component.Add(current);
                    foreach (var parent in reverse[current])
                    {
                        if (visited.Add(parent)) stack.Push(parent);
                        yield return 0;
                    }
                    yield return 0;
                }
                if (component.Count == 1 && !forward[id].Contains(id)) continue;
                foreach (var member in component)
                {
                    uncertain.Add(member);
                    diagnostics.Add(new GraphDiagnostic("UpgradeCycle", member));
                    yield return 0;
                }
            }
        }
    }

    // Partial graphs are private until all validation and uncertainty propagation has finished.
    public sealed class UpgradeTreeBuildOperation : IDisposable
    {
        private UpgradeTreeAnalyzer graph = new UpgradeTreeAnalyzer();
        private IEnumerator<int> steps;
        private bool disposed;
        public bool IsCompleted { get; private set; }
        public UpgradeTreeAnalyzer Result => IsCompleted && !disposed ? graph : null;

        public UpgradeTreeBuildOperation(IEnumerable<TroopDefinition> definitions)
        {
            if (definitions == null) throw new ArgumentNullException(nameof(definitions));
            steps = graph.Build(definitions).GetEnumerator();
        }

        public void Advance(PlannerWorkBudget budget)
        {
            if (disposed) throw new ObjectDisposedException(nameof(UpgradeTreeBuildOperation));
            if (budget == null) throw new ArgumentNullException(nameof(budget));
            try
            {
                while (!IsCompleted && budget.TrySpend())
                    if (!steps.MoveNext()) { IsCompleted = true; steps.Dispose(); steps = null; }
            }
            catch { Dispose(); throw; }
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            try { steps?.Dispose(); }
            finally { steps = null; graph = null; }
        }
    }
}
