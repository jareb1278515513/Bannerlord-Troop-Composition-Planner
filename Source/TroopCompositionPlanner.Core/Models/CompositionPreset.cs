using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace TroopCompositionPlanner.Core.Models
{
    public enum CapacityMode { Automatic, Manual }
    public enum TroopStatus { Target, Training, Ambiguous, NonTarget, Unresolved, Hero }

    public sealed class TroopTarget
    {
        public string TroopId { get; }
        public decimal Percentage { get; }

        // Inputs remain representable so UI validation can report all errors at once.
        public TroopTarget(string troopId, decimal percentage)
        {
            TroopId = troopId;
            Percentage = percentage;
        }
    }

    public sealed class TrainingAllocation
    {
        public string SourceTroopId { get; }
        public string TargetTroopId { get; }
        public int Count { get; }

        public TrainingAllocation(string sourceTroopId, string targetTroopId, int count)
        {
            SourceTroopId = sourceTroopId;
            TargetTroopId = targetTroopId;
            Count = count;
        }
    }

    public sealed class CompositionPreset
    {
        public string Id { get; }
        public string Name { get; }
        public CapacityMode CapacityMode { get; }
        public int ManualCapacity { get; }
        public ReadOnlyCollection<TroopTarget> Targets { get; }
        public ReadOnlyCollection<TrainingAllocation> TrainingAllocations { get; }

        public CompositionPreset(string id, string name, IEnumerable<TroopTarget> targets,
            CapacityMode capacityMode = CapacityMode.Automatic, int manualCapacity = 0,
            IEnumerable<TrainingAllocation> trainingAllocations = null)
        {
            if (targets == null) throw new ArgumentNullException(nameof(targets));
            Id = id;
            Name = name;
            Targets = Array.AsReadOnly(targets.ToArray());
            CapacityMode = capacityMode;
            ManualCapacity = manualCapacity;
            TrainingAllocations = Array.AsReadOnly(
                (trainingAllocations ?? Enumerable.Empty<TrainingAllocation>()).ToArray());
        }
    }
}
