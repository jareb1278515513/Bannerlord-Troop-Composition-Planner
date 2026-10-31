using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using TroopCompositionPlanner.Core.Calculations;
using TroopCompositionPlanner.Core.Models;
using TroopCompositionPlanner.Core.Persistence;

namespace TroopCompositionPlanner.Core.Presentation
{
    public sealed class EditorTargetInput
    {
        public string TroopId { get; }
        public string PercentageText { get; set; }
        internal EditorTargetInput(string id, string text) { TroopId = id; PercentageText = text; }
    }

    public sealed class PresetQuotaPreview
    {
        public CapacityResult Capacity { get; }
        public QuotaResult Quotas { get; }
        internal PresetQuotaPreview(CapacityResult capacity, QuotaResult quotas) { Capacity = capacity; Quotas = quotas; }
    }

    public sealed class EditorAllocationInput
    {
        public string SourceId { get; }
        public string TargetId { get; }
        public string CountText { get; set; }
        internal EditorAllocationInput(string source, string target, string count) { SourceId = source; TargetId = target; CountText = count; }
    }

    // Raw input stays in this private editor, including incomplete/invalid typed numbers.
    // Preview uses quota math only: no graph, roster reads, classifier or live repository writes.
    public sealed class PresetEditingModel
    {
        private readonly PresetEditSession edit;
        private readonly CultureInfo culture;
        private readonly List<EditorTargetInput> targets = new List<EditorTargetInput>();
        private readonly List<EditorAllocationInput> allocations = new List<EditorAllocationInput>();
        public ReadOnlyCollection<EditorAllocationInput> Allocations { get; }
        public long TargetRevision { get; private set; }
        public ReadOnlyCollection<EditorTargetInput> Targets { get; }
        public string Name { get; set; }
        public bool IsAutomatic { get; set; }
        public string ManualCapacityText { get; set; }
        public string SelectedPresetId => edit.ActivePresetId;
        public int PresetCount => edit.Presets.Count;
        public bool IsClosed => edit.IsClosed;
        public PresetEditingModel(PresetEditSession edit, CultureInfo culture)
        {
            this.edit = edit ?? throw new ArgumentNullException(nameof(edit));
            this.culture = culture ?? throw new ArgumentNullException(nameof(culture));
            Targets = targets.AsReadOnly(); Allocations = allocations.AsReadOnly(); ReadSelected();
        }
        private void ReadSelected()
        {
            var preset = edit.Presets.First(p => p.Id == edit.ActivePresetId);
            Name = preset.Name; IsAutomatic = preset.CapacityMode == CapacityMode.Automatic;
            ManualCapacityText = preset.ManualCapacity.ToString(CultureInfo.InvariantCulture);
            allocations.Clear();
            foreach (var a in preset.TrainingAllocations) allocations.Add(new EditorAllocationInput(a.SourceTroopId, a.TargetTroopId, a.Count.ToString(CultureInfo.InvariantCulture)));
            targets.Clear(); TargetRevision++;
            foreach (var target in preset.Targets) targets.Add(new EditorTargetInput(target.TroopId, target.Percentage.ToString(culture)));
        }
        public bool TryAddTarget(string id, out string issue)
        {
            issue = IsClosed ? "EditSessionClosed" : string.IsNullOrWhiteSpace(id) ? "TroopIdRequired" :
                id.Length > ConfigurationValidator.MaxIdLength ? "ConfigurationTextTooLong" :
                targets.Any(t => t.TroopId == id) ? "DuplicateTarget" :
                targets.Count >= ConfigurationValidator.MaxTargetsPerPreset ? "TooManyTargets" : null;
            if (issue != null) return false;
            targets.Add(new EditorTargetInput(id, "0")); TargetRevision++; return true;
        }
        public bool RemoveTarget(string id)
        {
            if (IsClosed) return false;
            int position = targets.FindIndex(t => t.TroopId == id);
            if (position < 0) return false;
            targets.RemoveAt(position);
            allocations.RemoveAll(a => a.TargetId == id); TargetRevision++; return true;
        }
        public string GetAllocationText(string source, string target) => allocations.FirstOrDefault(a => a.SourceId == source && a.TargetId == target)?.CountText ?? "0";
        public bool TrySetAllocationText(string source, string target, string text, out string issue)
        {
            issue = IsClosed ? "EditSessionClosed" : string.IsNullOrWhiteSpace(source) || source.Length > ConfigurationValidator.MaxIdLength ? "AllocationIdRequired" :
                !targets.Any(t => t.TroopId == target) ? "AllocationDirectionUnavailable" : null;
            if (issue != null) return false;
            var input = allocations.FirstOrDefault(a => a.SourceId == source && a.TargetId == target);
            if (input == null) {
                if (allocations.Count >= ConfigurationValidator.MaxAllocationsPerPreset) { issue = "TooManyAllocations"; return false; }
                allocations.Add(new EditorAllocationInput(source, target, text));
            } else input.CountText = text;
            return true;
        }
        public void ClearAllocations() { if (!IsClosed) allocations.Clear(); }
        public bool TryBuildPreset(out CompositionPreset preset, out string issue)
        {
            preset = null; issue = IsClosed ? "EditSessionClosed" : null;
            if (issue != null) return false;
            if (Name == null || Name.Length > ConfigurationValidator.MaxNameLength) { issue = "ConfigurationTextTooLong"; return false; }
            int capacity;
            if (ManualCapacityText == null || ManualCapacityText.Length > 10 ||
                !int.TryParse(ManualCapacityText, NumberStyles.None, CultureInfo.InvariantCulture, out capacity))
            { issue = "InvalidCapacityText"; return false; }
            var values = new List<TroopTarget>(targets.Count);
            foreach (var target in targets)
            {
                decimal value;
                if (!TryPercentage(target.PercentageText, culture, out value)) { issue = "InvalidPercentageText"; return false; }
                values.Add(new TroopTarget(target.TroopId, value));
            }
            var directions = new List<TrainingAllocation>();
            foreach (var a in allocations) {
                int count;
                if (a.CountText == null || a.CountText.Length > 10 || !int.TryParse(a.CountText, NumberStyles.None, CultureInfo.InvariantCulture, out count))
                { issue = "InvalidAllocationText"; return false; }
                if (count > 0) directions.Add(new TrainingAllocation(a.SourceId, a.TargetId, count));
            }
            var candidate = new CompositionPreset(SelectedPresetId, Name, values,
                IsAutomatic ? CapacityMode.Automatic : CapacityMode.Manual, capacity, directions);
            var issues = PresetValidator.Validate(candidate);
            if (issues.Count != 0) { issue = issues[0].Code; return false; }
            preset = candidate; return true;
        }
        public bool TryPreview(int gameLimit, int heroes, out PresetQuotaPreview preview, out string issue)
        {
            preview = null; CompositionPreset preset;
            if (!TryBuildPreset(out preset, out issue)) return false;
            if (gameLimit < 0 || heroes < 0) { issue = "CapacityUnavailable"; return false; }
            var capacity = CapacityCalculator.Calculate(preset.CapacityMode, gameLimit, heroes, preset.ManualCapacity);
            preview = new PresetQuotaPreview(capacity, QuotaCalculator.Calculate(preset, capacity.SoldierCapacity)); return true;
        }
        public bool TryFlush(out string issue)
        {
            CompositionPreset preset;
            if (!TryBuildPreset(out preset, out issue)) return false;
            edit.Replace(preset); return true;
        }
        public bool TrySelectOffset(int offset, out string issue)
        {
            if (!TryFlush(out issue)) return false;
            int position = edit.Presets.ToList().FindIndex(p => p.Id == SelectedPresetId);
            int next = (position + Math.Sign(offset) + edit.Presets.Count) % edit.Presets.Count;
            edit.SetActive(edit.Presets[next].Id); ReadSelected(); return true;
        }
        public bool TrySelect(string id, out string issue)
        {
            issue = IsClosed ? "EditSessionClosed" : !edit.Presets.Any(p => p.Id == id) ? "PresetNotFound" : null;
            if (issue != null || !TryFlush(out issue)) return false;
            edit.SetActive(id); ReadSelected(); return true;
        }
        public bool TryCreate(string name, bool duplicate, out string issue)
        {
            if (!TryFlush(out issue)) return false;
            if (PresetCount >= ConfigurationValidator.MaxPresets) { issue = "TooManyPresets"; return false; }
            string id = duplicate ? edit.Duplicate(SelectedPresetId, name) : edit.Create(name);
            edit.SetActive(id); ReadSelected(); return true;
        }
        public bool TryDelete(out string issue)
        {
            issue = IsClosed ? "EditSessionClosed" : PresetCount == 1 ? "LastPresetRequired" : null;
            if (issue != null) return false;
            edit.Delete(SelectedPresetId); ReadSelected(); return true;
        }
        public void Cancel() { edit.Cancel(); }

        public static bool TryPercentage(string text, CultureInfo culture, out decimal value)
        {
            value = 0;
            if (text == null || culture == null || text.Length == 0 || text.Length > 32) return false;
            string normalized = text.Replace(culture.NumberFormat.NumberDecimalSeparator, ".");
            foreach (char c in normalized) if ((c < '0' || c > '9') && c != '.') return false;
            if (!decimal.TryParse(normalized, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out value)) return false;
            // decimal.TryParse rounds excess precision; reject that loss rather than silently change a ratio.
            return Canonical(normalized) == Canonical(value.ToString(CultureInfo.InvariantCulture));
        }
        private static string Canonical(string text)
        {
            if (text.IndexOf('.') >= 0) text = text.TrimEnd('0').TrimEnd('.');
            text = text.TrimStart('0'); return text.Length == 0 ? "0" : text;
        }
    }
}
