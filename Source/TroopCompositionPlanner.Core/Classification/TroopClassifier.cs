using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using TroopCompositionPlanner.Core.Models;

namespace TroopCompositionPlanner.Core.Classification
{
    public sealed class TroopClassification
    {
        public TroopStatus Status { get; }
        public ReadOnlyCollection<string> ReachableTargetIds { get; }
        internal TroopClassification(TroopStatus status, IEnumerable<string> targets)
        {
            Status = status;
            ReachableTargetIds = Array.AsReadOnly(targets.OrderBy(t => t, StringComparer.Ordinal).ToArray());
        }
    }

    public sealed class TroopClassifier
    {
        private readonly UpgradeTreeAnalyzer graph;
        private readonly HashSet<string> targets;
        private readonly Dictionary<string, TroopClassification> cache = new Dictionary<string, TroopClassification>(StringComparer.Ordinal);
        private readonly Dictionary<string, List<string>> reachable = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        public ReadOnlyCollection<string> MissingTargetIds { get; }

        public TroopClassifier(UpgradeTreeAnalyzer graph, IEnumerable<string> targetIds)
        {
            if (graph == null) throw new ArgumentNullException(nameof(graph));
            if (targetIds == null) throw new ArgumentNullException(nameof(targetIds));
            this.graph = graph;
            targets = new HashSet<string>(StringComparer.Ordinal);
            foreach (var id in targetIds)
            {
                if (string.IsNullOrWhiteSpace(id)) throw new ArgumentException("Target ID required.", nameof(targetIds));
                targets.Add(id);
            }
            MissingTargetIds = Array.AsReadOnly(targets.Where(t => !graph.Contains(t) || graph.IsHero(t))
                .OrderBy(t => t, StringComparer.Ordinal).ToArray());
            foreach (var target in targets.Where(t => graph.Contains(t) && !graph.IsHero(t)))
                foreach (var source in graph.GetAncestors(target))
                {
                    List<string> ids;
                    if (!reachable.TryGetValue(source, out ids)) { ids = new List<string>(); reachable.Add(source, ids); }
                    ids.Add(target);
                }
        }

        public TroopClassification Classify(string troopId, bool isHero = false)
        {
            if (isHero) return new TroopClassification(TroopStatus.Hero, new string[0]);
            TroopClassification result;
            if (!cache.TryGetValue(troopId, out result)) cache.Add(troopId, result = ClassifyUncached(troopId));
            return result;
        }

        private TroopClassification ClassifyUncached(string troopId)
        {
            if (graph.IsHero(troopId)) return new TroopClassification(TroopStatus.Hero, new string[0]);
            if (!graph.Contains(troopId)) return new TroopClassification(TroopStatus.Unresolved, new string[0]);
            if (targets.Contains(troopId)) return new TroopClassification(TroopStatus.Target, new[] { troopId });
            List<string> ids;
            if (!reachable.TryGetValue(troopId, out ids)) ids = new List<string>();
            if (graph.IsUncertain(troopId)) return new TroopClassification(TroopStatus.Unresolved, ids);
            return new TroopClassification(ids.Count == 0 ? TroopStatus.NonTarget :
                ids.Count == 1 ? TroopStatus.Training : TroopStatus.Ambiguous, ids);
        }
    }
}
