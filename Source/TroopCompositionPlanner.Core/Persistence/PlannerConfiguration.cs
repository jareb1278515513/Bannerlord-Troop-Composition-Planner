using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using TroopCompositionPlanner.Core.Calculations;
using TroopCompositionPlanner.Core.Models;

namespace TroopCompositionPlanner.Core.Persistence
{
    public sealed class PlannerConfiguration
    {
        public ReadOnlyCollection<CompositionPreset> Presets { get; }
        public string ActivePresetId { get; }
        public CompositionPreset ActivePreset => Presets.First(p => string.Equals(p.Id, ActivePresetId, StringComparison.Ordinal));
        public PlannerConfiguration(IEnumerable<CompositionPreset> presets, string activePresetId)
        {
            if (presets == null) throw new ArgumentNullException(nameof(presets));
            Presets = Array.AsReadOnly(presets.ToArray()); ActivePresetId = activePresetId;
        }
        public static PlannerConfiguration CreateDefault() => new PlannerConfiguration(new[] {
            new CompositionPreset("default", "{=tcp_default_preset}Default preset", new TroopTarget[0]) }, "default");
    }

    public static class ConfigurationValidator
    {
        // Defensive payload/editor bounds, not game performance guarantees.
        public const int MaxPresets = 128, MaxTargetsPerPreset = 4096, MaxAllocationsPerPreset = 16384;
        public const int MaxIdLength = 256, MaxNameLength = 128;
        public static string Validate(PlannerConfiguration configuration)
        {
            if (configuration == null) return "ConfigurationRequired";
            if (configuration.Presets.Count == 0) return "LastPresetRequired";
            if (configuration.Presets.Count > MaxPresets) return "TooManyPresets";
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (var preset in configuration.Presets)
            {
                var issues = PresetValidator.Validate(preset);
                if (issues.Count > 0) return issues[0].Code;
                if (!ids.Add(preset.Id)) return "DuplicatePresetId";
                if (preset.Id.Length > MaxIdLength || preset.Name.Length > MaxNameLength) return "ConfigurationTextTooLong";
                if (preset.Targets.Count > MaxTargetsPerPreset) return "TooManyTargets";
                if (preset.TrainingAllocations.Count > MaxAllocationsPerPreset) return "TooManyAllocations";
                if (preset.Targets.Any(t => t.TroopId.Length > MaxIdLength) || preset.TrainingAllocations.Any(a =>
                    a.SourceTroopId.Length > MaxIdLength || a.TargetTroopId.Length > MaxIdLength)) return "ConfigurationTextTooLong";
            }
            return configuration.ActivePresetId != null && ids.Contains(configuration.ActivePresetId) ? null : "ActivePresetMissing";
        }
    }
}
