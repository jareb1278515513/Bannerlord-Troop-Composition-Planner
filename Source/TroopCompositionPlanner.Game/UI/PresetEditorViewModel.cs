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
        private ConfigurationScreen page;
        private readonly EditorPageWindow targetWindow = new EditorPageWindow(), searchWindow = new EditorPageWindow();
        private readonly EditorPageWindow presetWindow = new EditorPageWindow();
        private bool presetListOpen;
        private PresetQuotaPreview latestPreview;
        private bool dropdownOpen = true;
        private string pageError = "";
        [DataSourceProperty] public string PageErrorText => pageError;
        internal void ReportPageFailure() { Close(); pageError = PlannerText.Get("page_open_failed"); OnPropertyChanged(nameof(PageErrorText)); }
        [DataSourceProperty] public MBBindingList<ConfigurationTargetRow> TargetRows { get; } = new MBBindingList<ConfigurationTargetRow>();
        [DataSourceProperty] public MBBindingList<ConfigurationSearchRow> SearchRows { get; } = new MBBindingList<ConfigurationSearchRow>();
        [DataSourceProperty] public MBBindingList<ConfigurationPresetRow> PresetRows { get; } = new MBBindingList<ConfigurationPresetRow>();
        [DataSourceProperty] public bool IsPresetListOpen => IsOpen && presetListOpen;
        [DataSourceProperty] public string SelectPresetText => PlannerText.Get("page_select_preset");
        [DataSourceProperty] public string PresetPageText => PlannerText.Get("page_preset_number", "PAGE", presetWindow.PageCount == 0 ? 0 : presetWindow.PageIndex + 1, "PAGES", presetWindow.PageCount);
        [DataSourceProperty] public bool CanPreviousPreset => IsEditable && presetWindow.CanPrevious;
        [DataSourceProperty] public bool CanNextPreset => IsEditable && presetWindow.CanNext;
        public void ExecutePresetList() => Guard(() => { if (!IsOpen) return; presetListOpen = !presetListOpen; BuildPresetRows(); });
        public void ExecuteClosePresetList() => Guard(() => { presetListOpen = false; BuildPresetRows(); });
        public void ExecutePreviousPresetPage() => Guard(() => { if (presetWindow.Move(-1)) BuildPresetRows(); });
        public void ExecuteNextPresetPage() => Guard(() => { if (presetWindow.Move(1)) BuildPresetRows(); });
        internal void SelectPreset(string id) => Guard(() => {
            if (!IsOpen || !presetListOpen) return; string issue;
            if (!model.TrySelect(id, out issue)) { Error(issue); return; }
            presetListOpen = false; selectedTarget = 0; trainingMode = false; targetWindow.SetCount(0, true);
            Changed(); RefreshBindings();
        });
        private void BuildPresetRows()
        {
            foreach (var row in PresetRows) row.OnFinalize(); PresetRows.Clear();
            presetWindow.SetCount(edit?.Presets.Count ?? 0);
            if (IsPresetListOpen) for (int i = 0; i < presetWindow.VisibleCount; i++) {
                var preset = edit.Presets[presetWindow.Start + i]; bool selected = preset.Id == model.SelectedPresetId;
                string name = new TextObject((selected ? model.Name : preset.Name) ?? "").ToString();
                PresetRows.Add(new ConfigurationPresetRow(this, preset.Id, selected ? PlannerText.Get("page_current_preset", "NAME", name) : name));
            }
            foreach (string property in new[] { nameof(IsPresetListOpen), nameof(PresetPageText), nameof(CanPreviousPreset), nameof(CanNextPreset) }) OnPropertyChanged(property);
        }
        [DataSourceProperty] public bool IsDropdownOpen => IsOpen && dropdownOpen;
        [DataSourceProperty] public string PageTitle => PlannerText.Get("page_title");
        [DataSourceProperty] public string HelpText => PlannerText.Get("page_help");
        [DataSourceProperty] public string TargetsTitle => PlannerText.Get("page_targets");
        [DataSourceProperty] public string DropdownText => PlannerText.Get("page_dropdown");
        [DataSourceProperty] public string PreviousText => PlannerText.Get("target_previous");
        [DataSourceProperty] public string NextText => PlannerText.Get("target_next");
        [DataSourceProperty] public string TargetPageText => PageText(targetWindow);
        [DataSourceProperty] public string SearchPageText => search == null || !search.IsCompleted ? PlannerText.Get("editor_searching") : PageText(searchWindow);
        [DataSourceProperty] public bool CanPreviousTarget => IsEditable && targetWindow.CanPrevious;
        [DataSourceProperty] public bool CanNextTarget => IsEditable && targetWindow.CanNext;
        [DataSourceProperty] public bool CanPreviousSearch => IsEditable && searchWindow.CanPrevious;
        [DataSourceProperty] public bool CanNextSearch => IsEditable && searchWindow.CanNext;
        private static string PageText(EditorPageWindow window) => PlannerText.Get("page_number", "PAGE", window.PageCount == 0 ? 0 : window.PageIndex + 1, "PAGES", window.PageCount, "COUNT", window.Count);
        public void ExecuteDropdown() => Guard(() => { dropdownOpen = !dropdownOpen; OnPropertyChanged(nameof(IsDropdownOpen)); });
        public void ExecutePreviousTargetPage() => Guard(() => { if (targetWindow.Move(-1)) BuildTargetRows(); });
        public void ExecuteNextTargetPage() => Guard(() => { if (targetWindow.Move(1)) BuildTargetRows(); });
        public void ExecutePreviousSearchPage() => Guard(() => { if (searchWindow.Move(-1)) BuildSearchRows(); });
        public void ExecuteNextSearchPage() => Guard(() => { if (searchWindow.Move(1)) BuildSearchRows(); });
        internal string DisplayTroop(string id) { string name; return names != null && names.TryGetValue(id, out name) ? name : id; }
        internal string DisplayQuota(string id) { int value; return latestPreview != null && latestPreview.Quotas.Targets.TryGetValue(id, out value) ? value.ToString(CultureInfo.CurrentCulture) : "—"; }
        internal void EditRatio(EditorTargetInput input, string value) => Guard(() => { if (IsOpen && model.Targets.Contains(input)) { input.PercentageText = value; Changed(); } });
        internal void RemoveRow(EditorTargetInput input) => Guard(() => { if (!IsOpen) return; model.RemoveTarget(input.TroopId); selectedTarget = 0; Changed(); RefreshBindings(); });
        internal void TrainRow(EditorTargetInput input) => Guard(() => { if (!IsOpen) return;
            for (int i = 0; i < model.Targets.Count; i++) if (ReferenceEquals(model.Targets[i], input)) { selectedTarget = i; break; }
            trainingMode = true; Changed(); RefreshBindings(); });
        internal bool CanSelectResult(string id) => IsEditable && (trainingMode || !model.Targets.Any(t => t.TroopId == id));
        internal void SelectResult(int index) => Guard(() => {
            if (!IsOpen || search == null || !search.IsCompleted || index < 0 || index >= search.Results.Count || !CanSelectResult(search.Results[index].Id)) return;
            selectedMatch = index;
            if (trainingMode) ExecutePickTrainingSource(); else ExecuteAdd();
            foreach (var row in SearchRows) row.Refresh();
        });
        private void BuildTargetRows()
        {
            foreach (var row in TargetRows) row.OnFinalize(); TargetRows.Clear();
            targetWindow.SetCount(model?.Targets.Count ?? 0);
            for (int i = 0; i < targetWindow.VisibleCount; i++) TargetRows.Add(new ConfigurationTargetRow(this, model.Targets[targetWindow.Start + i]));
            NotifyPages();
        }
        private void BuildSearchRows()
        {
            foreach (var row in SearchRows) row.OnFinalize(); SearchRows.Clear();
            searchWindow.SetCount(search != null && search.IsCompleted ? search.Results.Count : 0);
            for (int i = 0; i < searchWindow.VisibleCount; i++) { int index = searchWindow.Start + i; SearchRows.Add(new ConfigurationSearchRow(this, search.Results[index], index)); }
            NotifyPages();
        }
        private void NotifyPages()
        { foreach (string property in new[] { nameof(TargetPageText), nameof(SearchPageText), nameof(CanPreviousTarget), nameof(CanNextTarget), nameof(CanPreviousSearch), nameof(CanNextSearch), nameof(IsDropdownOpen) }) OnPropertyChanged(property); }
        [DataSourceProperty] public TrainingEditorViewModel Training { get; } = new TrainingEditorViewModel();
        [DataSourceProperty] public bool IsEditable => IsOpen && commitJob == null;
        [DataSourceProperty] public bool IsManualCapacityEditable => IsEditable && !model.IsAutomatic;
        [DataSourceProperty] public string QuotaHeader => PlannerText.Get("page_quota");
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
        [DataSourceProperty] public string TrainingToggleText => PlannerText.Get(trainingMode ? "training_back" : "page_training_settings");
        [DataSourceProperty] public string TrainingPickText => PlannerText.Get("training_pick");
        public void ExecuteTrainingMode() => Guard(() => { if (!IsOpen) return; trainingMode = !trainingMode;
            foreach (var row in SearchRows) row.Refresh();
            OnPropertyChanged(nameof(ShowBasic)); OnPropertyChanged(nameof(ShowTraining)); OnPropertyChanged(nameof(TrainingToggleText)); });
        private long lastTick;
        internal Action VisibilityChanged;
        [DataSourceProperty] public bool IsOpen => model != null;
        [DataSourceProperty] public bool CanOpen => session != null && !session.Presets.IsReadOnly && context != null;
        [DataSourceProperty] public string OpenText => PlannerText.Get("editor_open");
        [DataSourceProperty] public string NameLabel => PlannerText.Get("editor_name");
        [DataSourceProperty] public string CapacityLabel => PlannerText.Get("editor_capacity");
        [DataSourceProperty] public string SearchLabel => PlannerText.Get("editor_search");
        [DataSourceProperty] public string SearchPlaceholderText => PlannerText.Get("editor_search_placeholder");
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
                searchDirty = true; selectedMatch = 0; pending = 0.2; dropdownOpen = true; searchWindow.SetCount(0, true); BuildSearchRows(); OnPropertyChanged(nameof(QueryText)); OnPropertyChanged(nameof(MatchText)); }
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
            pageError = ""; OnPropertyChanged(nameof(PageErrorText));
            page = ConfigurationLayerHost.RequestOpen(this);
            if (page == null) ReportPageFailure();
        });
        public void ExecuteCancel() { try { Close(); } catch (Exception exception) { PlannerUiHost.Fail(exception); } }
        public void ExecuteSave() => Guard(() => {
            if (!IsOpen) return; string issue;
            if (!model.TryFlush(out issue)) { Error(issue); return; }
            commitJob = session.BeginPresetCommit(edit, out issue);
            if (commitJob == null) { Error(issue); return; }
            commitRevision = session.Presets.Revision;
            status = PlannerText.Get("training_validating"); Training.SetLocked(true);
            RefreshRowState();
            OnPropertyChanged(nameof(StatusText)); OnPropertyChanged(nameof(IsEditable));
        });
        public void ExecutePickTrainingSource() => Guard(() => {
            if (!IsOpen || search == null || !search.IsCompleted || search.Results.Count == 0) return;
            var entry = search.Results[selectedMatch]; Training.SelectSource(entry.Id, entry.Name);
        });
        public void ExecuteMode() => Guard(() => { if (!IsOpen) return; model.IsAutomatic = !model.IsAutomatic; Changed(); OnPropertyChanged(nameof(ModeText)); OnPropertyChanged(nameof(IsManualCapacityEditable)); });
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
                    OnPropertyChanged(nameof(IsEditable)); RefreshRowState(); return;
                }
                commitJob.Advance(new PlannerWorkBudget(256, 0.5));
                if (!commitJob.IsCompleted) return;
                string commitIssue = commitJob.IssueCode;
                if (commitIssue == null && session.TryCommitPresetEdit(edit, commitJob, out commitIssue)) { Close(); return; }
                commitJob.Dispose(); commitJob = null; Training.SetLocked(false); Error(commitIssue);
                OnPropertyChanged(nameof(IsEditable)); RefreshRowState(); return;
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
                    if (!catalogReader.MoveNext()) { catalogReader.Dispose(); catalogReader = null; OnPropertyChanged(nameof(TargetText)); foreach (var row in TargetRows) row.Refresh(); break; }
                    var troop = catalogReader.Current;
                    if (!IsSelectableSoldier(troop) || string.IsNullOrWhiteSpace(troop.StringId)) continue;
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
            { search.Advance(new PlannerWorkBudget(256, 0.5)); if (search.IsCompleted) { BuildSearchRows(); OnPropertyChanged(nameof(MatchText)); } }
            if (!dirty) return;
            dirty = false; string issue; PresetQuotaPreview value;
            if (!model.TryPreview(context?.Capacity.GameLimit ?? -1, context?.Capacity.HeroCount ?? -1, out value, out issue))
            { latestPreview = null; preview = ""; Error(issue); }
            else
            {
                latestPreview = value;
                int quota = 0; if (Target != null) value.Quotas.Targets.TryGetValue(Target.TroopId, out quota);
                preview = PlannerText.Get(value.Capacity.PlannedAboveGameLimit ? "editor_preview_over" : "editor_preview",
                    "HEROES", value.Capacity.HeroCount, "CAPACITY", value.Capacity.SoldierCapacity,
                    "FREE", value.Quotas.FreeSlots, "PERCENT", value.Quotas.FreePercentage, "ASSIGNED", 100 - value.Quotas.FreePercentage, "QUOTA", quota);
            }
            OnPropertyChanged(nameof(PreviewText));
            foreach (var row in TargetRows) row.Refresh();
        }
        private static bool IsSelectableSoldier(CharacterObject troop)
        {
            if (troop == null || troop.IsHero || troop.IsTemplate || troop.IsChildTemplate) return false;
            // Native IsSoldier only recognizes an occupation containing "soldier".
            // Keep recruitable military occupations too, without admitting scene guards/civilians.
            return troop.IsSoldier || troop.Occupation == Occupation.Mercenary
                || troop.Occupation == Occupation.Bandit || troop.Occupation == Occupation.CaravanGuard;
        }
        private void Error(string issue) { status = PlannerText.EditorError(issue); OnPropertyChanged(nameof(StatusText)); }
        private void RefreshBindings()
        { Training.Configure(session, model, Target?.TroopId); latestPreview = null; BuildTargetRows(); BuildPresetRows(); foreach (var row in SearchRows) row.Refresh(); foreach (string property in new[] { nameof(IsOpen), nameof(IsEditable), nameof(IsManualCapacityEditable), nameof(ShowBasic), nameof(ShowTraining), nameof(TrainingToggleText), nameof(NameText), nameof(CapacityText), nameof(RatioText), nameof(QueryText), nameof(TargetText), nameof(MatchText), nameof(ModeText), nameof(StatusText), nameof(PreviewText) }) OnPropertyChanged(property); VisibilityChanged?.Invoke(); }
        private void RefreshRowState() { foreach (var row in TargetRows) row.Refresh(); foreach (var row in SearchRows) row.Refresh(); foreach (var row in PresetRows) row.Refresh(); OnPropertyChanged(nameof(IsManualCapacityEditable)); OnPropertyChanged(nameof(CanPreviousPreset)); OnPropertyChanged(nameof(CanNextPreset)); NotifyPages(); }
        internal void PageFinalized(ConfigurationScreen ended) { if (!ReferenceEquals(page, ended)) return; page = null; Close(); }
        private void Close()
        {
            var previousPage = page; page = null;
            commitJob?.Dispose(); commitJob = null; Training.Clear(); model?.Cancel(); model = null; edit = null; search?.Dispose(); search = null;
            catalogReader?.Dispose(); catalogReader = null; catalog = null; names = null; deletePending = false;
            presetListOpen = false; presetWindow.SetCount(0, true); status = preview = ""; RefreshBindings(); OnPropertyChanged(nameof(CanOpen));
            latestPreview = null; BuildSearchRows(); targetWindow.SetCount(0, true); searchWindow.SetCount(0, true); dropdownOpen = true;
            previousPage?.CloseFromEditor();
        }
        private void Guard(Action action) { try { if (commitJob == null) action(); } catch (Exception exception) { PlannerUiHost.Fail(exception); } }
        public override void OnFinalize() { try { Close(); Training.OnFinalize(); session = null; context = null; VisibilityChanged = null; } finally { base.OnFinalize(); } }
    }
}
