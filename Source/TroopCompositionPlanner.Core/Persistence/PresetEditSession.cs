using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using TroopCompositionPlanner.Core.Models;

namespace TroopCompositionPlanner.Core.Persistence
{
    // UI edits a private list of immutable presets. No live coordinator, rosters or I/O here.
    public sealed class PresetEditSession
    {
        private readonly List<CompositionPreset> presets;
        internal Guid Owner { get; }
        internal long BaseRevision { get; }
        public bool IsClosed { get; private set; }
        public ReadOnlyCollection<CompositionPreset> Presets { get; }
        public string ActivePresetId { get; private set; }
        internal PresetEditSession(Guid owner, long revision, PlannerConfiguration configuration)
        {
            Owner = owner; BaseRevision = revision; presets = configuration.Presets.ToList();
            Presets = presets.AsReadOnly(); ActivePresetId = configuration.ActivePresetId;
        }
        private int Position(string id)
        {
            if (IsClosed) throw new InvalidOperationException("EditSessionClosed");
            int index = presets.FindIndex(p => string.Equals(p.Id, id, StringComparison.Ordinal));
            if (index < 0) throw new ArgumentException("PresetNotFound", nameof(id));
            return index;
        }
        public string Create(string name)
        {
            if (IsClosed) throw new InvalidOperationException("EditSessionClosed");
            if (presets.Count >= ConfigurationValidator.MaxPresets) throw new InvalidOperationException("TooManyPresets");
            string id = Guid.NewGuid().ToString("N");
            presets.Add(new CompositionPreset(id, name, new TroopTarget[0])); return id;
        }
        public string Duplicate(string id, string name)
        {
            var source = presets[Position(id)]; string next = Create(name);
            Replace(new CompositionPreset(next, name, source.Targets, source.CapacityMode, source.ManualCapacity, source.TrainingAllocations));
            return next;
        }
        public void Rename(string id, string name)
        {
            int position = Position(id); var preset = presets[position];
            presets[position] = new CompositionPreset(preset.Id, name, preset.Targets, preset.CapacityMode, preset.ManualCapacity, preset.TrainingAllocations);
        }
        // Invalid intermediate ratios remain editable; repository commit validates the whole book atomically.
        public void Replace(CompositionPreset preset)
        { if (preset == null) throw new ArgumentNullException(nameof(preset)); presets[Position(preset.Id)] = preset; }
        public void Delete(string id)
        {
            int position = Position(id);
            if (presets.Count == 1) throw new InvalidOperationException("LastPresetRequired");
            presets.RemoveAt(position);
            if (string.Equals(ActivePresetId, id, StringComparison.Ordinal)) ActivePresetId = presets[Math.Min(position, presets.Count - 1)].Id;
        }
        public void SetActive(string id) { Position(id); ActivePresetId = id; }
        internal PlannerConfiguration Snapshot() => new PlannerConfiguration(presets, ActivePresetId);
        internal void Close() { IsClosed = true; }
        public void Cancel() { Close(); }
    }
}
