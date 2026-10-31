using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using TroopCompositionPlanner.Core.Models;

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
        public int EdgeCount { get; }

        public UpgradeTreeAnalyzer(IEnumerable<TroopDefinition> definitions)
        {
            if (definitions == null) throw new ArgumentNullException(nameof(definitions));
            troops = new Dictionary<string, TroopDefinition>(StringComparer.Ordinal);
            foreach (var troop in definitions)
            {
                if (troop == null) throw new ArgumentException("Null troop definition.", nameof(definitions));
                if (troops.ContainsKey(troop.Id)) throw new ArgumentException("Duplicate troop ID: " + troop.Id, nameof(definitions));
                troops.Add(troop.Id, troop);
            }
            forward = troops.Keys.ToDictionary(k => k, k => new HashSet<string>(StringComparer.Ordinal), StringComparer.Ordinal);
            reverse = troops.Keys.ToDictionary(k => k, k => new HashSet<string>(StringComparer.Ordinal), StringComparer.Ordinal);
            uncertain = new HashSet<string>(StringComparer.Ordinal);
            var diagnostics = new List<GraphDiagnostic>();
            int edges = 0;
            foreach (var troop in troops.Values)
            {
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
                        continue;
                    }
                    if (forward[troop.Id].Add(targetId)) { reverse[targetId].Add(troop.Id); edges++; }
                }
            }
            EdgeCount = edges;
            DetectCycles(diagnostics);
            // An incomplete or cyclic descendant makes an ancestor's full target set uncertain.
            var pending = new Queue<string>(uncertain);
            while (pending.Count > 0)
                foreach (var parent in reverse[pending.Dequeue()])
                    if (uncertain.Add(parent)) pending.Enqueue(parent);
            Diagnostics = diagnostics.AsReadOnly();
        }

        public bool Contains(string id) => id != null && troops.ContainsKey(id);
        public bool IsHero(string id) => Contains(id) && troops[id].IsHero;
        public bool IsUncertain(string id) => !Contains(id) || uncertain.Contains(id);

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

        private void DetectCycles(List<GraphDiagnostic> diagnostics)
        {
            // Iterative Kosaraju: no recursion, including on large mod upgrade chains.
            var visited = new HashSet<string>(StringComparer.Ordinal);
            var finish = new List<string>();
            foreach (var id in troops.Keys)
            {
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
                }
            }
            visited.Clear();
            for (int i = finish.Count - 1; i >= 0; i--)
            {
                string id = finish[i];
                if (!visited.Add(id)) continue;
                var component = new List<string>(); var stack = new Stack<string>(); stack.Push(id);
                while (stack.Count > 0)
                {
                    string current = stack.Pop(); component.Add(current);
                    foreach (var parent in reverse[current]) if (visited.Add(parent)) stack.Push(parent);
                }
                if (component.Count == 1 && !forward[id].Contains(id)) continue;
                foreach (var member in component)
                {
                    uncertain.Add(member);
                    diagnostics.Add(new GraphDiagnostic("UpgradeCycle", member));
                }
            }
        }
    }
}
