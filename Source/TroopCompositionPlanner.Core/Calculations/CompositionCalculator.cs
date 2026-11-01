using System;
using System.Collections.Generic;
using System.Linq;
using TroopCompositionPlanner.Core.Classification;
using TroopCompositionPlanner.Core.Models;

namespace TroopCompositionPlanner.Core.Calculations
{
    // Reuse target reachability while target IDs and the troop catalog remain unchanged.
    public sealed class PreparedComposition
    {
        private readonly CompositionPreset preset;
        private readonly UpgradeTreeAnalyzer graph;
        private readonly TroopClassifier classifier;

        public PreparedComposition(CompositionPreset preset, UpgradeTreeAnalyzer graph)
        {
            PresetValidator.RequireValid(preset);
            this.preset = preset;
            this.graph = graph ?? throw new ArgumentNullException(nameof(graph));
            classifier = new TroopClassifier(graph, preset.Targets.Select(t => t.TroopId));
        }

        private PreparedComposition(CompositionPreset preset, UpgradeTreeAnalyzer graph, TroopClassifier classifier)
        { this.preset = preset; this.graph = graph; this.classifier = classifier; }

        public PreparedComposition WithPreset(CompositionPreset next)
        {
            PresetValidator.RequireValid(next);
            return preset.Targets.Select(t => t.TroopId).SequenceEqual(next.Targets.Select(t => t.TroopId), StringComparer.Ordinal)
                ? new PreparedComposition(next, graph, classifier) : new PreparedComposition(next, graph);
        }

        public CompositionResult Calculate(int gameLimit, RosterSnapshot members, RosterSnapshot prisoners)
        {
            return CompositionCalculator.CalculatePrepared(preset, gameLimit, members, prisoners, graph, classifier);
        }

        public TroopCompositionPlanner.Core.Presentation.TransferRosterResult ClassifyTransfers(
            RosterSnapshot members, RosterSnapshot prisoners, TroopCompositionPlanner.Core.Presentation.TransferRosterResult previous = null)
        {
            return new TroopCompositionPlanner.Core.Presentation.TransferRosterResult(preset, classifier, members, prisoners, previous);
        }
    }

    public static class CompositionCalculator
    {
        public static CompositionResult Calculate(CompositionPreset preset, int gameLimit, RosterSnapshot members,
            RosterSnapshot prisoners, UpgradeTreeAnalyzer graph)
        {
            return new PreparedComposition(preset, graph).Calculate(gameLimit, members, prisoners);
        }

        internal static CompositionResult CalculatePrepared(CompositionPreset preset, int gameLimit, RosterSnapshot members,
            RosterSnapshot prisoners, UpgradeTreeAnalyzer graph, TroopClassifier classifier)
        {
            if (members == null) throw new ArgumentNullException(nameof(members));
            if (prisoners == null) throw new ArgumentNullException(nameof(prisoners));
            var classifiedMembers = members.Entries.Select(e => new ClassifiedRosterEntry(e,
                classifier.Classify(e.TroopId, e.IsHero))).ToList();
            int heroes = classifiedMembers.Where(e => e.Classification.Status == TroopStatus.Hero).Sum(e => e.Entry.Count);
            var capacity = CapacityCalculator.Calculate(preset.CapacityMode, gameLimit, heroes, preset.ManualCapacity);
            var quotas = QuotaCalculator.Calculate(preset, capacity.SoldierCapacity);
            var allocation = TrainingAllocationService.AllocateAutomatically(preset, classifiedMembers);
            var bySource = allocation.Allocations.GroupBy(a => a.SourceTroopId, StringComparer.Ordinal)
                .ToDictionary(g => g.Key, g => g.ToArray(), StringComparer.Ordinal);
            var active = preset.Targets.ToDictionary(t => t.TroopId, t => 0, StringComparer.Ordinal);
            var training = preset.Targets.ToDictionary(t => t.TroopId, t => 0, StringComparer.Ordinal);
            int nonTarget = 0, unassigned = 0, unresolved = 0;
            foreach (var item in classifiedMembers)
            {
                int count = item.Entry.Count;
                switch (item.Classification.Status)
                {
                    case TroopStatus.Target: active[item.Entry.TroopId] += count; break;
                    case TroopStatus.Training: training[item.Classification.ReachableTargetIds[0]] += count; break;
                    case TroopStatus.Ambiguous:
                        TrainingAllocation[] assigned;
                        int used = 0;
                        if (bySource.TryGetValue(item.Entry.TroopId, out assigned))
                            foreach (var direction in assigned) { training[direction.TargetTroopId] += direction.Count; used += direction.Count; }
                        unassigned += count - used;
                        break;
                    case TroopStatus.NonTarget: nonTarget += count; break;
                    case TroopStatus.Unresolved: unresolved += count; break;
                }
            }
            var results = preset.Targets.Select(t => new TargetResult(t.TroopId, t.Percentage, quotas.Targets[t.TroopId],
                graph.Contains(t.TroopId) && !graph.IsHero(t.TroopId), active[t.TroopId], training[t.TroopId])).ToList();
            var prisonerResult = new PrisonerResult(prisoners.Entries.Select(e => new ClassifiedRosterEntry(e,
                classifier.Classify(e.TroopId, e.IsHero))).ToList());
            return new CompositionResult(capacity, quotas, results, classifiedMembers, prisonerResult, allocation,
                members, nonTarget, unassigned, unresolved, graph.Diagnostics);
        }
    }
}
