using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Library;
using TaleWorlds.Localization;
using TroopCompositionPlanner.Core.Models;
using TroopCompositionPlanner.Core.Persistence;
using TroopCompositionPlanner.Core.Presentation;
using TroopCompositionPlanner.Core.Refresh;
using TroopCompositionPlanner.Game.GameIntegration;

namespace TroopCompositionPlanner.Game.UI
{
    // All callbacks belong to this screen. Closing cancels the draft and finite search jobs.
    public sealed class PresetEditorViewModel : ViewModel
    {
        public PresetEditorViewModel() { Training.ReportError = Error; }
        private CampaignPlannerSession session;
        private PresetEditSession edit;
        private PresetEditingModel model;
        private AllocationValidationOperation commitJob;
        private long commitRevision;
        [DataSourceProperty] public TrainingEditorViewModel Training { get; } = new TrainingEditorViewModel();
        [DataSourceProperty] public bool IsEditable => IsOpen && commitJob == null;
        private CompositionResult context;
        private IEnumerator<CharacterObject> catalogReader;
        private List<TroopSearchEntry> catalog;
        private Dictionary<string, string> names;
        private TroopSearchOperation search;
        private string query = "", status = "", preview = "";
        private int selectedTarget, selectedMatch;
        private bool dirty, searchDirty;
        private double pending;
        private bool deletePending;
        private bool trainingMode;
        [DataSourceProperty] public bool ShowBasic => IsOpen && !trainingMode;
        [DataSourceProperty] public bool ShowTraining => IsOpen && trainingMode;
        [DataSourceProperty] public string TrainingToggleText => PlannerText.Get(trainingMode ? "training_back" : "training_title");
        [DataSourceProperty] public string TrainingPickText => PlannerText.Get("training_pick");
        public void ExecuteTrainingMode() => Guard(() => { if (!IsOpen) return; trainingMode = !trainingMode;
            OnPropertyChanged(nameof(ShowBasic)); OnPropertyChanged(nameof(ShowTraining)); OnPropertyChanged(nameof(TrainingToggleText)); });
        private long lastTick;
        internal Action VisibilityChanged;
        [DataSourceProperty] public bool IsOpen => model != null;
        [DataSourceProperty] public bool CanOpen => session != null && !session.Presets.IsReadOnly && context != null;
        [DataSourceProperty] public string OpenText => PlannerText.Get("editor_open");
        [DataSourceProperty] public string NameLabel => PlannerText.Get("editor_name");
        [DataSourceProperty] public string CapacityLabel => PlannerText.Get("editor_capacity");
        [DataSourceProperty] public string SearchLabel => PlannerText.Get("editor_search");
        [DataSourceProperty] public string RatioLabel => PlannerText.Get("editor_ratio");
        [DataSourceProperty] public string SaveText => PlannerText.Get("editor_save");
        [DataSourceProperty] public string CancelText => PlannerText.Get("editor_cancel");
        [DataSourceProperty] public string NewText => PlannerText.Get("editor_new");
        [DataSourceProperty] public string CopyText => PlannerText.Get("editor_copy");
        [DataSourceProperty] public string DeleteText => PlannerText.Get(deletePending ? "editor_confirm_delete" : "editor_delete");
        [DataSourceProperty] public string NextPresetText => PlannerText.Get("editor_next_preset");
        [DataSourceProperty] public string NextTargetText => PlannerText.Get("editor_next_target");
        [DataSourceProperty] public string RemoveText => PlannerText.Get("editor_remove");
        [DataSourceProperty] public string NextMatchText => PlannerText.Get("editor_next_match");
        [DataSourceProperty] public string AddText => PlannerText.Get("editor_add");
        [DataSourceProperty] public string ModeText => PlannerText.Get(model == null || model.IsAutomatic ? "editor_auto" : "editor_manual");
        [DataSourceProperty] public string StatusText => status;
        [DataSourceProperty] public string PreviewText => preview;
        [DataSourceProperty] public string NameText {
            get => model == null ? "" : new TextObject(model.Name ?? "").ToString();
            set { if (!IsEditable || value == NameText) return; model.Name = value; Changed(); }
        }
        [DataSourceProperty] public string CapacityText {
            get => model?.ManualCapacityText ?? "";
            set { if (!IsEditable || value == CapacityText) return; model.ManualCapacityText = value; Changed(); }
        }
        private EditorTargetInput Target => model != null && model.Targets.Count > 0 ? model.Targets[Math.Min(selectedTarget, model.Targets.Count - 1)] : null;
        [DataSourceProperty] public string RatioText {
            get => Target?.PercentageText ?? "";
            set { if (!IsEditable || Target == null || value == RatioText) return; Target.PercentageText = value; Changed(); }
        }
        [DataSourceProperty] public string QueryText {
            get => query;
            set { if (value == query || !IsEditable) return; query = value ?? ""; search?.Dispose(); search = null;
                searchDirty = true; selectedMatch = 0; pending = 0.2; OnPropertyChanged(nameof(QueryText)); OnPropertyChanged(nameof(MatchText)); }
        }
        [DataSourceProperty] public string TargetText {
            get { if (Target == null) return PlannerText.Get("editor_no_targets"); string name;
                if (names == null || !names.TryGetValue(Target.TroopId, out name))
                    name = PlannerText.Get(catalogReader == null ? "editor_unavailable_troop" : "unknown");
                return PlannerText.Get("editor_target", "NAME", name, "ID", Target.TroopId, "INDEX", selectedTarget + 1, "COUNT", model.Targets.Count); }
        }
        [DataSourceProperty] public string MatchText {
            get {
                if (search == null || !search.IsCompleted) return PlannerText.Get("editor_searching");
                if (search.Results.Count == 0) return PlannerText.Get("editor_no_matches");
                var entry = search.Results[selectedMatch];
                return PlannerText.Get("editor_match", "NAME", entry.Name, "ID", entry.Id, "INDEX", selectedMatch + 1, "COUNT", search.Results.Count);
            }
        }
        internal void Bind(CampaignPlannerSession next)
        { if (ReferenceEquals(session, next)) return; Close(); session = next; context = null; OnPropertyChanged(nameof(CanOpen)); }
        internal void SetContext(CompositionResult result)
        {
            if (ReferenceEquals(context, result)) return;
            bool capacityChanged = context?.Capacity.GameLimit != result?.Capacity.GameLimit || context?.Capacity.HeroCount != result?.Capacity.HeroCount;
            context = result; OnPropertyChanged(nameof(CanOpen)); if (IsOpen && capacityChanged) Changed();
        }
        public void ExecuteOpen() => Guard(() => {
            if (!CanOpen || IsOpen) return;
            edit = session.BeginPresetEdit(); model = new PresetEditingModel(edit, CultureInfo.CurrentCulture);
            catalog = new List<TroopSearchEntry>(); names = new Dictionary<string, string>(StringComparer.Ordinal);
            catalogReader = CharacterObject.All.GetEnumerator();
            query = ""; selectedTarget = selectedMatch = 0; searchDirty = true; dirty = true; pending = 0;
            status = ""; trainingMode = false; RefreshBindings();
            lastTick = Stopwatch.GetTimestamp();
        });
        public void ExecuteCancel() { try { Close(); } catch (Exception exception) { PlannerUiHost.Fail(exception); } }
        public void ExecuteSave() => Guard(() => {
            if (!IsOpen) return; string issue;
            if (!model.TryFlush(out issue)) { Error(issue); return; }
            commitJob = session.BeginPresetCommit(edit, out issue);
            if (commitJob == null) { Error(issue); return; }
            commitRevision = session.Presets.Revision;
            status = PlannerText.Get("training_validating"); Training.SetLocked(true);
            OnPropertyChanged(nameof(StatusText)); OnPropertyChanged(nameof(IsEditable));
        });
        public void ExecutePickTrainingSource() => Guard(() => {
            if (!IsOpen || search == null || !search.IsCompleted || search.Results.Count == 0) return;
            var entry = search.Results[selectedMatch]; Training.SelectSource(entry.Id, entry.Name);
        });
        public void ExecuteMode() => Guard(() => { if (!IsOpen) return; model.IsAutomatic = !model.IsAutomatic; Changed(); OnPropertyChanged(nameof(ModeText)); });
        public void ExecuteNextPreset() => Guard(() => { if (!IsOpen) return; string issue;
            if (!model.TrySelectOffset(1, out issue)) Error(issue); else { selectedTarget = 0; Changed(); RefreshBindings(); } });
        public void ExecuteNew() => Create(false);
        public void ExecuteCopy() => Create(true);
        private void Create(bool copy) => Guard(() => { if (!IsOpen) return; string issue;
            if (!model.TryCreate(PlannerText.Get(copy ? "editor_copy_name" : "editor_new_name"), copy, out issue)) Error(issue);
            else { selectedTarget = 0; Changed(); RefreshBindings(); } });
        public void ExecuteDelete() => Guard(() => { if (!IsOpen) return;
            if (!deletePending) { deletePending = true; OnPropertyChanged(nameof(DeleteText)); return; }
            string issue; if (!model.TryDelete(out issue)) Error(issue);
            else { selectedTarget = 0; Changed(); RefreshBindings(); }
            deletePending = false; OnPropertyChanged(nameof(DeleteText)); });
        public void ExecuteNextTarget() => Guard(() => { if (Target == null) return;
            selectedTarget = (selectedTarget + 1) % model.Targets.Count; Changed(); RefreshBindings(); });
        public void ExecuteRemove() => Guard(() => { if (Target == null) return; model.RemoveTarget(Target.TroopId);
            selectedTarget = 0; Changed(); RefreshBindings(); });
        public void ExecuteNextMatch() => Guard(() => { if (search == null || !search.IsCompleted || search.Results.Count == 0) return;
            selectedMatch = (selectedMatch + 1) % search.Results.Count; OnPropertyChanged(nameof(MatchText)); });
        public void ExecuteAdd() => Guard(() => {
            if (!IsOpen || search == null || !search.IsCompleted || search.Results.Count == 0) return;
            string issue; if (!model.TryAddTarget(search.Results[selectedMatch].Id, out issue)) Error(issue);
            else { selectedTarget = model.Targets.Count - 1; Changed(); RefreshBindings(); }
        });
        private void Changed() { dirty = true; pending = 0.15; deletePending = false; status = ""; OnPropertyChanged(nameof(StatusText)); OnPropertyChanged(nameof(DeleteText)); }
        internal void Tick()
        {
            if (!IsOpen) return;
            if (commitJob != null) {
                TroopCompositionPlanner.Core.Classification.UpgradeTreeAnalyzer currentGraph;
                if (session.Presets.Revision != commitRevision || !session.TryGetTrainingGraph(out currentGraph) || !ReferenceEquals(currentGraph, commitJob.Graph)) {
                    commitJob.Dispose(); commitJob = null; Training.SetLocked(false); Error("AllocationValidationChanged");
                    OnPropertyChanged(nameof(IsEditable)); return;
                }
                commitJob.Advance(new PlannerWorkBudget(256, 0.5));
                if (!commitJob.IsCompleted) return;
                string commitIssue = commitJob.IssueCode;
                if (commitIssue == null && session.TryCommitPresetEdit(edit, commitJob, out commitIssue)) { Close(); return; }
                commitJob.Dispose(); commitJob = null; Training.SetLocked(false); Error(commitIssue);
                OnPropertyChanged(nameof(IsEditable)); return;
            }
            Training.Tick();
            long now = Stopwatch.GetTimestamp();
            double elapsed = (now - lastTick) / (double)Stopwatch.Frequency; lastTick = now;
            pending -= elapsed;
            if (catalogReader != null)
            {
                var budget = new PlannerWorkBudget(128, 0.5);
                while (budget.TrySpend())
                {
                    if (!catalogReader.MoveNext()) { catalogReader.Dispose(); catalogReader = null; OnPropertyChanged(nameof(TargetText)); break; }
                    var troop = catalogReader.Current;
                    if (troop == null || troop.IsHero || string.IsNullOrWhiteSpace(troop.StringId)) continue;
                    if (names.ContainsKey(troop.StringId)) continue;
                    string name = troop.StringId;
                    try { name = troop.Name?.ToString(); }
                    catch (Exception exception) { new PlannerLog().Error("SearchTroopNameFailed", new InvalidOperationException(exception.GetType().Name)); }
                    var entry = new TroopSearchEntry(troop.StringId, name); catalog.Add(entry); names.Add(entry.Id, entry.Name);
                }
            }
            if (pending > 0) return;
            if (searchDirty && catalogReader == null)
            {
                searchDirty = false;
                if (query.Length > 128) { Error("SearchTooLong"); return; }
                search = new TroopSearchOperation(catalog.AsReadOnly(), query);
            }
            if (search != null && !search.IsCompleted)
            { search.Advance(new PlannerWorkBudget(256, 0.5)); if (search.IsCompleted) OnPropertyChanged(nameof(MatchText)); }
            if (!dirty) return;
            dirty = false; string issue; PresetQuotaPreview value;
            if (!model.TryPreview(context?.Capacity.GameLimit ?? -1, context?.Capacity.HeroCount ?? -1, out value, out issue))
            { preview = ""; Error(issue); }
            else
            {
                int quota = 0; if (Target != null) value.Quotas.Targets.TryGetValue(Target.TroopId, out quota);
                preview = PlannerText.Get(value.Capacity.PlannedAboveGameLimit ? "editor_preview_over" : "editor_preview",
                    "HEROES", value.Capacity.HeroCount, "CAPACITY", value.Capacity.SoldierCapacity,
                    "FREE", value.Quotas.FreeSlots, "PERCENT", value.Quotas.FreePercentage, "ASSIGNED", 100 - value.Quotas.FreePercentage, "QUOTA", quota);
            }
            OnPropertyChanged(nameof(PreviewText));
        }
        private void Error(string issue) { status = PlannerText.EditorError(issue); OnPropertyChanged(nameof(StatusText)); }
        private void RefreshBindings()
        { Training.Configure(session, model, Target?.TroopId); foreach (string property in new[] { nameof(IsOpen), nameof(IsEditable), nameof(ShowBasic), nameof(ShowTraining), nameof(TrainingToggleText), nameof(NameText), nameof(CapacityText), nameof(RatioText), nameof(QueryText), nameof(TargetText), nameof(MatchText), nameof(ModeText), nameof(StatusText), nameof(PreviewText) }) OnPropertyChanged(property); VisibilityChanged?.Invoke(); }
        private void Close()
        {
            commitJob?.Dispose(); commitJob = null; Training.Clear(); model?.Cancel(); model = null; edit = null; search?.Dispose(); search = null;
            catalogReader?.Dispose(); catalogReader = null; catalog = null; names = null; deletePending = false;
            status = preview = ""; RefreshBindings(); OnPropertyChanged(nameof(CanOpen));
        }
        private void Guard(Action action) { try { if (commitJob == null) action(); } catch (Exception exception) { PlannerUiHost.Fail(exception); } }
        public override void OnFinalize() { try { Close(); Training.OnFinalize(); session = null; context = null; VisibilityChanged = null; } finally { base.OnFinalize(); } }
    }
}
