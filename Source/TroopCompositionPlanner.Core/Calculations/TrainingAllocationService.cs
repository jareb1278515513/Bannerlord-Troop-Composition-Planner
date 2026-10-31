using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using TroopCompositionPlanner.Core.Classification;
using TroopCompositionPlanner.Core.Models;

namespace TroopCompositionPlanner.Core.Calculations
{
    public sealed class TrainingAllocationResult
    {
        public ReadOnlyCollection<TrainingAllocation> Allocations { get; }
        public ReadOnlyCollection<ValidationIssue> Adjustments { get; }
        internal TrainingAllocationResult(List<TrainingAllocation> allocations, List<ValidationIssue> adjustments)
        {
            Allocations = allocations.AsReadOnly(); Adjustments = adjustments.AsReadOnly();
        }
    }

    public static class TrainingAllocationService
    {
        // Derived snapshot only. Legacy manual allocations never influence automatic shares.
        internal static TrainingAllocationResult AllocateAutomatically(CompositionPreset preset, IEnumerable<ClassifiedRosterEntry> members)
        {
            var weights = preset.Targets.ToDictionary(t => t.TroopId, t => t.Percentage, StringComparer.Ordinal);
            var allocations = new List<TrainingAllocation>();
            foreach (var member in members)
            {
                if (member.Entry.Count == 0 || member.Classification.Status != TroopStatus.Ambiguous) continue;
                var shares = new List<WeightedShare>();
                foreach (var id in member.Classification.ReachableTargetIds)
                {
                    decimal weight;
                    if (weights.TryGetValue(id, out weight) && weight > 0) shares.Add(new WeightedShare { Id = id, Weight = weight });
                }
                // No positive reachable ratio means no defensible split, rather than an arbitrary 50/50.
                if (shares.Count == 0) continue;
                if (shares.Count == 1) {
                    allocations.Add(new TrainingAllocation(member.Entry.TroopId, shares[0].Id, member.Entry.Count));
                    continue;
                }
                IntegerApportionment.Allocate(member.Entry.Count, shares);
                foreach (var share in shares.OrderBy(s => s.Id, StringComparer.Ordinal))
                    if (share.Count > 0) allocations.Add(new TrainingAllocation(member.Entry.TroopId, share.Id, share.Count));
            }
            return new TrainingAllocationResult(allocations, new List<ValidationIssue>());
        }

        // Historical schema-1 compatibility helpers; current runtime uses AllocateAutomatically.
        // Quantity-only maintenance does not need a graph, prisoners, quotas or UI statistics.
        // Every requested source must have a known count; unavailable data must never mean zero.
        public static TrainingAllocationResult ClampToCounts(CompositionPreset preset, IReadOnlyDictionary<string, int> counts)
        {
            PresetValidator.RequireValid(preset);
            if (counts == null) throw new ArgumentNullException(nameof(counts));
            var effective = new List<TrainingAllocation>();
            var adjustments = new List<ValidationIssue>();
            foreach (var group in preset.TrainingAllocations.GroupBy(a => a.SourceTroopId, StringComparer.Ordinal)
                .OrderBy(g => g.Key, StringComparer.Ordinal))
            {
                int available;
                if (!counts.TryGetValue(group.Key, out available) || available < 0)
                    throw new ArgumentException("A known nonnegative count is required for " + group.Key, nameof(counts));
                var shares = group.Where(a => a.Count > 0)
                    .Select(a => new WeightedShare { Id = a.TargetTroopId, Weight = a.Count }).ToList();
                if (shares.Sum(s => s.Weight) > available)
                {
                    IntegerApportionment.Allocate(available, shares);
                    adjustments.Add(new ValidationIssue("AllocationReduced", group.Key));
                }
                else foreach (var share in shares) share.Count = (int)share.Weight;
                effective.AddRange(shares.Where(s => s.Count > 0).OrderBy(s => s.Id, StringComparer.Ordinal)
                    .Select(s => new TrainingAllocation(group.Key, s.Id, s.Count)));
            }
            return new TrainingAllocationResult(effective, adjustments);
        }

        public static TrainingAllocationResult Reconcile(CompositionPreset preset, RosterSnapshot members, TroopClassifier classifier)
        {
            PresetValidator.RequireValid(preset);
            if (members == null) throw new ArgumentNullException(nameof(members));
            if (classifier == null) throw new ArgumentNullException(nameof(classifier));
            var counts = members.Entries.ToDictionary(e => e.TroopId, StringComparer.Ordinal);
            var effective = new List<TrainingAllocation>();
            var adjustments = new List<ValidationIssue>();
            foreach (var group in preset.TrainingAllocations.GroupBy(a => a.SourceTroopId, StringComparer.Ordinal)
                .OrderBy(g => g.Key, StringComparer.Ordinal))
            {
                RosterEntry source;
                counts.TryGetValue(group.Key, out source);
                var status = classifier.Classify(group.Key, source != null && source.IsHero);
                var valid = new List<WeightedShare>();
                foreach (var allocation in group)
                {
                    if (allocation.Count == 0) continue;
                    if (status.Status != TroopStatus.Ambiguous || !status.ReachableTargetIds.Contains(allocation.TargetTroopId))
                    {
                        adjustments.Add(new ValidationIssue("AllocationDirectionUnavailable", group.Key));
                        continue;
                    }
                    valid.Add(new WeightedShare { Id = allocation.TargetTroopId, Weight = allocation.Count });
                }
                if (valid.Count == 0) continue;
                decimal requested = valid.Sum(s => s.Weight);
                int available = source == null ? 0 : source.Count;
                if (requested > available)
                {
                    IntegerApportionment.Allocate(available, valid);
                    adjustments.Add(new ValidationIssue("AllocationReduced", group.Key));
                }
                else foreach (var share in valid) share.Count = (int)share.Weight;
                effective.AddRange(valid.Where(s => s.Count > 0).OrderBy(s => s.Id, StringComparer.Ordinal)
                    .Select(s => new TrainingAllocation(group.Key, s.Id, s.Count)));
            }
            return new TrainingAllocationResult(effective, adjustments);
        }
    }
}
