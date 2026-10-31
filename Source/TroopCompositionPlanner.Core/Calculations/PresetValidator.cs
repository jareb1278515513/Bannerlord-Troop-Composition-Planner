using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Numerics;
using TroopCompositionPlanner.Core.Models;

namespace TroopCompositionPlanner.Core.Calculations
{
    public sealed class ValidationIssue
    {
        public string Code { get; }
        public string SubjectId { get; }
        public ValidationIssue(string code, string subjectId = null)
        {
            Code = code;
            SubjectId = subjectId;
        }
    }

    public static class PresetValidator
    {
        public static ReadOnlyCollection<ValidationIssue> Validate(CompositionPreset preset)
        {
            var issues = new List<ValidationIssue>();
            if (preset == null)
            {
                issues.Add(new ValidationIssue("PresetRequired"));
                return issues.AsReadOnly();
            }
            if (string.IsNullOrWhiteSpace(preset.Id)) issues.Add(new ValidationIssue("PresetIdRequired"));
            if (string.IsNullOrWhiteSpace(preset.Name)) issues.Add(new ValidationIssue("PresetNameRequired"));
            if (!Enum.IsDefined(typeof(CapacityMode), preset.CapacityMode))
                issues.Add(new ValidationIssue("InvalidCapacityMode"));
            if (preset.ManualCapacity < 0) issues.Add(new ValidationIssue("NegativeManualCapacity"));
            var ids = new HashSet<string>(StringComparer.Ordinal);
            BigInteger total = BigInteger.Zero;
            BigInteger maximum = 100 * BigInteger.Pow(10, 28);
            bool exceeded = false;
            foreach (var target in preset.Targets)
            {
                if (target == null) { issues.Add(new ValidationIssue("NullTarget")); continue; }
                if (string.IsNullOrWhiteSpace(target.TroopId))
                    issues.Add(new ValidationIssue("TroopIdRequired"));
                else if (!ids.Add(target.TroopId))
                    issues.Add(new ValidationIssue("DuplicateTarget", target.TroopId));
                if (target.Percentage < 0 || target.Percentage > 100)
                    issues.Add(new ValidationIssue("InvalidPercentage", target.TroopId));
                else if (!exceeded)
                {
                    total += IntegerApportionment.ToScaledInteger(target.Percentage, 28);
                    exceeded = total > maximum;
                }
            }
            if (exceeded) issues.Add(new ValidationIssue("PercentageTotalExceeded"));
            var pairs = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
            foreach (var allocation in preset.TrainingAllocations)
            {
                if (allocation == null) { issues.Add(new ValidationIssue("NullAllocation")); continue; }
                if (string.IsNullOrWhiteSpace(allocation.SourceTroopId) ||
                    string.IsNullOrWhiteSpace(allocation.TargetTroopId))
                    issues.Add(new ValidationIssue("AllocationIdRequired"));
                else
                {
                    HashSet<string> targets;
                    if (!pairs.TryGetValue(allocation.SourceTroopId, out targets))
                    {
                        targets = new HashSet<string>(StringComparer.Ordinal);
                        pairs.Add(allocation.SourceTroopId, targets);
                    }
                    if (!targets.Add(allocation.TargetTroopId))
                        issues.Add(new ValidationIssue("DuplicateAllocation", allocation.SourceTroopId));
                }
                if (allocation.Count < 0) issues.Add(new ValidationIssue("NegativeAllocation", allocation.SourceTroopId));
            }
            return issues.AsReadOnly();
        }

        internal static void RequireValid(CompositionPreset preset)
        {
            var issues = Validate(preset);
            if (issues.Count > 0) throw new ArgumentException("Invalid preset: " + issues[0].Code, nameof(preset));
        }
    }
}
