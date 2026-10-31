using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using TroopCompositionPlanner.Core.Models;

namespace TroopCompositionPlanner.Core.Calculations
{
    public sealed class QuotaResult
    {
        public IReadOnlyDictionary<string, int> Targets { get; }
        public int FreeSlots { get; }
        public decimal FreePercentage { get; }
        internal QuotaResult(Dictionary<string, int> targets, int freeSlots, decimal freePercentage)
        {
            Targets = new ReadOnlyDictionary<string, int>(targets);
            FreeSlots = freeSlots;
            FreePercentage = freePercentage;
        }
    }

    public static class QuotaCalculator
    {
        public static QuotaResult Calculate(CompositionPreset preset, int soldierCapacity)
        {
            PresetValidator.RequireValid(preset);
            if (soldierCapacity < 0) throw new ArgumentOutOfRangeException(nameof(soldierCapacity));
            decimal free = 100 - preset.Targets.Sum(t => t.Percentage);
            var shares = preset.Targets.Select(t => new WeightedShare { Id = t.TroopId, Weight = t.Percentage }).ToList();
            var freeShare = new WeightedShare { Id = "", Weight = free, IsFree = true };
            shares.Add(freeShare);
            IntegerApportionment.Allocate(soldierCapacity, shares);
            return new QuotaResult(shares.Where(s => !s.IsFree).ToDictionary(s => s.Id, s => s.Count,
                StringComparer.Ordinal), freeShare.Count, free);
        }
    }
}
