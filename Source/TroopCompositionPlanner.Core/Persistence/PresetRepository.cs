using System;
using System.Collections.Generic;
using System.Linq;
using TroopCompositionPlanner.Core.Calculations;
using TroopCompositionPlanner.Core.Models;

namespace TroopCompositionPlanner.Core.Persistence
{
    // Owned by one campaign session. No file paths, game objects or global save-name map.
    public sealed class PresetRepository : IDisposable
    {
        private readonly Guid owner = Guid.NewGuid();
        private bool disposed;
        private bool needsEncoding;
        private string payload;
        public PlannerConfiguration Configuration { get; private set; }
        public long Revision { get; private set; }
        public string IssueCode { get; private set; }
        public bool IsReadOnly => disposed || IssueCode != null;
        public PresetRepository() { Load(null); }

        public void Load(string source)
        {
            RequireAlive();
            PlannerConfiguration next; string issue;
            if (source == null) { next = PlannerConfiguration.CreateDefault(); issue = null; }
            else if (!ConfigurationCodec.TryDecode(source, out next, out issue)) next = PlannerConfiguration.CreateDefault();
            string encoded = source;
            if (source == null && !ConfigurationCodec.TryEncode(next, out encoded, out issue)) throw new InvalidOperationException(issue);
            Configuration = next; payload = encoded; needsEncoding = false; IssueCode = issue; Revision++;
        }

        // Adapter exceptions have no trustworthy source to preserve. Forbid overwriting that save key.
        public void MarkLoadFailed()
        { RequireAlive(); Configuration = PlannerConfiguration.CreateDefault(); payload = null; needsEncoding = false; IssueCode = "ConfigurationLoadFailed"; Revision++; }

        public void MarkCaptureFailed()
        { RequireAlive(); payload = null; needsEncoding = false; IssueCode = "ConfigurationCaptureFailed"; Revision++; }

        public PresetEditSession BeginEdit()
        { RequireAlive(); if (IsReadOnly) throw new InvalidOperationException(IssueCode); return new PresetEditSession(owner, Revision, Configuration); }

        public bool TryCommit(PresetEditSession edit, out string issue)
        {
            issue = disposed ? "RepositoryDisposed" : IsReadOnly ? IssueCode : edit == null ? "EditSessionRequired" :
                edit.Owner != owner ? "ForeignEditSession" : edit.IsClosed ? "EditSessionClosed" :
                edit.BaseRevision != Revision ? "StaleEditSession" : null;
            if (issue != null) return false;
            var next = edit.Snapshot(); string encoded;
            if (!ConfigurationCodec.TryEncode(next, out encoded, out issue)) return false;
            Configuration = next; payload = encoded; needsEncoding = false; Revision++; edit.Close(); return true;
        }

        public bool TryGetSavePayload(out string value)
        {
            value = null;
            if (disposed) return false;
            if (needsEncoding)
            {
                string encoded, issue;
                if (!ConfigurationCodec.TryEncode(Configuration, out encoded, out issue)) { MarkCaptureFailed(); return false; }
                payload = encoded; needsEncoding = false;
            }
            value = payload; return payload != null;
        }

        // Only permanent real-roster shrinkage may enter here. Temporary UI previews never call it.
        // The session checks reference equality first, so stable ticks never enumerate configurations.
        public bool TryCaptureConfirmedPreset(CompositionPreset runtime, out string issue)
        {
            issue = disposed ? "RepositoryDisposed" : IsReadOnly ? IssueCode : null;
            if (issue != null) return false;
            var current = Configuration.ActivePreset;
            if (ReferenceEquals(current, runtime)) return true;
            var validation = PresetValidator.Validate(runtime);
            if (validation.Count > 0) { issue = validation[0].Code; return false; }
            if (runtime == null || runtime.Id != current.Id || runtime.Name != current.Name ||
                runtime.CapacityMode != current.CapacityMode || runtime.ManualCapacity != current.ManualCapacity ||
                runtime.Targets.Count != current.Targets.Count || current.Targets.Where((t, i) =>
                    t.TroopId != runtime.Targets[i].TroopId || t.Percentage != runtime.Targets[i].Percentage).Any())
            { issue = "RuntimePresetMismatch"; return false; }
            var counts = new Dictionary<string, Dictionary<string, int>>(StringComparer.Ordinal);
            foreach (var a in current.TrainingAllocations)
            {
                Dictionary<string, int> targets;
                if (!counts.TryGetValue(a.SourceTroopId, out targets)) counts.Add(a.SourceTroopId, targets = new Dictionary<string, int>(StringComparer.Ordinal));
                targets.Add(a.TargetTroopId, a.Count);
            }
            foreach (var a in runtime.TrainingAllocations)
            {
                Dictionary<string, int> targets; int old;
                if (a == null || !counts.TryGetValue(a.SourceTroopId, out targets) || !targets.TryGetValue(a.TargetTroopId, out old) || a.Count > old)
                { issue = "RuntimeAllocationIncrease"; return false; }
            }
            if (current.TrainingAllocations.Count == runtime.TrainingAllocations.Count &&
                current.TrainingAllocations.Select((a, i) => a.SourceTroopId == runtime.TrainingAllocations[i].SourceTroopId &&
                    a.TargetTroopId == runtime.TrainingAllocations[i].TargetTroopId && a.Count == runtime.TrainingAllocations[i].Count).All(equal => equal)) return true;
            var next = new PlannerConfiguration(Configuration.Presets.Select(p => p.Id == current.Id ? runtime : p), Configuration.ActivePresetId);
            // Same validated text/settings and only a subset of non-increasing counts. Encoding is
            // deferred until save; roster events never serialize the entire preset book on a tick.
            Configuration = next; needsEncoding = true; Revision++; return true;
        }

        private void RequireAlive() { if (disposed) throw new ObjectDisposedException(nameof(PresetRepository)); }
        public void Dispose()
        { if (disposed) return; disposed = true; Configuration = null; payload = null; needsEncoding = false; Revision++; }
    }
}
